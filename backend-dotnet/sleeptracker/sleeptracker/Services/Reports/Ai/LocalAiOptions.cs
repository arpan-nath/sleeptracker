using System.ComponentModel.DataAnnotations;
using sleeptracker.Services.Habits.Ai;

namespace sleeptracker.Services.Reports.Ai;

/// <summary>API de rédaction locale. Auto conserve la démonstration en développement/tests seulement.</summary>
public sealed class LocalAiOptions
{
    public const string SectionName = "Reports:Ai";
    [Required]
    [RegularExpression("^(Auto|Ollama|Disabled)$")]
    public string Provider { get; set; } = "Auto";
    [Required]
    public string BaseUrl { get; set; } = "http://127.0.0.1:11434/";
    [Required]
    public string Model { get; set; } = "qwen3:8b";
    [Range(1, 600)]
    public int TimeoutSeconds { get; set; } = 120;
}

public static class ReportAiRegistration
{
    public static IServiceCollection AddReportAi(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<LocalAiOptions>()
            .Bind(configuration.GetSection(LocalAiOptions.SectionName), o => o.ErrorOnUnknownConfiguration = true)
            .ValidateDataAnnotations()
            .Validate(o => Uri.TryCreate(o.BaseUrl, UriKind.Absolute, out var uri)
                && uri.Scheme is "http" or "https" && uri.AbsolutePath == "/"
                && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0,
                "Reports:Ai:BaseUrl doit être une origine HTTP(S), sans identifiants, chemin, paramètres ni fragment.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Model) && !o.Model.Contains("cloud", StringComparison.OrdinalIgnoreCase),
                "Reports:Ai:Model doit désigner un modèle local.")
            .ValidateOnStart();

        // Même choix de fournisseur pour les rapports et pour les liens habitudes → score (#55).
        var provider = configuration[$"{LocalAiOptions.SectionName}:Provider"] ?? "Auto";
        if (provider == "Ollama")
        {
            services.AddHttpClient<IAiReportWriter, LocalAiReportWriter>(client => client.Timeout = Timeout.InfiniteTimeSpan)
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
            services.AddHttpClient<IHabitLinksWriter, LocalAiHabitLinksWriter>(client => client.Timeout = Timeout.InfiniteTimeSpan)
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        }
        else if (provider == "Auto" && (environment.IsDevelopment() || environment.IsEnvironment("Testing")))
        {
            services.AddScoped<IAiReportWriter, DemoAiReportWriter>();
            services.AddScoped<IHabitLinksWriter, DemoHabitLinksWriter>();
        }
        else
        {
            services.AddSingleton<IAiReportWriter, UnavailableAiReportWriter>();
            services.AddSingleton<IHabitLinksWriter, UnavailableHabitLinksWriter>();
        }
        return services;
    }
}

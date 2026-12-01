// Services/Sleep/NaturalEntry/NaturalEntryRegistration.cs — même choix de fournisseur que les rapports
// (Reports:Ai:Provider, validé par AddReportAi) : Ollama, démonstration en développement/tests, sinon indisponible.
// Le service (NaturalEntryService) et ses limites (NaturalEntryGate) sont enregistrés dans Program.cs.
namespace sleeptracker.Services.Sleep.NaturalEntry;

public static class NaturalEntryRegistration
{
    public static IServiceCollection AddNaturalEntryAi(this IServiceCollection services, string provider, IHostEnvironment environment)
    {
        if (provider == "Ollama")
            services.AddHttpClient<INaturalEntryParser, LocalAiNaturalEntryParser>(client => client.Timeout = Timeout.InfiniteTimeSpan)
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        else if (provider == "Auto" && (environment.IsDevelopment() || environment.IsEnvironment("Testing")))
            services.AddSingleton<INaturalEntryParser, DemoNaturalEntryParser>();
        else
            services.AddSingleton<INaturalEntryParser, UnavailableNaturalEntryParser>();
        return services;
    }
}

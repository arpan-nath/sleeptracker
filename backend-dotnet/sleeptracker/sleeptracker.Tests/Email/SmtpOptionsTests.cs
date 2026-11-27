// Configuration SMTP : sans Host l'envoi est désactivé et l'app démarre ; avec Host, la configuration est validée
// comme au démarrage (ValidateDataAnnotations). Les clés suivent la forme des variables d'environnement Smtp__*.
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using sleeptracker.Services.Email;

namespace sleeptracker.Tests.Email;

public class SmtpOptionsTests
{
    private static ValidateOptionsResult Validate(SmtpOptions options) =>
        new DataAnnotationValidateOptions<SmtpOptions>(Options.DefaultName).Validate(Options.DefaultName, options);

    // Même enregistrement que Program.cs
    private static SmtpOptions Bind(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddOptions<SmtpOptions>()
            .Bind(configuration.GetSection(SmtpOptions.SectionName), o => o.ErrorOnUnknownConfiguration = true)
            .ValidateDataAnnotations();
        return services.BuildServiceProvider().GetRequiredService<IOptions<SmtpOptions>>().Value;
    }

    [Fact]
    public void Sans_configuration_l_envoi_est_desactive_et_valide()
    {
        var options = Bind([]);

        Assert.False(options.IsEnabled);
        Assert.True(Validate(options).Succeeded);
    }

    [Fact]
    public void Configuration_Mailpit_est_lue_depuis_la_section_Smtp()
    {
        var options = Bind(new()
        {
            ["Smtp:Host"] = "localhost",
            ["Smtp:Port"] = "1025",
            ["Smtp:Security"] = "None"
        });

        Assert.True(options.IsEnabled);
        Assert.Equal("localhost", options.Host);
        Assert.Equal(1025, options.Port);
        Assert.Equal(SecureSocketOptions.None, options.Security);
        Assert.True(Validate(options).Succeeded);
    }

    [Fact]
    public void Par_defaut_la_connexion_exige_StartTls()
    {
        Assert.Equal(SecureSocketOptions.StartTls, new SmtpOptions().Security);
    }

    [Fact]
    public void Cle_inconnue_est_refusee()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Bind(new() { ["Smtp:Hots"] = "localhost" }));

        Assert.Contains("Hots", ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("pas-une-adresse")]
    [InlineData("SleepTrack <no-reply@exemple.com>")]
    public void Adresse_d_expediteur_invalide_est_refusee(string fromAddress)
    {
        var result = Validate(new SmtpOptions { Host = "smtp.exemple.com", FromAddress = fromAddress });

        Assert.True(result.Failed);
        Assert.Contains("FromAddress", result.FailureMessage);
    }

    [Theory]
    [InlineData("compte", null)]
    [InlineData(null, "secret")]
    public void Username_et_Password_vont_ensemble(string? username, string? password)
    {
        var result = Validate(new SmtpOptions { Host = "smtp.exemple.com", Username = username, Password = password });

        Assert.True(result.Failed);
        Assert.Contains("Username et Password", result.FailureMessage);
    }

    [Fact]
    public void Port_hors_plage_est_refuse()
    {
        var result = Validate(new SmtpOptions { Host = "smtp.exemple.com", Port = 70000 });

        Assert.True(result.Failed);
        Assert.Contains("Port", result.FailureMessage);
    }
}

// Page « Ouvrir l'app » (#108) : elle n'accepte que l'adresse de retour de l'app mobile, jamais un autre schéma ni
// une adresse web, pour ne pas devenir une redirection ouverte.
using sleeptracker.Services.Identity;

namespace sleeptracker.Tests.Identity;

public class NativeAppReturnTests
{
    [Theory]
    [InlineData("sleeptrack://callback?code=abc&state=x", false)]
    [InlineData("exp://192.168.2.133:8081/--/callback?code=abc", true)]
    public void L_adresse_de_retour_de_l_app_est_acceptee(string target, bool development) =>
        Assert.True(NativeAppReturn.IsAppCallback(target, [], development));

    [Theory]
    [InlineData("exp://192.168.2.133:8081/--/callback?code=abc", false)]
    [InlineData("https://evil.example/?code=abc", true)]
    [InlineData("javascript:alert(1)", true)]
    [InlineData("evil://callback?code=abc", true)]
    [InlineData("sleeptrack://autre?code=abc", true)]
    [InlineData("", true)]
    [InlineData(null, true)]
    public void Les_autres_cibles_sont_refusees(string? target, bool development) =>
        Assert.False(NativeAppReturn.IsAppCallback(target, [], development));

    [Fact]
    public void Une_adresse_ajoutee_dans_la_configuration_est_acceptee() =>
        Assert.True(NativeAppReturn.IsAppCallback("ca.crosemont.sleeptrack://callback?code=a", ["ca.crosemont.sleeptrack://callback"], false));

    [Fact]
    public void Sur_Android_le_bouton_nomme_Expo_Go_ou_l_app()
    {
        const string android = "Mozilla/5.0 (Linux; Android 14; SM-S911W) Chrome/131.0 Mobile Safari/537.36";
        Assert.Equal("intent://192.168.2.133:8081/--/callback?code=a&state=b#Intent;scheme=exp;package=host.exp.exponent;end",
            NativeAppReturn.LinkFor("exp://192.168.2.133:8081/--/callback?code=a&state=b", android));
        Assert.Equal("intent://callback?code=a#Intent;scheme=sleeptrack;package=ca.crosemont.sleeptrack;end",
            NativeAppReturn.LinkFor("sleeptrack://callback?code=a", android));
    }

    [Fact]
    public void Ailleurs_le_bouton_garde_le_lien_direct() =>
        Assert.Equal("sleeptrack://callback?code=a",
            NativeAppReturn.LinkFor("sleeptrack://callback?code=a", "Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)"));
}

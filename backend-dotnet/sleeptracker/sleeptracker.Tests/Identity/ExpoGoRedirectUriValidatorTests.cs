// Adresse de retour d'Expo Go (#108, développement) : seulement exp://<hôte>:<port>/--/callback, seulement pour le
// client mobile ; les adresses enregistrées restent valides et tout le reste est refusé.
using Duende.IdentityServer.Configuration;
using Duende.IdentityServer.Models;
using Duende.IdentityServer.Validation;
using sleeptracker.Services.Identity;

namespace sleeptracker.Tests.Identity;

public class ExpoGoRedirectUriValidatorTests
{
    private static readonly ExpoGoRedirectUriValidator Validator = new(new IdentityServerOptions());
    private static readonly Client Mobile = new() { ClientId = ApiAuth.MobileClientId, RedirectUris = { ApiAuth.MobileRedirectUri } };
    private static readonly Client React = new() { ClientId = ApiAuth.ReactClientId, RedirectUris = { "http://localhost:5173/app/callback" } };

    private static Task<bool> Valid(Client client, string uri) =>
        Validator.IsRedirectUriValidAsync(new RedirectUriValidationContext { Client = client, RequestedUri = uri }, CancellationToken.None);

    [Theory]
    [InlineData("exp://192.168.2.133:8081/--/callback")]
    [InlineData("exp://10.0.2.2:8081/--/callback")]
    [InlineData("exp://localhost:8081/--/callback")]
    [InlineData("sleeptrack://callback")]
    public async Task Le_client_mobile_accepte_Expo_Go_sur_n_importe_quel_poste(string uri) =>
        Assert.True(await Valid(Mobile, uri));

    [Theory]
    [InlineData("exp://192.168.2.133:8081/--/autre")]
    [InlineData("exp://evil.example@192.168.2.133:8081/--/callback")]
    [InlineData("https://evil.example/--/callback")]
    [InlineData("exp://192.168.2.133:8081/--/callback?x=1")]
    public async Task Les_autres_adresses_sont_refusees(string uri) =>
        Assert.False(await Valid(Mobile, uri));

    [Fact]
    public async Task Le_client_React_n_accepte_pas_Expo_Go() =>
        Assert.False(await Valid(React, "exp://192.168.2.133:8081/--/callback"));
}

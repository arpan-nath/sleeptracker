// Saisie express (« comme hier », #52) par de vraies requêtes HTTP : carte « Comme hier ? » de /Tracking, formulaire
// prérempli (?express=true&date=…) et enregistrement en un clic, qui envoie à /Tracking/Save les valeurs affichées.
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Tests.Api;

namespace sleeptracker.Tests.Integration;

public sealed partial class ExpressEntryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "MotDePasse123!";

    [Fact]
    public async Task Un_clic_enregistre_exactement_les_valeurs_affichees_puis_la_carte_disparait()
    {
        var (client, userId) = await SignedInAsync();
        var today = await TodayAsync(userId);
        var yesterdayId = await AddNightAsync(userId, today.AddDays(-1), notes: "note-de-la-veille");

        var page = await PageAsync(client, "/Tracking");
        Assert.Contains("Comme hier ?", page);
        // Révélée par tracking.js une fois le brouillon protégé ; la nuit créée est nommée avant le clic
        Assert.Contains("data-st-express hidden", page);
        Assert.Contains("pour la nuit du", page);
        Assert.Contains($"/Tracking?express=true&date={Iso(today)}#st-form-card", page);
        var fields = ExpressFields(page);
        Assert.Equal(Iso(today), fields["Form.Date"]);
        Assert.DoesNotContain("Form.Notes", fields.Keys);

        // La veille modifiée dans un autre onglet après l'affichage : le clic enregistre ce qui était affiché
        await using (var db = factory.NewDb())
        {
            var yesterday = await db.SleepEntries.SingleAsync(e => e.Id == yesterdayId);
            yesterday.QualityRating = 2;
            await db.SaveChangesAsync();
        }
        var saved = await client.PostAsync("/Tracking/Save", Form(page, fields));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        var after = await PageAsync(client, "/Tracking");
        Assert.Contains("Nuit enregistrée avec les valeurs d’hier.", after);
        Assert.DoesNotContain("Comme hier ?", after);
        await using var check = factory.NewDb();
        var night = await check.SleepEntries.SingleAsync(e => e.UserId == userId && e.Date == today);
        Assert.Equal((new TimeOnly(23, 40), new TimeOnly(6, 50), 25, 3, 6, 5),
            (night.Bedtime, night.WakeTime, night.SleepOnsetMinutes, night.Awakenings, night.QualityRating, night.RefreshmentRating));
        Assert.Null(night.Notes);
    }

    [Fact]
    public async Task Ajuster_avant_d_enregistrer_preremplit_la_nuit_de_la_carte_sans_les_notes()
    {
        var (client, userId) = await SignedInAsync();
        var today = await TodayAsync(userId);
        // Carte chargée hier soir (nuit visée : hier) et lien suivi après minuit : même nuit, même veille
        var target = today.AddDays(-1);
        await AddNightAsync(userId, target.AddDays(-1), notes: "note-de-la-veille");

        var page = await PageAsync(client, $"/Tracking?express=true&date={Iso(target)}");

        Assert.Contains("Prérempli avec les valeurs de la nuit du", page);
        Assert.Contains($"name=\"Form.Date\" value=\"{Iso(target)}\"", page);
        Assert.Contains("value=\"23:40\"", page);
        Assert.Contains("id=\"st-quality-6\" checked=\"checked\"", page);
        Assert.Matches(EmptyNotes(), page);
        Assert.Contains("name=\"Form.Id\" value=\"\"", page);
        Assert.Contains($"name=\"prefilledFrom\" value=\"{Iso(target.AddDays(-1))}\"", page);
        Assert.DoesNotContain("Comme hier ?", page);
    }

    [Fact]
    public async Task Les_secondes_d_une_heure_saisie_par_l_api_sont_conservees_au_preremplissage()
    {
        var (client, userId) = await SignedInAsync();
        var today = await TodayAsync(userId);
        var id = await AddNightAsync(userId, today.AddDays(-1));
        await using (var db = factory.NewDb())
        {
            (await db.SleepEntries.SingleAsync(e => e.Id == id)).Bedtime = new TimeOnly(23, 40, 30);
            await db.SaveChangesAsync();
        }

        var card = await PageAsync(client, "/Tracking");
        var page = await PageAsync(client, $"/Tracking?express=true&date={Iso(today)}");

        // Carte, envoi en un clic et formulaire prérempli : la même heure, à la seconde
        Assert.Contains("<dd>23:40:30</dd>", card);
        Assert.Equal("23:40:30", ExpressFields(card)["Form.Bedtime"]);
        Assert.Matches(BedtimeWithSeconds(), page);
        Assert.Contains("value=\"06:50\"", page);
    }

    [Fact]
    public async Task Sans_nuit_la_veille_la_page_le_dit_et_ne_preremplit_rien()
    {
        var (client, userId) = await SignedInAsync();
        var today = await TodayAsync(userId);
        await AddNightAsync(userId, today.AddDays(-3));

        var page = await PageAsync(client, "/Tracking");
        var prefill = await client.GetAsync($"/Tracking?express=true&date={Iso(today)}");

        Assert.Contains("Aucune nuit n’est enregistrée pour hier", page);
        Assert.DoesNotContain("Comme hier ?", page);
        Assert.Equal(HttpStatusCode.Redirect, prefill.StatusCode);
    }

    [Fact]
    public async Task Ajuster_une_nuit_deja_saisie_entre_temps_renvoie_vers_l_historique()
    {
        var (client, userId) = await SignedInAsync();
        var today = await TodayAsync(userId);
        await AddNightAsync(userId, today.AddDays(-1));
        await AddNightAsync(userId, today);

        var prefill = await client.GetAsync($"/Tracking?express=true&date={Iso(today)}");
        var page = await PageAsync(client, "/Tracking");

        Assert.Equal(HttpStatusCode.Redirect, prefill.StatusCode);
        Assert.Contains("Une nuit est déjà enregistrée pour cette date.", page);
        Assert.DoesNotContain("Prérempli avec les valeurs de la nuit du", page);
    }

    [Fact]
    public async Task Ajuster_une_date_future_renvoie_vers_la_page_sans_preremplir()
    {
        var (client, userId) = await SignedInAsync();
        var today = await TodayAsync(userId);
        await AddNightAsync(userId, today);

        var prefill = await client.GetAsync($"/Tracking?express=true&date={Iso(today.AddDays(1))}");
        var page = await PageAsync(client, "/Tracking");

        Assert.Equal(HttpStatusCode.Redirect, prefill.StatusCode);
        Assert.Contains("La date ne peut pas être dans le futur.", page);
        Assert.DoesNotContain("Prérempli avec les valeurs de la nuit du", page);
    }

    [Fact]
    public async Task Un_clic_sur_une_nuit_deja_saisie_rouvre_le_formulaire_prerempli_avec_l_erreur()
    {
        var (client, userId) = await SignedInAsync();
        var today = await TodayAsync(userId);
        await AddNightAsync(userId, today.AddDays(-1));
        var page = await PageAsync(client, "/Tracking");
        var fields = ExpressFields(page);
        // Nuit du jour enregistrée dans un autre onglet pendant que la page était ouverte
        await AddNightAsync(userId, today, notes: "deja-saisie");

        var response = await client.PostAsync("/Tracking/Save", Form(page, fields));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Une nuit est déjà enregistrée pour cette date.", html);
        Assert.Contains("Prérempli avec les valeurs de la nuit du", html);
        await using var db = factory.NewDb();
        Assert.Equal("deja-saisie", (await db.SleepEntries.SingleAsync(e => e.UserId == userId && e.Date == today)).Notes);
    }

    [Fact]
    public async Task Une_indication_d_affichage_illisible_ne_bloque_pas_l_enregistrement()
    {
        var (client, userId) = await SignedInAsync();
        var today = await TodayAsync(userId);
        await AddNightAsync(userId, today.AddDays(-1));
        var page = await PageAsync(client, "/Tracking");
        var fields = ExpressFields(page);
        fields["prefilledFrom"] = "pas-une-date";
        fields["express"] = "peut-etre";

        var response = await client.PostAsync("/Tracking/Save", Form(page, fields));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var db = factory.NewDb();
        Assert.True(await db.SleepEntries.AnyAsync(e => e.UserId == userId && e.Date == today));
    }

    // ---------- Outils ----------

    /// <summary>Page Razor décodée : les accents y sont encodés en entités HTML.</summary>
    private static async Task<string> PageAsync(HttpClient client, string url) =>
        WebUtility.HtmlDecode(await client.GetStringAsync(url));

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    /// <summary>« Aujourd'hui » de l'utilisateur, calculé comme par l'app (son fuseau).</summary>
    private async Task<DateOnly> TodayAsync(string userId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IUserClock>().GetTodayAsync(userId);
    }

    private async Task<int> AddNightAsync(string userId, DateOnly date, string? notes = null)
    {
        await using var db = factory.NewDb();
        var night = new SleepEntry
        {
            UserId = userId, Date = date, Bedtime = new(23, 40), WakeTime = new(6, 50), SleepOnsetMinutes = 25,
            Awakenings = 3, QualityRating = 6, RefreshmentRating = 5, Notes = notes, CreatedAt = DateTime.UtcNow
        };
        db.SleepEntries.Add(night);
        await db.SaveChangesAsync();
        return night.Id;
    }

    /// <summary>Champs cachés du formulaire « Enregistrer comme hier », tels que la page les envoie.</summary>
    private static Dictionary<string, string> ExpressFields(string page)
    {
        var form = ExpressForm().Match(page);
        Assert.True(form.Success, "Formulaire « Enregistrer comme hier » absent de la page.");
        return HiddenInput().Matches(form.Groups[1].Value)
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
    }

    /// <summary>Compte créé directement, puis connecté par la vraie page de connexion (cookie conservé).</summary>
    private async Task<(HttpClient Client, string UserId)> SignedInAsync()
    {
        _ = factory.Server;
        var email = $"express-{Guid.NewGuid():N}@test.local";
        string userId;
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser { UserName = email, Email = email, Timezone = "UTC", TargetSleepHours = 8,
                Goal = "Test", DateOfBirth = new DateOnly(2000, 1, 1) };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, "User")).Succeeded);
            userId = user.Id;
        }

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var page = await PageAsync(client, "/Identity/Account/Login");
        var login = await client.PostAsync("/Identity/Account/Login", Form(page, new()
        {
            ["Input.Email"] = email, ["Input.Password"] = Password
        }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return (client, userId);
    }

    private static FormUrlEncodedContent Form(string page, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value;
        return new FormUrlEncodedContent(fields);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("<textarea[^>]*name=\"Form.Notes\"[^>]*>\\s*</textarea>")]
    private static partial Regex EmptyNotes();

    [GeneratedRegex("<input[^>]*type=\"time\"[^>]*step=\"1\"[^>]*name=\"Form.Bedtime\" value=\"23:40:30\"|<input[^>]*type=\"time\"[^>]*name=\"Form.Bedtime\" value=\"23:40:30\"[^>]*")]
    private static partial Regex BedtimeWithSeconds();

    [GeneratedRegex("<form[^>]*data-st-express-form[^>]*>(.*?)</form>", RegexOptions.Singleline)]
    private static partial Regex ExpressForm();

    [GeneratedRegex("<input type=\"hidden\" name=\"([^\"]+)\" value=\"([^\"]*)\"")]
    private static partial Regex HiddenInput();
}

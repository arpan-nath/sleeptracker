using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Data.Seed;
using Microsoft.AspNetCore.Identity;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Scoring;
var builder = WebApplication.CreateBuilder(args);


// Add services to the container.
// Localisation FR (défaut) / EN / ES : textes dans Resources/SharedResource.{fr,en,es}.resx
builder.Services.AddLocalization(o => o.ResourcesPath = "Resources");
builder.Services.AddControllersWithViews()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(o =>
        o.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(sleeptracker.SharedResource)));

var cultures = new[] { "fr", "en", "es" }.Select(c => new CultureInfo(c)).ToList();
builder.Services.Configure<RequestLocalizationOptions>(o =>
{
    o.DefaultRequestCulture = new RequestCulture("fr");
    o.SupportedCultures = cultures;
    o.SupportedUICultures = cultures;
    // Le cookie écrit par CultureController passe avant la query string et l'en-tête Accept-Language
    o.RequestCultureProviders.Insert(0, new CookieRequestCultureProvider());
});
var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services
    .AddIdentity<AppUser, IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();
// Services métier. Pour l'instant des données d'exemple en mémoire :
// TODO (#13) : remplacer FakeSleepTrackingService par le service EF (AddScoped).
builder.Services.AddSingleton<ISleepTrackingService, FakeSleepTrackingService>();
// Score de Sommeil : barème lu dans la section "Scoring" de appsettings.json, validé au démarrage.
// Une clé inconnue (ex. un ancien « MaxPoints », devenu constante du moteur) bloque aussi le démarrage.
builder.Services.AddOptions<ScoringOptions>()
    .Bind(builder.Configuration.GetSection(ScoringOptions.SectionName), o => o.ErrorOnUnknownConfiguration = true)
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton<ISleepScoreCalculator, SleepScoreCalculator>();
// TODO (#14) : service pas encore appelé par les contrôleurs (suivi du sommeil, habitudes, tableau de bord).
builder.Services.AddScoped<ISleepScoreService, SleepScoreService>();

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    await DatabaseSeeder.SeedAsync(app.Services);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRequestLocalization();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
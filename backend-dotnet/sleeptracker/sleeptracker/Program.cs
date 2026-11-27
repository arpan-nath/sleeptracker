using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Data.Seed;
using Microsoft.AspNetCore.Identity;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Scoring;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Email;
using sleeptracker.Services.Background;
using sleeptracker.Services.Navigation;
using sleeptracker.Hubs;
using sleeptracker.Services.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
var builder = WebApplication.CreateBuilder(args);


// Add services to the container.
// Localisation FR (défaut) / EN / ES : textes dans Resources/SharedResource.{fr,en,es}.resx
builder.Services.AddLocalization(o => o.ResourcesPath = "Resources");
builder.Services.AddControllersWithViews()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(o =>
        o.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(sleeptracker.SharedResource)));
// Messages du binder MVC (valeur non convertible ou manquante) : mêmes ressources que les DataAnnotations
builder.Services.AddOptions<MvcOptions>()
    .Configure<IStringLocalizerFactory>((o, factory) =>
        ModelBindingMessages.Localize(o.ModelBindingMessageProvider, factory.Create(typeof(sleeptracker.SharedResource))));
// Pages Identity (Areas/Identity) : Register, Login, Logout et AccessDenied surchargées, les autres de l'UI par défaut
builder.Services.AddRazorPages();

var cultures = new[] { "fr", "en", "es" }.Select(c => new CultureInfo(c)).ToList();
builder.Services.Configure<RequestLocalizationOptions>(o =>
{
    o.DefaultRequestCulture = new RequestCulture("fr");
    o.SupportedCultures = cultures;
    o.SupportedUICultures = cultures;
    // Le cookie écrit par CultureController passe avant la query string et l'en-tête Accept-Language
    o.RequestCultureProviders.Insert(0, new CookieRequestCultureProvider());
});
// Aucune chaîne de connexion dans le dépôt : chaque développeur met la sienne dans ses user-secrets,
// lus seulement en environnement Development (voir documentation/setup-base-de-donnees.md).
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Chaîne de connexion 'DefaultConnection' introuvable. Configurer la base locale en suivant " +
        "documentation/setup-base-de-donnees.md (Docker + dotnet user-secrets).");
}
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services
    .AddIdentity<AppUser, IdentityRole>(o =>
    {
        // Pas encore d'envoi de courriel : la connexion n'attend pas de confirmation
        o.SignIn.RequireConfirmedAccount = false;
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        o.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddDefaultUI()
    .AddErrorDescriber<LocalizedIdentityErrorDescriber>();
// Avec AddIdentity, les chemins par défaut sont /Account/... (404) : on pointe vers l'area Identity
builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Identity/Account/Login";
    o.LogoutPath = "/Identity/Account/Logout";
    o.AccessDeniedPath = "/Identity/Account/AccessDenied";
});
builder.Services.AddScoped<IRegistrationService, RegistrationService>();
// Services métier (EF Core, filtrés par utilisateur)
builder.Services.AddScoped<ISleepTrackingService, SleepTrackingService>();
builder.Services.AddScoped<IHabitService, HabitService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IUserClock, UserClock>();
builder.Services.AddScoped<IArticleService, ArticleService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IEquipmentService, EquipmentService>();
// Masque les liens vers les pages dont le contrôleur n'existe pas encore (header, footer, vues)
builder.Services.AddSingleton<RouteAvailability>();
// Score de Sommeil : barème lu dans la section "Scoring" de appsettings.json, validé au démarrage.
// Une clé inconnue (ex. un ancien « MaxPoints », devenu constante du moteur) bloque aussi le démarrage.
builder.Services.AddOptions<ScoringOptions>()
    .Bind(builder.Configuration.GetSection(ScoringOptions.SectionName), o => o.ErrorOnUnknownConfiguration = true)
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton<ISleepScoreCalculator, SleepScoreCalculator>();
builder.Services.AddScoped<ISleepScoreService, SleepScoreService>();
// Point unique appelé par les services de suivi après chaque changement : recalcul, puis notification
builder.Services.AddScoped<ISleepDataChangeHandler, SleepDataChangeHandler>();
// Scores recalculés envoyés en temps réel à l'utilisateur concerné (hub /hubs/score)
builder.Services.AddSignalR();
builder.Services.AddSingleton<IScoreNotifier, SignalRScoreNotifier>();
// Courriel (MailKit) : serveur SMTP de la section "Smtp" (user-secrets ou variables d'environnement Smtp__*).
// Sans Smtp:Host, l'app démarre, journalise que l'envoi est désactivé et IEmailSender ne fait rien.
builder.Services.AddOptions<SmtpOptions>()
    .Bind(builder.Configuration.GetSection(SmtpOptions.SectionName), o => o.ErrorOnUnknownConfiguration = true)
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton<IEmailSender, MailKitEmailSender>();
builder.Services.AddHostedService<SmtpStatusLogger>();
// Tâches en arrière-plan : file en mémoire, exécutée hors de la requête HTTP, une portée DI par tâche
builder.Services.AddSingleton<BackgroundTaskQueue>();
builder.Services.AddSingleton<IBackgroundTaskQueue>(sp => sp.GetRequiredService<BackgroundTaskQueue>());
builder.Services.AddHostedService<QueuedTaskWorker>();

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
app.MapRazorPages()
    .WithStaticAssets();
app.MapHub<ScoreHub>(ScoreHub.Path);


app.Run();
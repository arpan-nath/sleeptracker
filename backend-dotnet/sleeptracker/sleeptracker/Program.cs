using System.Globalization;
using sleeptracker.Services.Support;
using sleeptracker.Services.Writers;
using Duende.IdentityServer;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.Data.Seed;
using Microsoft.AspNetCore.Identity;
using sleeptracker.Models;
using sleeptracker.Services;
using sleeptracker.Services.Payments;
using sleeptracker.Services.Scoring;
using sleeptracker.Services.Experiments;
using sleeptracker.Services.Identity;
using sleeptracker.Services.Email;
using sleeptracker.Services.Background;
using sleeptracker.Services.Account;
using sleeptracker.Services.Reports;
using sleeptracker.Services.Reports.Ai;
using sleeptracker.Services.Reports.Pdf;
using sleeptracker.Controllers.Api;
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
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ApiProblems.InvalidModelState)
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(o =>
        o.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(sleeptracker.SharedResource)));
// Messages du binder MVC (valeur non convertible ou manquante) : mêmes ressources que les DataAnnotations
builder.Services.AddOptions<MvcOptions>()
    .Configure<IStringLocalizerFactory>((o, factory) =>
        ModelBindingMessages.Localize(o.ModelBindingMessageProvider, factory.Create(typeof(sleeptracker.SharedResource))));
// Pages Identity (Areas/Identity) : Register, Login, Logout et AccessDenied surchargées, les autres de l'UI par défaut
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeAreaPage("Identity", "/Account/Manage/Index", "UserSpace");
    options.Conventions.AuthorizeAreaPage("Identity", "/Account/Manage/PersonalData", "UserSpace");
    // Assistance (#109) : demandes de l'espace usager
    foreach (var page in new[] { "/Account/Manage/Support", "/Account/Manage/SupportNew", "/Account/Manage/SupportRequest" })
        options.Conventions.AuthorizeAreaPage("Identity", page, "UserSpace");
});

var cultures = new[] { "fr", "en", "es" }.Select(c => new CultureInfo(c)).ToList();
builder.Services.Configure<RequestLocalizationOptions>(o =>
{
    o.DefaultRequestCulture = new RequestCulture("fr");
    o.SupportedCultures = cultures;
    o.SupportedUICultures = cultures;
    // Le cookie écrit par CultureController passe avant la query string et l'en-tête Accept-Language. Seule exception :
    // PUT /api/account/password, le seul appel où React joint le cookie de l'app (issue #91). Ses messages suivent la langue
    // du client (première langue acceptée parmi fr, en et es) ; sans langue acceptable, le cookie s'applique.
    var cultureCookie = new CookieRequestCultureProvider();
    foreach (var provider in o.RequestCultureProviders.OfType<CookieRequestCultureProvider>().ToList())
        o.RequestCultureProviders.Remove(provider);
    o.RequestCultureProviders.Insert(0, new CustomRequestCultureProvider(context =>
    {
        if (HttpMethods.IsPut(context.Request.Method)
            && string.Equals(context.Request.Path.Value?.TrimEnd('/'), "/api/account/password", StringComparison.OrdinalIgnoreCase))
        {
            var language = context.Request.GetTypedHeaders().AcceptLanguage
                .Where(value => value.Quality is not 0)
                .OrderByDescending(value => value.Quality ?? 1)
                .Select(value => cultures.FirstOrDefault(culture =>
                    string.Equals(value.Value.Value?.Split('-')[0], culture.Name, StringComparison.OrdinalIgnoreCase)))
                .FirstOrDefault(culture => culture is not null);
            if (language is not null) return Task.FromResult<ProviderCultureResult?>(new ProviderCultureResult(language.Name));
        }
        return cultureCookie.DetermineProviderCultureResult(context);
    }));
});
// Aucune chaîne de connexion dans le dépôt : chaque développeur met la sienne dans ses user-secrets,
// lus seulement en environnement Development (voir documentation/setup-base-de-donnees.md).
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Chaîne de connexion 'DefaultConnection' introuvable. En local, suivre documentation/setup-base-de-donnees.md " +
        "(Docker + dotnet user-secrets) ; en déploiement, définir ConnectionStrings__DefaultConnection " +
        "(documentation/deploiement.md).");
}
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
// /health : 200 quand la base répond, 503 sinon (sonde de l'hébergeur ou de l'orchestrateur, voir documentation/deploiement.md)
builder.Services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>("database");
// Clés de chiffrement des cookies (session, antiforgery) : en conteneur, les garder dans un dossier persistant
// (DataProtection__KeysDirectory), sinon chaque redémarrage déconnecte tout le monde.
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("SleepTrack");
if (builder.Configuration["DataProtection:KeysDirectory"] is { Length: > 0 } keysDirectory)
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysDirectory));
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
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
// Mot de passe oublié (issue #64) : lien envoyé par courriel, valable LinkLifetimeMinutes, base PublicBaseUrl
// (repli sur l'adresse de la requête en développement seulement) ; demandes limitées par adresse IP.
builder.Services.AddOptions<PasswordResetOptions>()
    .BindConfiguration(PasswordResetOptions.Section)
    .Validate(o => string.IsNullOrEmpty(o.PublicBaseUrl) || PasswordResetOptions.IsValidBaseUrl(o.PublicBaseUrl),
        "PasswordReset:PublicBaseUrl doit être une URL http(s) absolue, sans paramètres.")
    .Validate(o => o.LinkLifetimeMinutes is >= 5 and <= 1440 && o.MaxRequestsPerWindow >= 1 && o.WindowMinutes >= 1,
        "PasswordReset : durée du lien entre 5 et 1440 minutes, limite et fenêtre d'au moins 1.")
    .ValidateOnStart();
builder.Services.AddOptions<DataProtectionTokenProviderOptions>()
    .Configure<Microsoft.Extensions.Options.IOptions<PasswordResetOptions>>((o, reset) =>
        o.TokenLifespan = TimeSpan.FromMinutes(reset.Value.LinkLifetimeMinutes));
builder.Services.AddScoped<IPasswordResetMailer, PasswordResetMailer>();
builder.Services.AddRateLimiter(o =>
{
    o.AddPolicy("admin-summary", ctx => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "anonymous",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
        { PermitLimit = 2, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy(PasswordResetOptions.RateLimitPolicy, ctx =>
    {
        // Seuls les envois du formulaire comptent ; l'affichage de la page n'est pas limité
        if (!HttpMethods.IsPost(ctx.Request.Method)) return System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("lecture");
        var reset = ctx.RequestServices.GetRequiredService<Microsoft.Extensions.Options.IOptions<PasswordResetOptions>>().Value;
        return System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "inconnue",
            _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
            {
                PermitLimit = reset.MaxRequestsPerWindow, Window = TimeSpan.FromMinutes(reset.WindowMinutes), QueueLimit = 0
            });
    });
    // Retour au formulaire avec un message localisé, plutôt qu'une page 429 vide
    o.OnRejected = async (context, _) =>
    {
        var http = context.HttpContext;
        if (http.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>()?.PolicyName == "admin-summary")
        {
            http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            http.Response.Headers.RetryAfter = "60";
            return;
        }
        // Demande faite depuis React : le formulaire réaffiché garde son retour (/app/… ou OIDC encore valide), comme la
        // redirection de ForgotPassword (issue #91). Seule la query string est lue : jamais le corps d'une demande rejetée.
        var returnUrl = http.Request.Query["ReturnUrl"].ToString();
        var react = returnUrl.Length > 0 && await sleeptracker.Services.Navigation.IdentityNavigation.IsReactAsync(http);
        http.Response.StatusCode = StatusCodes.Status303SeeOther;
        http.Response.Headers.Location = http.Request.PathBase + "/Identity/Account/ForgotPassword?limited=true"
            + (react ? "&returnUrl=" + Uri.EscapeDataString(returnUrl) : "");
    };
});
// Avec AddIdentity, les chemins par défaut sont /Account/... (404) : on pointe vers l'area Identity
builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Identity/Account/Login";
    o.LogoutPath = "/Identity/Account/Logout";
    o.AccessDeniedPath = "/Identity/Account/AccessDenied";
});
// Duende IdentityServer : jetons d'accès (JWT) pour /api, le hub et le futur serveur MCP. La connexion reste la page
// Identity (/Identity/Account/Login) ; les pages Razor gardent le cookie. Voir documentation/authentification.md.
var identityServer = builder.Configuration.GetSection(IdentityServerSettings.SectionName).Get<IdentityServerSettings>()
                     ?? new IdentityServerSettings();
builder.Services.Configure<IdentityServerSettings>(builder.Configuration.GetSection(IdentityServerSettings.SectionName));
var identityServerBuilder = builder.Services
    .AddIdentityServer(o =>
    {
        o.UserInteraction.LoginUrl = "/Identity/Account/Login";
        o.UserInteraction.LoginReturnUrlParameter = "ReturnUrl";
        o.UserInteraction.LogoutUrl = "/Identity/Account/Logout";
        o.Authentication.CheckSessionCookieSameSiteMode = SameSiteMode.Lax;
        o.KeyManagement.KeyPath = string.IsNullOrWhiteSpace(identityServer.KeyPath)
            ? Path.Combine(builder.Environment.ContentRootPath, "keys")
            : identityServer.KeyPath;
    })
    .AddInMemoryIdentityResources(IdentityServerConfig.IdentityResources)
    .AddInMemoryApiScopes(IdentityServerConfig.ApiScopes)
    .AddInMemoryApiResources(IdentityServerConfig.ApiResources)
    .AddInMemoryClients(IdentityServerConfig.Clients(identityServer).ToList())
    .AddAspNetIdentity<AppUser>();
// App mobile avec Expo Go (#108) : en développement, adresse de retour exp://<poste>:<port>/--/callback acceptée
if (builder.Environment.IsDevelopment())
    identityServerBuilder.AddRedirectUriValidator<ExpoGoRedirectUriValidator>();
// Les contrôleurs Razor lisent ClaimTypes.NameIdentifier : on le garde à côté de « sub » dans la session
NameIdentifierClaimsFactory.Decorate(builder.Services);
// AddAspNetIdentity passe les cookies en SameSite=None (session par iframe, non utilisée ici) : les navigateurs les
// refusent alors sans HTTPS. On revient à Lax, comme avant IdentityServer.
builder.Services.PostConfigure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme,
    o => o.Cookie.SameSite = SameSiteMode.Lax);
// /api n'accepte que les jetons (validés localement, sans appel réseau) : un cookie seul y reçoit 401
builder.Services.AddAuthentication()
    .AddLocalApi(o => o.ExpectedScope = null)
    .AddPolicyScheme(ApiAuth.Scheme, ApiAuth.Scheme,
        o => o.ForwardDefault = IdentityServerConstants.LocalApi.AuthenticationScheme);
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, ActiveAccountHandler>();
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, UserSpaceHandler>();
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, AdminRoleHandler>();
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationMiddlewareResultHandler, UserSpaceDeniedResultHandler>();
builder.Services.AddAuthorization(o =>
{
    o.AddPolicy(WriterReviewAccess.Policy, p => p.RequireAuthenticatedUser().RequireRole(WriterReviewAccess.Roles));
    o.AddPolicy(SupportAccess.Policy, p => p.RequireAuthenticatedUser().RequireRole(SupportAccess.Roles));
    o.AddPolicy(AdminUserAccess.Policy, p => p.RequireAuthenticatedUser().RequireRole(AdminUserAccess.Roles));
    o.AddPolicy(AdminAuditAccess.Policy, p => p.RequireAuthenticatedUser().RequireRole(AdminAuditAccess.Roles));
    o.AddPolicy(AdminAccess.Policy, p => p.RequireAuthenticatedUser().RequireRole(AdminAccess.Roles));
    o.AddPolicy(AdminEquipmentAccess.Policy, p => p.RequireAuthenticatedUser().RequireRole(AdminEquipmentAccess.Roles));
    o.AddPolicy(AdminArticleAccess.Policy, p => p.RequireAuthenticatedUser().RequireRole(AdminArticleAccess.Roles));
    o.AddPolicy("UserSpace", p => p.RequireAuthenticatedUser().AddRequirements(new UserSpaceRequirement()));
    o.AddPolicy(ApiAuth.UserPolicy, p => p
        .AddRequirements(new UserSpaceRequirement())
        .AddRequirements(new ActiveAccountRequirement())
        .AddAuthenticationSchemes(ApiAuth.Scheme)
        .RequireAuthenticatedUser()
        .RequireClaim("scope", ApiAuth.ApiScope));
    o.AddPolicy(ApiAuth.AccountPolicy, p => p
        .AddRequirements(new ActiveAccountRequirement())
        .AddAuthenticationSchemes(ApiAuth.Scheme)
        .RequireAuthenticatedUser()
        .RequireClaim("scope", ApiAuth.ApiScope));
    // Administration React (issue #86) : mêmes rôles que les politiques Razor ci-dessus, relus en base
    foreach (var (name, roles) in new (string, IReadOnlyList<string>)[]
             {
                 (ApiAuth.AdminPolicy, AdminAccess.Roles), (ApiAuth.AdminUsersPolicy, AdminUserAccess.Roles),
                 (ApiAuth.AdminArticlesPolicy, AdminArticleAccess.Roles), (ApiAuth.AdminEquipmentPolicy, AdminEquipmentAccess.Roles),
                 (ApiAuth.AdminAuditPolicy, AdminAuditAccess.Roles), (ApiAuth.WriterReviewPolicy, WriterReviewAccess.Roles),
                 (ApiAuth.SupportPolicy, SupportAccess.Roles)
             })
        o.AddPolicy(name, p => p
            .AddRequirements(new ActiveAccountRequirement())
            .AddRequirements(new AdminRoleRequirement(roles))
            .AddAuthenticationSchemes(ApiAuth.Scheme)
            .RequireAuthenticatedUser()
            .RequireClaim("scope", ApiAuth.ApiScope));
    o.AddPolicy(ApiAuth.McpPolicy, p => p
        .AddRequirements(new ActiveAccountRequirement())
        .AddAuthenticationSchemes(ApiAuth.Scheme)
        .RequireAuthenticatedUser()
        .RequireClaim("scope", ApiAuth.McpScope));
    o.AddPolicy(ApiAuth.HubPolicy, p => p
        .AddRequirements(new UserSpaceRequirement())
        .AddRequirements(new ActiveAccountRequirement())
        .AddAuthenticationSchemes(IdentityConstants.ApplicationScheme, ApiAuth.Scheme)
        .RequireAuthenticatedUser()
        .RequireAssertion(ctx => ctx.User.HasClaim("scope", ApiAuth.ApiScope)
                                 || ctx.User.Identities.Any(i => i.AuthenticationType == IdentityConstants.ApplicationScheme)));
    o.AddPolicy(ApiAuth.SupportHubPolicy, p => p
        .AddRequirements(new ActiveAccountRequirement())
        .AddRequirements(new AdminRoleRequirement(SupportAccess.Roles))
        .AddAuthenticationSchemes(IdentityConstants.ApplicationScheme, ApiAuth.Scheme)
        .RequireAuthenticatedUser()
        .RequireAssertion(ctx => ctx.User.HasClaim("scope", ApiAuth.ApiScope)
                                 || ctx.User.Identities.Any(i => i.AuthenticationType == IdentityConstants.ApplicationScheme)));
});
// Utilisateur SignalR : NameIdentifier (cookie) ou « sub » (jeton)
builder.Services.AddSingleton<IUserIdProvider, UserIdProvider>();
builder.Services.AddScoped<IRegistrationService, RegistrationService>();
builder.Services.AddScoped<IAccountAccessService, AccountAccessService>();
// Services métier (EF Core, filtrés par utilisateur)
builder.Services.AddScoped<ISleepTrackingService, SleepTrackingService>();
builder.Services.AddScoped<IHabitService, HabitService>();
// Liens habitudes → score (#55) : formulation IA mise en cache par utilisateur, langue et chiffres
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<sleeptracker.Services.Habits.HabitLinksAiGate>();
builder.Services.AddScoped<sleeptracker.Services.Habits.IHabitLinksService, sleeptracker.Services.Habits.HabitLinksService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IUserClock, UserClock>();
builder.Services.AddScoped<IArticleService, ArticleService>();
builder.Services.AddScoped<AdminArticleService>();
builder.Services.AddScoped<IAdminArticleService>(sp => sp.GetRequiredService<AdminArticleService>());
builder.Services.AddScoped<IWriterArticleService>(sp => sp.GetRequiredService<AdminArticleService>());
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IExperimentService, ExperimentService>();
builder.Services.AddScoped<IEquipmentService, EquipmentService>();
builder.Services.AddScoped<IAdminEquipmentService, AdminEquipmentService>();
builder.Services.AddScoped<IAdminUserService, AdminUserService>();
builder.Services.AddScoped<IAdminAuditService, AdminAuditService>();
builder.Services.AddOptions<WriterApplicationOptions>().BindConfiguration(WriterApplicationOptions.Section)
    .Validate(o => o.MaxCvSizeMb is >= 1 and <= 100, "WriterApplications:MaxCvSizeMb doit être compris entre 1 et 100.")
    .Validate(o => o.ReapplyDelayDays is >= 0 and <= 365, "WriterApplications:ReapplyDelayDays doit être compris entre 0 et 365.")
    .Validate(o => o.MaxApplications is >= 1 and <= 20, "WriterApplications:MaxApplications doit être compris entre 1 et 20.").ValidateOnStart();
builder.Services.AddScoped<IWriterApplicationService, WriterApplicationService>();
builder.Services.AddSingleton<ISupportNotifier, SignalRSupportNotifier>();
builder.Services.AddScoped<ISupportService, SupportService>();
builder.Services.AddScoped<ICreditService, CreditService>();
builder.Services.AddScoped<ReferralService>();
builder.Services.AddHostedService<ReferralWorker>();
builder.Services.AddScoped<IAdminOverviewService, AdminOverviewService>();
builder.Services.AddScoped<SiteActivityRecorder>();
builder.Services.AddScoped<AdminStatisticsService>();
builder.Services.AddScoped<sleeptracker.Services.Reports.Pdf.AdminReportPdf>();
builder.Services.AddSingleton<sleeptracker.Services.Admin.Ai.AdminReportCache>();
builder.Services.AddScoped<sleeptracker.Services.Admin.Ai.AdminSummaryService>();
builder.Services.AddHttpClient<sleeptracker.Services.Admin.Ai.IAdminSummaryWriter, sleeptracker.Services.Admin.Ai.LocalAdminSummaryWriter>(client => client.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<IAdminAccountCreationService, AdminAccountCreationService>();
builder.Services.Configure<StripeOptions>(builder.Configuration.GetSection("Stripe"));
builder.Services.AddScoped<IStripeCheckoutGateway, StripeCheckoutGateway>();
// Devise locale d'après le fuseau du profil : taux BCE (Frankfurter), jamais d'appel réseau pendant les tests.
if (builder.Environment.IsEnvironment("Testing"))
    builder.Services.AddSingleton<IExchangeRates, NoExchangeRates>();
else
    builder.Services.AddHttpClient<IExchangeRates, FrankfurterExchangeRates>(client =>
    {
        client.BaseAddress = new Uri(FrankfurterExchangeRates.BaseUrl);
        client.Timeout = TimeSpan.FromSeconds(3);
    });
builder.Services.AddScoped<ILocalPricing, LocalPricing>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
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
builder.Services.AddScoped<WeeklySummaryService>();
builder.Services.AddHostedService<WeeklySummaryWorker>();
// Tâches en arrière-plan : file en mémoire, exécutée hors de la requête HTTP, une portée DI par tâche
builder.Services.AddSingleton<BackgroundTaskQueue>();
builder.Services.AddSingleton<IBackgroundTaskQueue>(sp => sp.GetRequiredService<BackgroundTaskQueue>());
builder.Services.AddHostedService<QueuedTaskWorker>();
// Rapports premium (voir documentation/rapports.md) : génération en arrière-plan, PDF hors de wwwroot (Reports:StorageDirectory).
// IA locale configurable ; Auto conserve la démonstration en développement/tests.
builder.Services.Configure<ReportOptions>(builder.Configuration.GetSection(ReportOptions.SectionName));
builder.Services.AddReportAi(builder.Configuration, builder.Environment);
builder.Services.AddSingleton<IReportPdfRenderer, QuestPdfReportRenderer>();
builder.Services.AddSingleton<IReportStorage, FileReportStorage>();
builder.Services.AddSingleton<IReportNotifier, SignalRReportNotifier>();
builder.Services.AddScoped<IReportPdfSource, ReportPdfSource>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IReportGenerator, ReportGenerator>();
builder.Services.AddScoped<IReportMailer, ReportMailer>();
// Profil, export et suppression du compte (pages Identity « Manage » surchargées, voir documentation/compte.md)
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddHostedService<PendingReportCleanup>();
// Web API (/api) : erreurs ProblemDetails ; document OpenAPI et Swagger UI en développement (voir documentation/api.md)
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi(o => o.ShouldInclude = d => d.RelativePath?.StartsWith("api/") == true);

if ((args.Contains("--seed-manual-history") || args.Contains("--seed-manual-daily")) && builder.Environment.IsDevelopment())
    builder.Services.AddScoped<sleeptracker.Services.Reports.Ai.IAiReportWriter, sleeptracker.Services.Reports.Ai.DemoAiReportWriter>();
var app = builder.Build();
// Jeu de candidatures indépendant : ne relance pas les historiques de sommeil et de rapports.
if (args.Contains("--seed-manual-writer-applications"))
{
    if (!app.Environment.IsDevelopment()) throw new InvalidOperationException("Données de démonstration interdites hors développement.");
    await DatabaseSeeder.SeedAsync(app.Services);
    await ManualWriterApplications.SeedAsync(app.Services);
    app.Logger.LogInformation("Candidatures fictives initialisées (60 au maximum, comptes existants conservés).");
    return;
}
// Commande ponctuelle : initialise les données puis quitte, sans ouvrir un second serveur HTTP.
if (args.Contains("--seed-manual-test-data") || args.Contains("--seed-manual-history") || args.Contains("--seed-manual-daily"))
{
    if (!app.Environment.IsDevelopment()) throw new InvalidOperationException("Données de démonstration interdites hors développement.");
    await DatabaseSeeder.SeedAsync(app.Services);
    await ManualTestData.SeedAsync(app.Services);
    if (args.Contains("--seed-manual-history")) await ManualTestHistory.SeedAsync(app.Services);
    if (args.Contains("--seed-manual-daily")) await ManualDailyStatistics.SeedAsync(app.Services);
    app.Logger.LogInformation("Jeu de démonstration manuel initialisé.");
    return;
}
if (app.Environment.IsDevelopment())
{
    await DatabaseSeeder.SeedAsync(app.Services);
}
else
{
    // Hors développement : aucune migration au démarrage (bundle de la CI), seulement les rôles Identity manquants
    await DatabaseSeeder.EnsureRolesAsync(app.Services, app.Logger);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    // Erreur imprévue sous /api : ProblemDetails 500 en JSON plutôt que la page d'erreur HTML
    app.UseWhen(ctx => ApiProblems.IsApiRequest(ctx.Request), api => api.UseExceptionHandler());
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
// Client React en production (issue #86) : build servi sous /app quand ReactClient:RootPath est configuré
var reactClientRoot = ReactClientHosting.RootPath(app.Configuration, app.Environment);
if (reactClientRoot is not null) app.UseReactClientFiles(reactClientRoot);
app.UseRequestLocalization();
// /api : 401, 403, 404… sans corps reçoivent un ProblemDetails, comme les erreurs des contrôleurs
app.UseWhen(ctx => ApiProblems.IsApiRequest(ctx.Request), api => api.UseStatusCodePages());
// Pages de l'app (issue #64) : une réponse d'erreur sans contenu (404, 400…) affiche une page au style de l'app, avec le
// même code. /api garde ProblemDetails ; le hub SignalR et les points OpenID Connect gardent leurs réponses.
app.UseWhen(ctx => !ApiProblems.IsApiRequest(ctx.Request)
                   && !ctx.Request.Path.StartsWithSegments("/hubs")
                   && !ctx.Request.Path.StartsWithSegments("/connect")
                   && !ctx.Request.Path.StartsWithSegments("/.well-known"),
    pages => pages.UseStatusCodePagesWithReExecute("/Home/StatusCode"));
// Pages « Manage » de l'UI Identity par défaut non proposées (courriel, 2FA…) : 404
app.UseWhen(ctx => HiddenAccountPages.IsHidden(ctx.Request.Path), hidden => hidden.Run(ctx =>
{
    ctx.Response.StatusCode = StatusCodes.Status404NotFound;
    return Task.CompletedTask;
}));
app.UseRouting();

// Le client JavaScript de SignalR envoie le jeton dans la query string (?access_token=) pour les WebSockets
app.Use(HubAccessToken.CopyToAuthorizationHeader);
// App mobile : le retour de connexion vers l'app passe par une page à toucher (voir NativeAppReturn)
app.Use(NativeAppReturn.Middleware);
// UseIdentityServer inclut UseAuthentication
app.UseIdentityServer();
app.UseMiddleware<ActiveAccountMiddleware>();
app.UseMiddleware<AdminSpaceMiddleware>();
// Après la séparation admin (403 pour un admin), mais avant que MVC ne lise le formulaire multipart
app.UseMiddleware<WriterUploadLimitMiddleware>();
app.UseAuthorization();
// Après authentification : la limite de synthèse est distincte pour chaque compte.
app.UseRateLimiter();
app.UseWhen(ctx => ApiProblems.IsApiRequest(ctx.Request) || ctx.Request.Path.StartsWithSegments("/hubs"),
    endpoints => endpoints.UseMiddleware<ApiPersonalProfileMiddleware>());
app.UseMiddleware<SiteActivityMiddleware>();

app.MapStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();
app.MapRazorPages()
    .WithStaticAssets();
app.MapHub<ScoreHub>(ScoreHub.Path);
app.MapHub<SupportHub>(SupportHub.Path);
if (reactClientRoot is not null) app.MapReactClientFallback(reactClientRoot);
app.MapHealthChecks("/health").AllowAnonymous();
// Document OpenAPI (/openapi/v1.json) et Swagger UI (/swagger) : développement et tests d'intégration seulement
if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
{
    app.MapOpenApi();
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "SleepTrack API v1");
        o.DocumentTitle = "SleepTrack API";
    });
}


app.Run();

// Point d'entrée visible par les tests d'intégration (WebApplicationFactory<Program>)
public partial class Program;

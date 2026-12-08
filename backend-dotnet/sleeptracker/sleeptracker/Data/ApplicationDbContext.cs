using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data.Seed;
using sleeptracker.Models;

namespace sleeptracker.Data;

public class ApplicationDbContext : IdentityDbContext<AppUser>
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<UserPreference> UserPreferences => Set<UserPreference>();

    public DbSet<SleepEntry> SleepEntries => Set<SleepEntry>();
    public DbSet<HabitEntry> HabitEntries => Set<HabitEntry>();
    public DbSet<SleepScore> SleepScores => Set<SleepScore>();
    public DbSet<UserExperiment> UserExperiments => Set<UserExperiment>();

    public DbSet<Report> Reports => Set<Report>();
    public DbSet<CreditTransaction> CreditTransactions => Set<CreditTransaction>();
    public DbSet<CreditPackage> CreditPackages => Set<CreditPackage>();
    public DbSet<Referral> Referrals => Set<Referral>();
    public DbSet<Order> Orders => Set<Order>();

    public DbSet<ArticleType> ArticleTypes => Set<ArticleType>();
    public DbSet<Article> Articles => Set<Article>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<ArticleTag> ArticleTags => Set<ArticleTag>();
    public DbSet<ArticleComment> ArticleComments => Set<ArticleComment>();
    public DbSet<ArticleLike> ArticleLikes => Set<ArticleLike>();

    public DbSet<EquipmentCategory> EquipmentCategories => Set<EquipmentCategory>();
    public DbSet<Equipment> Equipment => Set<Equipment>();
    public DbSet<EquipmentComment> EquipmentComments => Set<EquipmentComment>();
    public DbSet<EquipmentLike> EquipmentLikes => Set<EquipmentLike>();
    public DbSet<EquipmentTranslation> EquipmentTranslations => Set<EquipmentTranslation>();

    public DbSet<WriterApplication> WriterApplications => Set<WriterApplication>();

    public DbSet<AccountActivityDay> AccountActivityDays => Set<AccountActivityDay>();
    public DbSet<ArticleVisitDay> ArticleVisitDays => Set<ArticleVisitDay>();
    public DbSet<SiteActivityCollection> SiteActivityCollections => Set<SiteActivityCollection>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<SupportRequest> SupportRequests => Set<SupportRequest>();
    public DbSet<SupportMessage> SupportMessages => Set<SupportMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<AccountActivityDay>(b =>
        {
            b.HasKey(a => new { a.Date, a.UserId });
            b.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ArticleVisitDay>().HasKey(a => new { a.Date, a.ArticleId });
        // Les compteurs anonymes restent disponibles après suppression d'un article.
        modelBuilder.Entity<SiteActivityCollection>().Property(a => a.Id).ValueGeneratedNever();

        ConfigureAppUser(modelBuilder);
        ConfigureUserPreference(modelBuilder);

        ConfigureSleepEntry(modelBuilder);
        ConfigureHabitEntry(modelBuilder);
        ConfigureSleepScore(modelBuilder);
        ConfigureUserExperiment(modelBuilder);

        ConfigureReport(modelBuilder);
        ConfigureCreditTransaction(modelBuilder);
        ConfigureCreditPackage(modelBuilder);
        ConfigureReferral(modelBuilder);
        ConfigureOrder(modelBuilder);

        ConfigureArticleType(modelBuilder);
        ConfigureArticle(modelBuilder);
        ConfigureTag(modelBuilder);
        ConfigureArticleTag(modelBuilder);
        ConfigureArticleComment(modelBuilder);
        ConfigureArticleLike(modelBuilder);

        ConfigureEquipmentCategory(modelBuilder);
        ConfigureEquipment(modelBuilder);
        ConfigureEquipmentComment(modelBuilder);
        ConfigureEquipmentLike(modelBuilder);
        ConfigureEquipmentTranslation(modelBuilder);

        ConfigureAuditLog(modelBuilder);
        var application = modelBuilder.Entity<WriterApplication>();
        // Plusieurs candidatures par compte (nouvelle candidature après refus, #65), une seule en attente :
        // garanti par la base, même en cas d'envois simultanés.
        application.HasIndex(x => x.UserId);
        application.HasIndex(x => x.UserId, "IX_WriterApplications_UserId_Pending").IsUnique().HasFilter("[Status] = 'Pending'");
        application.Property(x => x.Motivation).HasMaxLength(5000).IsRequired();
        application.Property(x => x.RejectionReason).HasMaxLength(2000);
        application.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        application.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        application.HasOne(x => x.ReviewedByUser).WithMany().HasForeignKey(x => x.ReviewedByUserId).OnDelete(DeleteBehavior.NoAction);

        ConfigureSupport(modelBuilder);

        ReferenceData.Seed(modelBuilder);
    }

    /// <summary>Assistance (#109) : demandes supprimées avec le compte, messages avec leur demande.</summary>
    private static void ConfigureSupport(ModelBuilder modelBuilder)
    {
        var request = modelBuilder.Entity<SupportRequest>();
        request.Property(x => x.Topic).HasConversion<string>().HasMaxLength(20);
        request.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        request.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        request.HasIndex(x => new { x.UserId, x.UpdatedAt });
        request.HasIndex(x => new { x.Status, x.UpdatedAt });

        var message = modelBuilder.Entity<SupportMessage>();
        message.Property(x => x.Body).HasMaxLength(2000).IsRequired();
        message.Property(x => x.StaffUserId).HasMaxLength(450);
        message.HasOne(x => x.Request).WithMany(x => x.Messages).HasForeignKey(x => x.SupportRequestId).OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureAppUser(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<AppUser>();

        entity.Property(x => x.Timezone)
            .HasMaxLength(100);

        entity.Property(x => x.WeeklySummaryEmail).HasMaxLength(256);

        entity.Property(x => x.TargetSleepHours)
            .HasPrecision(4, 2);

        entity.Property(x => x.Goal)
            .HasMaxLength(500);

        entity.Property(x => x.Status)
            .HasConversion<int>();

        entity.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_AppUser_TargetSleepHours",
                "TargetSleepHours > 0 AND TargetSleepHours <= 24");

            table.HasCheckConstraint(
                "CK_AppUser_Status",
                "Status IN (0, 1, 2)");
        });
    }

    private static void ConfigureUserPreference(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<UserPreference>();

        entity.HasIndex(x => x.UserId)
            .IsUnique();

        entity.Property(x => x.PreferredLanguage)
            .HasMaxLength(10)
            .IsRequired();

        // Enum ouvert : stocké en texte et sans CHECK, pour ajouter un thème sans migration
        entity.Property(x => x.Theme)
            .HasConversion<string>()
            .HasMaxLength(50);

        entity.HasOne(x => x.User)
            .WithOne(x => x.UserPreference)
            .HasForeignKey<UserPreference>(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureSleepEntry(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<SleepEntry>();

        entity.Property(x => x.RecordedTimeZoneId).HasMaxLength(100);

        entity.HasIndex(x => new { x.UserId, x.Date })
            .IsUnique();

        entity.HasOne(x => x.User)
            .WithMany(x => x.SleepEntries)
            .HasForeignKey(x => x.UserId)
            // Suppression de compte : les données personnelles partent avec le compte
            .OnDelete(DeleteBehavior.Cascade);

        entity.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_SleepEntry_SleepOnsetMinutes",
                "SleepOnsetMinutes >= 0");

            table.HasCheckConstraint(
                "CK_SleepEntry_Awakenings",
                "Awakenings >= 0");

            table.HasCheckConstraint(
                "CK_SleepEntry_QualityRating",
                "QualityRating BETWEEN 1 AND 10");

            table.HasCheckConstraint(
                "CK_SleepEntry_RefreshmentRating",
                "RefreshmentRating BETWEEN 1 AND 10");
        });
    }

    private static void ConfigureHabitEntry(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<HabitEntry>();

        entity.Property(x => x.RecordedTimeZoneId).HasMaxLength(100);

        entity.HasIndex(x => new { x.UserId, x.Date })
            .IsUnique();

        entity.HasOne(x => x.User)
            .WithMany(x => x.HabitEntries)
            .HasForeignKey(x => x.UserId)
            // Suppression de compte : les données personnelles partent avec le compte
            .OnDelete(DeleteBehavior.Cascade);

        entity.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_HabitEntry_AlcoholDrinks",
                "AlcoholDrinks >= 0");

            table.HasCheckConstraint(
                "CK_HabitEntry_ScreenMinutesBeforeBed",
                "ScreenMinutesBeforeBed >= 0");

            table.HasCheckConstraint(
                "CK_HabitEntry_ExerciseMinutes",
                "ExerciseMinutes >= 0");

            table.HasCheckConstraint(
                "CK_HabitEntry_StressLevel",
                "StressLevel BETWEEN 1 AND 10");

            table.HasCheckConstraint(
                "CK_HabitEntry_NapMinutes",
                "NapMinutes >= 0");
        });
    }

    private static void ConfigureUserExperiment(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<UserExperiment>();

        // Une seule expérience retenue par utilisateur (en cours, ou la dernière terminée) : un double envoi de
        // « Commencer » ne peut pas en créer deux
        entity.HasIndex(x => x.UserId)
            .IsUnique();

        entity.Property(x => x.ExperimentKey)
            .HasMaxLength(40)
            .IsRequired();

        entity.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            // Suppression de compte : les données personnelles partent avec le compte
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureSleepScore(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<SleepScore>();

        entity.HasIndex(x => new { x.UserId, x.Date })
            .IsUnique();

        entity.HasOne(x => x.User)
            .WithMany(x => x.SleepScores)
            .HasForeignKey(x => x.UserId)
            // Suppression de compte : les données personnelles partent avec le compte
            .OnDelete(DeleteBehavior.Cascade);

        entity.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_SleepScore_DurationScore",
                "DurationScore BETWEEN 0 AND 40");

            table.HasCheckConstraint(
                "CK_SleepScore_QualityScore",
                "QualityScore BETWEEN 0 AND 30");

            table.HasCheckConstraint(
                "CK_SleepScore_RoutineScore",
                "RoutineScore BETWEEN 0 AND 30");

            table.HasCheckConstraint(
                "CK_SleepScore_TotalScore",
                "TotalScore BETWEEN 0 AND 100");

            table.HasCheckConstraint(
                "CK_SleepScore_HabitScore",
                "HabitScore BETWEEN 0 AND 100");
        });
    }

    private static void ConfigureReport(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Report>();

        entity.Property(x => x.PdfPath)
            .HasMaxLength(1000);

        entity.HasOne(x => x.User)
            .WithMany(x => x.Reports)
            .HasForeignKey(x => x.UserId)
            // Suppression de compte : les données personnelles partent avec le compte
            .OnDelete(DeleteBehavior.Cascade);

        entity.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_Report_DateRange",
                "DateRangeEnd >= DateRangeStart");
        });
    }

    private static void ConfigureCreditTransaction(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<CreditTransaction>();

        entity.Property(x => x.Type)
            .HasConversion<int>();

        entity.Property(x => x.ReferenceId)
            .HasMaxLength(450)
            .IsRequired();

        entity.HasOne(x => x.User)
            .WithMany(x => x.CreditTransactions)
            .HasForeignKey(x => x.UserId)
            // Suppression de compte : transactions gardées pour la comptabilité, anonymisées (UserId mis à null)
            .OnDelete(DeleteBehavior.SetNull);

        entity.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_CreditTransaction_Balance",
                "Balance >= 0");
        });
    }

    private static void ConfigureReferral(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Referral>();
        entity.HasIndex(r => r.ReferredUserId).IsUnique();
        entity.HasOne<AppUser>().WithMany().HasForeignKey(r => r.ReferredUserId).OnDelete(DeleteBehavior.Cascade);
        // Les liens sortants sont retirés par AccountService pour garder un seul chemin de cascade.
        entity.HasOne<AppUser>().WithMany().HasForeignKey(r => r.ReferrerUserId).OnDelete(DeleteBehavior.NoAction);
        entity.ToTable(table => table.HasCheckConstraint("CK_Referral_DifferentAccounts", "ReferrerUserId <> ReferredUserId"));
    }

    private static void ConfigureCreditPackage(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<CreditPackage>();

        entity.Property(x => x.Name)
            .HasMaxLength(100)
            .IsRequired();

        entity.Property(x => x.PriceUsd)
            .HasPrecision(10, 2);

        entity.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_CreditPackage_Credits",
                "Credits > 0");

            table.HasCheckConstraint(
                "CK_CreditPackage_PriceUsd",
                "PriceUsd >= 0");
        });
    }

    private static void ConfigureOrder(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Order>();

        entity.HasIndex(x => x.StripeSessionId)
            .IsUnique();

        entity.Property(x => x.StripeSessionId)
            .HasMaxLength(500)
            .IsRequired();

        entity.Property(x => x.AmountUsd)
            .HasPrecision(10, 2);

        entity.Property(x => x.Status)
            .HasConversion<int>();

        entity.HasOne(x => x.User)
            .WithMany(x => x.Orders)
            .HasForeignKey(x => x.UserId)
            // Suppression de compte : commandes gardées pour la comptabilité, anonymisées (UserId mis à null)
            .OnDelete(DeleteBehavior.SetNull);

        // Restrict : un forfait déjà vendu ne peut pas être supprimé (le passer à IsActive = false)
        entity.HasOne(x => x.CreditPackage)
            .WithMany(x => x.Orders)
            .HasForeignKey(x => x.CreditPackageId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_Order_AmountUsd",
                "AmountUsd >= 0");

            table.HasCheckConstraint(
                "CK_Order_Status",
                "Status IN (0, 1, 2)");

            table.HasCheckConstraint(
                "CK_Order_CreditsGranted",
                "CreditsGranted >= 0");
        });
    }

    private static void ConfigureArticleType(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<ArticleType>();

        entity.HasIndex(x => x.Name)
            .IsUnique();

        entity.Property(x => x.Name)
            .HasMaxLength(100)
            .IsRequired();
    }

    private static void ConfigureArticle(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Article>();
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
        entity.Property(x => x.RejectionReason).HasMaxLength(2000);
        entity.Property(x => x.SubmissionToken).HasMaxLength(32);

        entity.HasIndex(x => x.Slug)
            .IsUnique();

        entity.Property(x => x.Title)
            .HasMaxLength(200)
            .IsRequired();

        entity.Property(x => x.Slug)
            .HasMaxLength(200)
            .IsRequired();

        // Restrict : un type utilisé par des articles ne peut pas être supprimé
        entity.HasOne(x => x.Type)
            .WithMany(x => x.Articles)
            .HasForeignKey(x => x.TypeId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.Summary)
            .HasMaxLength(1000)
            .IsRequired();

        entity.Property(x => x.CoverImageUrl)
            .HasMaxLength(1000);

        entity.HasOne(x => x.Author)
            .WithMany(x => x.Articles)
            .HasForeignKey(x => x.AuthorUserId)
            // Restrict : un admin auteur d'articles ne peut pas supprimer son compte avant que
            // ses articles soient réattribués. Ce Restrict évite aussi un double chemin de cascade
            // (AspNetUsers → Articles → ArticleComments / ArticleLikes), refusé par SQL Server.
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureTag(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Tag>();

        entity.HasIndex(x => x.Name)
            .IsUnique();

        entity.Property(x => x.Name)
            .HasMaxLength(100)
            .IsRequired();
    }

    private static void ConfigureArticleTag(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<ArticleTag>();

        entity.HasKey(x => new { x.ArticleId, x.TagId });

        entity.HasOne(x => x.Article)
            .WithMany(x => x.ArticleTags)
            .HasForeignKey(x => x.ArticleId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasOne(x => x.Tag)
            .WithMany(x => x.ArticleTags)
            .HasForeignKey(x => x.TagId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureArticleComment(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<ArticleComment>();

        entity.HasOne(x => x.User)
            .WithMany(x => x.ArticleComments)
            .HasForeignKey(x => x.UserId)
            // Suppression de compte : les données personnelles partent avec le compte
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasOne(x => x.Article)
            .WithMany(x => x.Comments)
            .HasForeignKey(x => x.ArticleId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureArticleLike(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<ArticleLike>();

        entity.HasIndex(x => new { x.UserId, x.ArticleId })
            .IsUnique();

        entity.HasOne(x => x.User)
            .WithMany(x => x.ArticleLikes)
            .HasForeignKey(x => x.UserId)
            // Suppression de compte : les données personnelles partent avec le compte
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasOne(x => x.Article)
            .WithMany(x => x.Likes)
            .HasForeignKey(x => x.ArticleId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureEquipmentCategory(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<EquipmentCategory>();

        entity.HasIndex(x => x.Name)
            .IsUnique();

        entity.Property(x => x.Name)
            .HasMaxLength(100)
            .IsRequired();
    }

    private static void ConfigureEquipment(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Equipment>();

        entity.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();

        entity.Property(x => x.ImageUrl)
            .HasMaxLength(1000);

        entity.Property(x => x.AffiliateUrl)
            .HasMaxLength(1000)
            .IsRequired();

        // Restrict : une catégorie utilisée par du matériel ne peut pas être supprimée
        entity.HasOne(x => x.Category)
            .WithMany(x => x.Equipment)
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureEquipmentComment(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<EquipmentComment>();

        entity.HasOne(x => x.User)
            .WithMany(x => x.EquipmentComments)
            .HasForeignKey(x => x.UserId)
            // Suppression de compte : les données personnelles partent avec le compte
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasOne(x => x.Equipment)
            .WithMany(x => x.Comments)
            .HasForeignKey(x => x.EquipmentId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureEquipmentLike(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<EquipmentLike>();

        entity.HasIndex(x => new { x.UserId, x.EquipmentId })
            .IsUnique();

        entity.HasOne(x => x.User)
            .WithMany(x => x.EquipmentLikes)
            .HasForeignKey(x => x.UserId)
            // Suppression de compte : les données personnelles partent avec le compte
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasOne(x => x.Equipment)
            .WithMany(x => x.Likes)
            .HasForeignKey(x => x.EquipmentId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureEquipmentTranslation(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<EquipmentTranslation>();

        // Une seule traduction par produit et par langue
        entity.HasKey(x => new { x.EquipmentId, x.Language });

        // Le français est dans Equipment : la table ne garde que l'anglais et l'espagnol
        entity.ToTable(t => t.HasCheckConstraint("CK_EquipmentTranslation_Language", "Language IN ('en', 'es')"));

        entity.Property(x => x.Language)
            .HasMaxLength(2)
            .IsRequired();

        entity.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();

        entity.Property(x => x.Description)
            .IsRequired();

        entity.HasOne(x => x.Equipment)
            .WithMany(x => x.Translations)
            .HasForeignKey(x => x.EquipmentId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureAuditLog(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<AuditLog>();

        // Enums ouverts : stockés en texte et sans CHECK, pour ajouter une action ou une catégorie
        // sans migration (et sans dépendre de l'ordre des valeurs dans l'enum)
        entity.Property(x => x.Action)
            .HasConversion<string>()
            .HasMaxLength(50);

        entity.Property(x => x.Category)
            .HasConversion<string>()
            .HasMaxLength(50);

        entity.Property(x => x.IpAddress)
            .HasMaxLength(45);

        entity.HasOne(x => x.PerformedByUser)
            .WithMany(x => x.PerformedAuditLogs)
            .HasForeignKey(x => x.PerformedByUserId)
            // Suppression de compte : journal gardé, anonymisé. SQL Server refuse deux actions
            // automatiques de AuditLogs vers AspNetUsers : celle-ci reste NO ACTION en base.
            // TODO (suppression de compte) : mettre PerformedByUserId à null avant de supprimer l'utilisateur
            // (ExecuteUpdate), sinon la base refuse la suppression.
            .OnDelete(DeleteBehavior.ClientSetNull);

        entity.HasOne(x => x.AffectedUser)
            .WithMany(x => x.AffectedAuditLogs)
            .HasForeignKey(x => x.AffectedUserId)
            // Suppression de compte : journal gardé, anonymisé par la base (AffectedUserId mis à null)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

# Diagramme entité-relation (ER)

Modèle de données de SleepTrack tel qu'il est dans le code (`Data/ApplicationDbContext.cs` et migrations EF Core), incluant la migration `CandidaturesRedacteurs` (#41).

Le diagramme d'origine (`export/er_diagrame/sleeptracker_er_diagramme.png`) montre le modèle avant ces ajouts. Ce fichier, en Mermaid, s'affiche directement dans GitLab et se met à jour avec le code.

Tables d'Identity non détaillées : `AspNetRoleClaims`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`.

```mermaid
erDiagram
    WriterApplication {
        int Id PK
        string UserId FK "unique"
        string Motivation "max 5000"
        binary CvContent "nullable, privé, supprimé après décision"
        string Status "Pending, Accepted, Rejected"
        datetime SubmittedAt
        datetime DecidedAt "nullable"
        string ReviewedByUserId FK "nullable"
        string RejectionReason "nullable, max 2000"
    }
    AppUser ||--o| WriterApplication : "dépose"
    AppUser |o--o{ WriterApplication : "examine"
    AppUser {
        string Id PK
        date DateOfBirth
        string Timezone
        decimal TargetSleepHours "0 < x <= 24"
        string Goal
        datetime CreatedAt
        datetime UpdatedAt
        datetime LastLoginAt "nullable"
        int Status "AccountStatus : 0, 1, 2"
    }
    IdentityRole {
        string Id PK
        string Name
    }
    AppUserRole {
        string UserId PK, FK
        string RoleId PK, FK
    }
    UserPreference {
        int Id PK
        string UserId FK, UK
        string PreferredLanguage
        string Theme "enum ouvert, texte"
        bool AutomaticTheme
    }
    SleepEntry {
        int Id PK
        string UserId FK "UK avec Date"
        date Date
        time Bedtime
        time WakeTime
        int SleepOnsetMinutes ">= 0"
        int Awakenings ">= 0"
        int QualityRating "1 à 10"
        int RefreshmentRating "1 à 10"
        string Notes "nullable"
        datetime CreatedAt
    }
    HabitEntry {
        int Id PK
        string UserId FK "UK avec Date"
        date Date
        time CaffeineLastTime "nullable"
        int AlcoholDrinks ">= 0"
        int ScreenMinutesBeforeBed ">= 0"
        int ExerciseMinutes ">= 0"
        int StressLevel "1 à 10"
        int NapMinutes ">= 0"
        string Notes "nullable"
    }
    SleepScore {
        int Id PK
        string UserId FK "UK avec Date"
        date Date
        int DurationScore "0 à 40"
        int QualityScore "0 à 30"
        int RoutineScore "0 à 30"
        int TotalScore "0 à 100"
        string ComponentsJson
        int HabitScore "0 à 100"
    }
    Report {
        int Id PK
        string UserId FK
        date DateRangeStart
        date DateRangeEnd ">= DateRangeStart"
        string ScoresJson
        string RecommendationsJson
        string PdfPath "nullable"
        datetime CreatedAt
    }
    CreditTransaction {
        int Id PK
        string UserId FK "nullable (compte supprimé)"
        int Type "FreeGrant, Purchase, Spend"
        int Amount
        int Balance ">= 0"
        string ReferenceId
        datetime CreatedAt
    }
    CreditPackage {
        int Id PK
        string Name
        int Credits "> 0"
        decimal PriceUsd ">= 0"
        bool IsActive
    }
    Order {
        int Id PK
        string UserId FK "nullable (compte supprimé)"
        int CreditPackageId FK "nullable"
        string StripeSessionId UK
        decimal AmountUsd ">= 0, prix au moment de l'achat"
        int Status "Pending, Completed, Canceled"
        int CreditsGranted ">= 0"
        datetime CreatedAt
    }
    ArticleType {
        int Id PK
        string Name UK
    }
    Article {
        int Id PK
        string AuthorUserId FK
        int TypeId FK
        string Title
        string Slug UK
        string Summary
        string Body
        string CoverImageUrl "nullable"
        datetime PublishedAt "nullable"
        bool IsFeatured
        string Status "Draft, Submitted, Published, Rejected"
        bool RequiresReview "fixé à la création"
        string RejectionReason "nullable, max 2000"
        string SubmissionToken "nullable, version de soumission"
    }
    Tag {
        int Id PK
        string Name UK
    }
    ArticleTag {
        int ArticleId PK, FK
        int TagId PK, FK
    }
    ArticleComment {
        int Id PK
        string UserId FK
        int ArticleId FK
        string Content
        datetime CreatedAt
    }
    ArticleLike {
        int Id PK
        string UserId FK "UK avec ArticleId"
        int ArticleId FK
        datetime CreatedAt
    }
    EquipmentCategory {
        int Id PK
        string Name UK
    }
    Equipment {
        int Id PK
        int CategoryId FK
        string Name
        string Description
        string ImageUrl "nullable"
        string AffiliateUrl
        int DisplayOrder
        long AffiliateClickCount "ajout validé #39"
        bool IsFeatured
        bool IsSponsored
    }
    EquipmentComment {
        int Id PK
        string UserId FK
        int EquipmentId FK
        string Content
        datetime CreatedAt
    }
    EquipmentLike {
        int Id PK
        string UserId FK "UK avec EquipmentId"
        int EquipmentId FK
        datetime CreatedAt
    }
    AuditLog {
        int Id PK
        string PerformedByUserId FK "nullable (compte supprimé)"
        string AffectedUserId FK "nullable"
        string Action "enum ouvert, texte"
        string Category "enum ouvert, texte"
        string Details "nullable"
        string IpAddress "nullable"
        datetime CreatedAt
    }

    AppUser ||--o{ AppUserRole : "a"
    IdentityRole ||--o{ AppUserRole : "attribué via"
    AppUser ||--o| UserPreference : "a"
    AppUser ||--o{ SleepEntry : "saisit"
    AppUser ||--o{ HabitEntry : "saisit"
    AppUser ||--o{ SleepScore : "obtient"
    AppUser ||--o{ Report : "génère"
    AppUser |o--o{ CreditTransaction : "possède"
    AppUser |o--o{ Order : "passe"
    CreditPackage |o--o{ Order : "acheté dans"
    AppUser ||--o{ Article : "écrit"
    ArticleType ||--o{ Article : "classe"
    Article ||--o{ ArticleTag : "porte"
    Tag ||--o{ ArticleTag : "étiquette"
    Article ||--o{ ArticleComment : "reçoit"
    Article ||--o{ ArticleLike : "reçoit"
    AppUser ||--o{ ArticleComment : "écrit"
    AppUser ||--o{ ArticleLike : "donne"
    EquipmentCategory ||--o{ Equipment : "classe"
    Equipment ||--o{ EquipmentComment : "reçoit"
    Equipment ||--o{ EquipmentLike : "reçoit"
    AppUser ||--o{ EquipmentComment : "écrit"
    AppUser ||--o{ EquipmentLike : "donne"
    AppUser |o--o{ AuditLog : "effectue"
    AppUser |o--o{ AuditLog : "concerne"
```

## Ajouts au modèle client (#26), à faire valider

Le cahier des charges (section 5) demande de conserver fidèlement le modèle du client. Ces ajouts gardent toutes ses données, mais en changent la forme :

| Ajout | Remplace | Pourquoi |
|---|---|---|
| `ArticleType` | `Article.Type` (texte libre) | Liste fixe pour les filtres de /articles, modifiable sans migration |
| `Tag` + `ArticleTag` | `Article.Tags` (texte séparé par des virgules) | Filtrer par tag sans découper du texte, sans doublons |
| `EquipmentCategory` | `Equipment.Category` (texte libre) | Liste fixe pour les filtres de /equipment, modifiable sans migration |
| `CreditPackage` + `Order.CreditPackageId` | Forfait 30 crédits / 10 $ US codé en dur | Changer le prix ou ajouter un forfait sans toucher au code. `Order.AmountUsd` et `CreditsGranted` restent le prix payé |

Autres changements de schéma :

- `UserPreference.Theme`, `AuditLog.Action` et `AuditLog.Category` sont stockés en texte (nom de la valeur de l'enum), sans contrainte CHECK : ajouter une valeur ne demande plus de migration. `AccountStatus`, `CreditTransactionType` et `OrderStatus` restent des entiers avec CHECK (listes fermées).
- `CreditTransaction.UserId`, `Order.UserId` et `AuditLog.PerformedByUserId` deviennent nullables, pour l'anonymisation à la suppression du compte.

## Suppression d'un compte

| Données | Comportement | Règle en base |
|---|---|---|
| `UserPreference`, `SleepEntry`, `HabitEntry`, `SleepScore`, `Report`, commentaires et likes | Supprimées avec le compte | `CASCADE` |
| `Order`, `CreditTransaction` | Gardées, `UserId` mis à null (anonymisées) | `SET NULL` |
| `AuditLog.AffectedUserId` | Gardé, mis à null | `SET NULL` |
| `AuditLog.PerformedByUserId` | Gardé, mis à null **par le code** avant la suppression | `NO ACTION` : SQL Server refuse deux actions automatiques de `AuditLogs` vers `AspNetUsers` |
| `WriterApplication.UserId` | Candidature et CV supprimés avec le candidat | `CASCADE` |
| `WriterApplication.ReviewedByUserId` | Mis à null par le code avant suppression de l’examinateur | `NO ACTION` |
| `Article.AuthorUserId` | Suppression bloquée tant que l'admin a des articles (les réattribuer d'abord) | `NO ACTION` |

Les tables de référence (`ArticleType`, `EquipmentCategory`, `CreditPackage`) ne peuvent pas être supprimées tant qu'une ligne les utilise. Un forfait retiré de la vente passe à `IsActive = false`.

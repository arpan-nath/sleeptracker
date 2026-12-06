namespace sleeptracker.Enums;

// Enum ouvert : stocké en texte dans la base (nom de la valeur). Ne jamais renommer une valeur existante.
public enum AuditAction
{
    Login = 0,
    Logout = 1,
    UpdateProfile = 2,
    ChangeUserStatus = 3,
    CreateAdmin = 4,
    DisableAdmin = 5,
    AssignAdminRole = 6,
    ChangeAdminRole = 7,
    CreateArticle = 8,
    UpdateArticle = 9,
    DeleteArticle = 10,
    ModerateComment = 11,
    CreateEquipment = 12,
    UpdateEquipment = 13,
    DeleteEquipment = 14,
    PurchaseCredits = 15,
    GenerateReport = 16,
    DownloadReport = 17,
    SendReportByEmail = 18,
    ExportUserData = 19,
    DeleteAccount = 20,
    ReviewWriterApplication = 21,
    CreateAccount = 22,
    PublishArticle = 23,
    UnpublishArticle = 24,
    SubmitArticle = 25,
    RejectArticle = 26,
    GenerateAdminReport = 27,
    DownloadAdminReport = 28
}

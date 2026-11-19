namespace sleeptracker.Enums;

// Enum ouvert : stocké en texte dans la base (nom de la valeur). Ne jamais renommer une valeur existante.
public enum AuditCategory
{
    Authentication = 0,
    UserManagement = 1,
    AdminManagement = 2,
    Article = 3,
    Equipment = 4,
    Credit = 5,
    Report = 6
}

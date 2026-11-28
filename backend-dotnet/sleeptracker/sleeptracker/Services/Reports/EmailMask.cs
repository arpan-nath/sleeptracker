// Services/Reports/EmailMask.cs — adresse affichée masquée (« a•••@exemple.com ») : on reconnaît son compte sans
// exposer l'adresse complète à l'écran.
namespace sleeptracker.Services.Reports;

public static class EmailMask
{
    public static string? Mask(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        var at = email.LastIndexOf('@');
        if (at <= 0 || at == email.Length - 1) return "•••";
        return string.Concat(email.AsSpan(0, 1), "•••", email.AsSpan(at));
    }
}

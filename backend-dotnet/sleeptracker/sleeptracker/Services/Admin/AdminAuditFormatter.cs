using System.Text.Json;
using Microsoft.Extensions.Localization;
using sleeptracker.Enums;

namespace sleeptracker.Services;

public static class AdminAuditFormatter
{
    // Repère de lecture déduit de l’action, jamais un diagnostic d’incident ou un résultat d’exécution.
    public static string Importance(AuditAction action) => action switch
    {
        AuditAction.DeleteAccount or AuditAction.DeleteArticle or AuditAction.DeleteEquipment => "deletion",
        AuditAction.ChangeUserStatus or AuditAction.CreateAdmin or AuditAction.DisableAdmin
            or AuditAction.AssignAdminRole or AuditAction.ChangeAdminRole or AuditAction.ExportUserData
            or AuditAction.SendReportByEmail or AuditAction.PurchaseCredits or AuditAction.ReviewWriterApplication
            or AuditAction.ModerateComment or AuditAction.PublishArticle or AuditAction.UnpublishArticle
            or AuditAction.RejectArticle => "sensitive",
        AuditAction.UpdateProfile or AuditAction.CreateAccount or AuditAction.CreateArticle or AuditAction.UpdateArticle
            or AuditAction.CreateEquipment or AuditAction.UpdateEquipment or AuditAction.SubmitArticle => "change",
        AuditAction.Login or AuditAction.Logout or AuditAction.GenerateReport or AuditAction.DownloadReport => "routine",
        _ => "unknown"
    };

    public static string ActionKey(AuditAction action) => "AuditAction." + action;
    public static string CategoryKey(AuditCategory category) => "AuditCategory." + category;

    public static string FormatDetails(string? details, IStringLocalizer localizer)
    {
        if (string.IsNullOrWhiteSpace(details)) return "—";
        var trimmed = details.Trim();

        if (trimmed.StartsWith('{'))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed);
                var root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    var missingId = false;
                    foreach (var field in new[] { "ArticleId", "EquipmentId", "ReportId", "OrderId" })
                    {
                        if (!root.TryGetProperty(field, out var id)) continue;
                        if (id.ValueKind == JsonValueKind.Number && id.TryGetInt32(out var number))
                            return localizer["Item #{0}", number].Value;
                        missingId |= id.ValueKind == JsonValueKind.Null;
                    }
                    if (root.TryGetProperty("Slug", out var slug) && slug.ValueKind == JsonValueKind.String)
                        return slug.GetString()!;
                    if (missingId) return "—";
                    if (root.TryGetProperty("Roles", out var rolesEl) && rolesEl.ValueKind == JsonValueKind.Array)
                        return string.Join(", ", rolesEl.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.String).Select(r => localizer[r.GetString()!].Value));
                    if (root.TryGetProperty("PreviousStatus", out var prevEl) && root.TryGetProperty("Status", out var statusEl))
                    {
                        var prev = prevEl.GetString();
                        var next = statusEl.GetString();
                        if (!string.IsNullOrWhiteSpace(prev) && !string.IsNullOrWhiteSpace(next))
                            return $"{localizer[prev].Value} → {localizer[next].Value}";
                    }
                    if (root.TryGetProperty("Role", out var roleEl) && root.TryGetProperty("Assigned", out var assignedEl)
                        && (assignedEl.ValueKind == JsonValueKind.True || assignedEl.ValueKind == JsonValueKind.False))
                    {
                        var role = roleEl.GetString();
                        if (!string.IsNullOrWhiteSpace(role))
                        {
                            var verb = assignedEl.GetBoolean() ? localizer["Assigned"].Value : localizer["Removed"].Value;
                            return $"{verb}: {localizer[role].Value}";
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Texte brut conservé en repli ci-dessous
            }
        }

        if (string.Equals(trimmed, "Accepted: Redacteur", StringComparison.Ordinal))
            return $"{localizer["Accepted"].Value}: {localizer["Redacteur"].Value}";
        if (string.Equals(trimmed, "Rejected", StringComparison.Ordinal))
            return localizer["Rejected"].Value;

        return trimmed.Length > 160 ? trimmed[..157] + "…" : trimmed;
    }
}

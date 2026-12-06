using Microsoft.Extensions.Localization;
using sleeptracker.DTOs.Admin;
using sleeptracker.Enums;
using sleeptracker.Services;

namespace sleeptracker.Controllers.Api.Admin;

/// <summary>
/// Une ligne du journal d'audit pour le client React, avec les mêmes libellés localisés que Views/Admin et
/// Views/AdminAudit (AdminAuditFormatter). Category et Action gardent le nom de l'énumération (filtres, couleur de la pastille).
/// </summary>
public sealed record AdminAuditEntryView(
    int Id, DateTime CreatedAt, string Action, string ActionLabel, string Category, string CategoryLabel, string Importance,
    string? PerformedByUserId, string? PerformedByEmail, string? AffectedUserId, string? AffectedUserEmail,
    bool DeletedAccount, string Details, string? IpAddress)
{
    public static AdminAuditEntryView From(AdminAuditEntryDto entry, IStringLocalizer localizer) => new(
        entry.Id, entry.CreatedAt, entry.Action.ToString(), localizer[AdminAuditFormatter.ActionKey(entry.Action)],
        entry.Category.ToString(), localizer[AdminAuditFormatter.CategoryKey(entry.Category)], AdminAuditFormatter.Importance(entry.Action),
        entry.PerformedByUserId, entry.PerformedByEmail, entry.AffectedUserId, entry.AffectedUserEmail,
        entry.Action == AuditAction.DeleteAccount, AdminAuditFormatter.FormatDetails(entry.Details, localizer), entry.IpAddress);
}

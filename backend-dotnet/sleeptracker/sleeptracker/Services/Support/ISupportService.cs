using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Support;
using sleeptracker.Enums;

namespace sleeptracker.Services.Support;

/// <summary>
/// Assistance (#109) : demandes ouvertes par l'utilisateur, réponses du support, résolution. Partagé par Razor et l'API.
/// Une demande n'est lisible que par son auteur et par les membres du support (rôles relus en base).
/// </summary>
public interface ISupportService
{
    /// <summary>Demandes de l'utilisateur : non résolues d'abord, puis les plus récentes.</summary>
    Task<SupportPageDto> GetMineAsync(string userId, int page, CancellationToken ct = default);

    /// <summary>Nombre de demandes avec une réponse du support non lue.</summary>
    Task<int> CountUnreadAsync(string userId, CancellationToken ct = default);

    /// <summary>Rapports terminés de l'utilisateur, à joindre à une demande (les plus récents d'abord).</summary>
    Task<IReadOnlyList<SupportReportDto>> GetReportOptionsAsync(string userId, CancellationToken ct = default);

    /// <summary>Ouvre une demande avec son premier message. Id de la demande créée si Saved.</summary>
    Task<(SaveResult<SupportResult> Result, int? Id)> CreateAsync(string userId, SupportTopic? topic, string? body, int? reportId,
        CancellationToken ct = default);

    /// <summary>Fil d'une demande de l'utilisateur (null si elle n'est pas à lui), marqué comme lu.</summary>
    Task<SupportThreadDto?> GetForUserAsync(string userId, int id, CancellationToken ct = default);

    Task<SaveResult<SupportResult>> ReplyAsUserAsync(string userId, int id, string? body, CancellationToken ct = default);
    Task<SupportResult> ResolveAsUserAsync(string userId, int id, CancellationToken ct = default);

    /// <summary>Nombre de demandes qui attendent une réponse du support (statut Open).</summary>
    Task<int> CountOpenAsync(CancellationToken ct = default);

    /// <summary>File du support pour un statut. Ouvertes : la plus ancienne sans réponse d'abord.</summary>
    Task<SupportQueueDto> GetQueueAsync(SupportRequestStatus status, int page, CancellationToken ct = default);

    /// <summary>Fil vu par le support, avec le membre qui a écrit chaque réponse ; null sans droit ou introuvable.</summary>
    Task<SupportThreadDto?> GetForStaffAsync(string staffId, int id, CancellationToken ct = default);

    Task<SaveResult<SupportResult>> ReplyAsStaffAsync(string staffId, int id, string? body, CancellationToken ct = default);
    Task<SupportResult> ResolveAsStaffAsync(string staffId, int id, CancellationToken ct = default);
}

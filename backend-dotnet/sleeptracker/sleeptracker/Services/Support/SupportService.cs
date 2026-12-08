// Services/Support/SupportService.cs — demandes d'assistance (#109).
// Statuts : l'utilisateur ouvre ou répond → Open ; le support répond → AwaitingUser ; l'un ou l'autre résout → Resolved
// (fil en lecture seule : une nouvelle demande remplace la réouverture). Aucun courriel : l'utilisateur est averti dans
// l'application (compteur de réponses non lues, message SignalR) ; le support aussi (compteur des demandes ouvertes,
// message SignalR sur /hubs/support).
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Support;
using sleeptracker.Enums;
using sleeptracker.Models;

namespace sleeptracker.Services.Support;

public sealed class SupportService(ApplicationDbContext db, ISupportNotifier notifier, TimeProvider time,
    ILogger<SupportService> logger) : ISupportService
{
    public const int MaxBodyLength = 2000;
    public const int PageSize = 20;
    private const int PreviewLength = 140;

    public async Task<SupportPageDto> GetMineAsync(string userId, int page, CancellationToken ct = default)
    {
        var query = db.SupportRequests.AsNoTracking().Where(r => r.UserId == userId);
        var (pageNumber, pageCount) = Paging(await query.CountAsync(ct), page);
        var items = await Summaries(query
                .OrderBy(r => r.Status == SupportRequestStatus.Resolved)
                .ThenByDescending(r => r.UpdatedAt).ThenByDescending(r => r.Id)
                .Skip((pageNumber - 1) * PageSize).Take(PageSize), withEmail: false)
            .ToListAsync(ct);
        return new(items, pageNumber, pageCount);
    }

    public Task<int> CountUnreadAsync(string userId, CancellationToken ct = default) =>
        db.SupportRequests.CountAsync(r => r.UserId == userId && r.UserHasUnread, ct);

    public async Task<IReadOnlyList<SupportReportDto>> GetReportOptionsAsync(string userId, CancellationToken ct = default) =>
        await db.Reports.AsNoTracking()
            .Where(r => r.UserId == userId && r.PdfPath != null)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Take(50)
            .Select(r => new SupportReportDto(r.Id, r.DateRangeStart, r.DateRangeEnd))
            .ToListAsync(ct);

    public async Task<(SaveResult<SupportResult> Result, int? Id)> CreateAsync(string userId, SupportTopic? topic, string? body,
        int? reportId, CancellationToken ct = default)
    {
        var errors = new List<FieldError>();
        if (topic is not { } chosen || !Enum.IsDefined(chosen))
            errors.Add(new("Topic", "required", "Choose a topic."));
        var text = Normalize(body);
        if (BodyError(text) is { } bodyError) errors.Add(bodyError);
        if (reportId is { } id && !await db.Reports.AnyAsync(r => r.Id == id && r.UserId == userId && r.PdfPath != null, ct))
            errors.Add(new("ReportId", "invalid", "Choose one of your reports, or none."));
        if (errors.Count > 0) return (new(SupportResult.InvalidInput, errors), null);

        var now = Now;
        var request = new SupportRequest
        {
            UserId = userId, Topic = topic!.Value, Status = SupportRequestStatus.Open, ReportId = reportId,
            CreatedAt = now, UpdatedAt = now,
            Messages = [new SupportMessage { Body = text, CreatedAt = now }]
        };
        db.SupportRequests.Add(request);
        await db.SaveChangesAsync(ct);
        await NotifyStaffAsync(request.Id, "created", userId, ct);
        return (SupportResult.Saved, request.Id);
    }

    public async Task<SupportThreadDto?> GetForUserAsync(string userId, int id, CancellationToken ct = default)
    {
        // Ouvrir le fil vaut lecture : le compteur baisse aussi dans les autres onglets
        var marked = await db.SupportRequests.Where(r => r.Id == id && r.UserId == userId && r.UserHasUnread)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.UserHasUnread, false), ct);
        var thread = await ThreadAsync(id, userId, staff: false, ct);
        if (thread is not null && marked > 0) await NotifyAsync(userId, id, "read", ct);
        return thread;
    }

    public async Task<SaveResult<SupportResult>> ReplyAsUserAsync(string userId, int id, string? body, CancellationToken ct = default)
    {
        var text = Normalize(body);
        var request = await StateAsync(id, ct);
        if (request is null || request.UserId != userId) return SupportResult.NotFound;
        if (request.Status == SupportRequestStatus.Resolved) return SupportResult.Resolved;
        if (BodyError(text) is { } error) return new(SupportResult.InvalidInput, [error]);

        var result = await AppendAsync(id, new SupportMessage { Body = text }, SupportRequestStatus.Open, unread: false, ct);
        if (result != SupportResult.Saved) return result;
        // Répondre vaut lecture : le compteur des autres onglets suit
        if (request.UserHasUnread) await NotifyAsync(userId, id, "read", ct);
        await NotifyStaffAsync(id, "reply", userId, ct);
        return result;
    }

    public async Task<SupportResult> ResolveAsUserAsync(string userId, int id, CancellationToken ct = default)
    {
        var request = await StateAsync(id, ct);
        if (request is null || request.UserId != userId) return SupportResult.NotFound;
        var now = Now;
        var resolved = await db.SupportRequests.Where(r => r.Id == id && r.Status != SupportRequestStatus.Resolved)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, SupportRequestStatus.Resolved).SetProperty(r => r.ResolvedAt, now)
                .SetProperty(r => r.UpdatedAt, now).SetProperty(r => r.UserHasUnread, false), ct);
        if (resolved > 0)
        {
            if (request.UserHasUnread) await NotifyAsync(userId, id, "read", ct);
            await NotifyStaffAsync(id, "resolved", userId, ct);
        }
        return SupportResult.Saved;
    }

    public Task<int> CountOpenAsync(CancellationToken ct = default) =>
        db.SupportRequests.CountAsync(r => r.Status == SupportRequestStatus.Open, ct);

    public async Task<SupportQueueDto> GetQueueAsync(SupportRequestStatus status, int page, CancellationToken ct = default)
    {
        var counts = await db.SupportRequests.AsNoTracking().GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        int Count(SupportRequestStatus s) => counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0;

        var query = db.SupportRequests.AsNoTracking().Where(r => r.Status == status);
        var (pageNumber, pageCount) = Paging(Count(status), page);
        var ordered = status switch
        {
            // Au support de répondre : la plus ancienne attente d'abord
            SupportRequestStatus.Open => query.OrderBy(r => r.UpdatedAt).ThenBy(r => r.Id),
            SupportRequestStatus.Resolved => query.OrderByDescending(r => r.ResolvedAt).ThenByDescending(r => r.Id),
            _ => query.OrderByDescending(r => r.UpdatedAt).ThenByDescending(r => r.Id)
        };
        var items = await Summaries(ordered.Skip((pageNumber - 1) * PageSize).Take(PageSize), withEmail: true).ToListAsync(ct);
        return new(items, pageNumber, pageCount, status,
            Count(SupportRequestStatus.Open), Count(SupportRequestStatus.AwaitingUser), Count(SupportRequestStatus.Resolved));
    }

    public async Task<SupportThreadDto?> GetForStaffAsync(string staffId, int id, CancellationToken ct = default) =>
        await IsStaffAsync(staffId, ct) ? await ThreadAsync(id, null, staff: true, ct) : null;

    public async Task<SaveResult<SupportResult>> ReplyAsStaffAsync(string staffId, int id, string? body, CancellationToken ct = default)
    {
        if (!await IsStaffAsync(staffId, ct)) return SupportResult.Forbidden;
        var text = Normalize(body);
        var request = await StateAsync(id, ct);
        if (request is null) return SupportResult.NotFound;
        // Un compte qui a les deux espaces ne répond pas à sa propre demande
        if (request.UserId == staffId) return SupportResult.Forbidden;
        if (request.Status == SupportRequestStatus.Resolved) return SupportResult.Resolved;
        if (BodyError(text) is { } error) return new(SupportResult.InvalidInput, [error]);

        var result = await AppendAsync(id, new SupportMessage { Body = text, FromSupport = true, StaffUserId = staffId },
            SupportRequestStatus.AwaitingUser, unread: true, ct);
        if (result != SupportResult.Saved) return result;
        await NotifyAsync(request.UserId, id, "reply", ct);
        // Les autres membres du support : la demande quitte la file des ouvertes
        await NotifyStaffAsync(id, "answered", staffId, ct);
        return result;
    }

    public async Task<SupportResult> ResolveAsStaffAsync(string staffId, int id, CancellationToken ct = default)
    {
        if (!await IsStaffAsync(staffId, ct)) return SupportResult.Forbidden;
        var request = await StateAsync(id, ct);
        if (request is null) return SupportResult.NotFound;
        if (request.UserId == staffId) return SupportResult.Forbidden;
        var now = Now;
        var resolved = await db.SupportRequests.Where(r => r.Id == id && r.Status != SupportRequestStatus.Resolved)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, SupportRequestStatus.Resolved).SetProperty(r => r.ResolvedAt, now)
                .SetProperty(r => r.UpdatedAt, now), ct);
        if (resolved > 0)
        {
            await NotifyAsync(request.UserId, id, "resolved", ct);
            await NotifyStaffAsync(id, "resolved", staffId, ct);
        }
        return SupportResult.Saved;
    }

    private sealed record RequestState(string UserId, SupportRequestStatus Status, bool UserHasUnread);

    private Task<RequestState?> StateAsync(int id, CancellationToken ct) =>
        db.SupportRequests.AsNoTracking().Where(r => r.Id == id)
            .Select(r => new RequestState(r.UserId, r.Status, r.UserHasUnread)).SingleOrDefaultAsync(ct);

    /// <summary>
    /// Ajoute un message et change le statut en une seule transaction. Le changement de statut est conditionnel : une
    /// demande résolue entre la lecture et l'écriture (l'autre partie a cliqué « Marquer comme résolue ») ne reçoit ni
    /// message ni nouveau statut, et la réponse est refusée (Resolved).
    /// </summary>
    private Task<SupportResult> AppendAsync(int id, SupportMessage message, SupportRequestStatus status, bool unread, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var now = Now;
            var updated = await db.SupportRequests.Where(r => r.Id == id && r.Status != SupportRequestStatus.Resolved)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, status).SetProperty(r => r.UpdatedAt, now)
                    .SetProperty(r => r.UserHasUnread, unread), ct);
            if (updated == 0) return SupportResult.Resolved;
            message.SupportRequestId = id;
            message.CreatedAt = now;
            db.SupportMessages.Add(message);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return SupportResult.Saved;
        });

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    /// <summary>Retours à la ligne unifiés et espaces de début et de fin retirés ; le texte reste tel quel sinon.</summary>
    private static string Normalize(string? body) => (body ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Trim();

    private static FieldError? BodyError(string text) => text.Length is 0 or > MaxBodyLength
        ? new FieldError("Body", text.Length == 0 ? "required" : "too_long", "Write a message of 1 to 2000 characters.")
        : null;

    private static (int Page, int PageCount) Paging(int count, int page)
    {
        var pageCount = Math.Max(1, (int)Math.Ceiling(count / (double)PageSize));
        return (Math.Clamp(page, 1, pageCount), pageCount);
    }

    private IQueryable<SupportRequestSummaryDto> Summaries(IQueryable<SupportRequest> query, bool withEmail) =>
        query.Select(r => new SupportRequestSummaryDto(
            r.Id, r.Topic, r.Status, r.CreatedAt, r.UpdatedAt, r.UserHasUnread,
            r.Messages.OrderBy(m => m.Id).Select(m => m.Body.Length > PreviewLength ? m.Body.Substring(0, PreviewLength) + "…" : m.Body)
                .FirstOrDefault() ?? "",
            withEmail ? r.User.Email ?? r.User.UserName : null));

    private async Task<SupportThreadDto?> ThreadAsync(int id, string? ownerId, bool staff, CancellationToken ct)
    {
        var request = await db.SupportRequests.AsNoTracking()
            .Where(r => r.Id == id && (ownerId == null || r.UserId == ownerId))
            .Select(r => new { r.Id, r.UserId, Email = r.User.Email ?? r.User.UserName ?? r.UserId, r.Topic, r.Status, r.CreatedAt, r.ResolvedAt, r.ReportId })
            .SingleOrDefaultAsync(ct);
        if (request is null) return null;

        var messages = await db.SupportMessages.AsNoTracking()
            .Where(m => m.SupportRequestId == id).OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .Select(m => new SupportMessageDto(m.Id, m.FromSupport, m.Body, m.CreatedAt,
                // Nom du membre du support : jamais montré à l'utilisateur
                staff && m.StaffUserId != null ? db.Users.Where(u => u.Id == m.StaffUserId).Select(u => u.Email).FirstOrDefault() : null))
            .ToListAsync(ct);
        var report = request.ReportId is { } reportId
            ? await db.Reports.AsNoTracking().Where(r => r.Id == reportId && r.UserId == request.UserId && r.PdfPath != null)
                .Select(r => new SupportReportDto(r.Id, r.DateRangeStart, r.DateRangeEnd)).SingleOrDefaultAsync(ct)
            : null;
        return new(request.Id, request.UserId, request.Email, request.Topic, request.Status, request.CreatedAt, request.ResolvedAt,
            request.ReportId, report, messages);
    }

    private Task<bool> IsStaffAsync(string userId, CancellationToken ct) =>
        Staff().AnyAsync(u => u.Id == userId, ct);

    /// <summary>Membres actifs du support, rôles lus en base.</summary>
    private IQueryable<AppUser> Staff() =>
        db.Users.Where(u => u.Status == AccountStatus.Active
            && db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && SupportAccess.Roles.Contains(r.Name!))));

    /// <summary>Avis en temps réel : un échec SignalR ne doit pas annuler une réponse déjà enregistrée.</summary>
    private async Task NotifyAsync(string userId, int requestId, string reason, CancellationToken ct)
    {
        try
        {
            await notifier.SupportUpdatedAsync(userId, requestId, await CountUnreadAsync(userId, ct), reason, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Avis d'assistance non envoyé pour la demande {RequestId}", requestId);
        }
    }

    /// <summary>
    /// Avis au support : la demande a changé et le nombre de demandes ouvertes a pu changer. L'auteur du changement
    /// n'est pas averti de sa propre action (son écran est déjà à jour).
    /// </summary>
    private async Task NotifyStaffAsync(int requestId, string reason, string actorId, CancellationToken ct)
    {
        try
        {
            var staffIds = await Staff().Where(u => u.Id != actorId).Select(u => u.Id).ToListAsync(ct);
            await notifier.SupportQueueUpdatedAsync(staffIds, requestId, await CountOpenAsync(ct), reason, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Avis au support non envoyé pour la demande {RequestId}", requestId);
        }
    }
}

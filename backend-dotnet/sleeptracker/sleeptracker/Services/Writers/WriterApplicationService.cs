using System.Data;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using sleeptracker.Data;
using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Writers;
using sleeptracker.Enums;
using sleeptracker.Models;
using UglyToad.PdfPig;
namespace sleeptracker.Services.Writers;

public sealed class WriterApplicationService(ApplicationDbContext db, IOptions<WriterApplicationOptions> options, TimeProvider time) : IWriterApplicationService
{
    private Expression<Func<WriterApplication, WriterApplicationDto>> Projection => a => new(a.Id,a.UserId,a.User.Email ?? a.User.UserName ?? a.UserId,a.Motivation,a.Status,a.SubmittedAt,a.DecidedAt,a.RejectionReason,
        db.WriterApplications.Count(o=>o.UserId==a.UserId && (o.SubmittedAt<a.SubmittedAt || (o.SubmittedAt==a.SubmittedAt && o.Id<=a.Id))));
    public Task<WriterApplicationDto?> GetMineAsync(string userId, CancellationToken ct = default) =>
        db.WriterApplications.AsNoTracking().Where(a=>a.UserId==userId).OrderByDescending(a=>a.SubmittedAt).ThenByDescending(a=>a.Id).Select(Projection).FirstOrDefaultAsync(ct);
    public async Task<WriterApplicationEligibilityDto> GetEligibilityAsync(string userId, CancellationToken ct = default) =>
        await EligibilityAsync(userId,await HistoryAsync(userId,ct),ct);
    /// <summary>Dernière candidature et admissibilité tirées de la même lecture de l'historique : la page ne mélange pas deux états.</summary>
    public async Task<(WriterApplicationDto? Latest, WriterApplicationEligibilityDto Eligibility)> GetMineWithEligibilityAsync(string userId, CancellationToken ct = default)
    {
        var history=await HistoryAsync(userId,ct);
        return (history.Count>0 ? history[^1] : null, await EligibilityAsync(userId,history,ct));
    }
    private Task<List<WriterApplicationDto>> HistoryAsync(string userId,CancellationToken ct) =>
        db.WriterApplications.AsNoTracking().Where(a=>a.UserId==userId).OrderBy(a=>a.SubmittedAt).ThenBy(a=>a.Id).Select(Projection).ToListAsync(ct);
    /// <summary>Règles de #65 dans l'ordre : compte actif, déjà rédacteur, candidature en attente, limite, délai après refus.</summary>
    private async Task<WriterApplicationEligibilityDto> EligibilityAsync(string userId,IReadOnlyList<WriterApplicationDto> history,CancellationToken ct)
    {
        var count=history.Count;var remaining=Math.Max(0,options.Value.MaxApplications-count);
        var lastRejection=history.Where(a=>a.Status==WriterApplicationStatus.Rejected && a.DecidedAt is not null).Max(a=>a.DecidedAt);
        DateTime? reapplyAt=lastRejection is { } decided ? DateTime.SpecifyKind(decided,DateTimeKind.Utc).AddDays(options.Value.ReapplyDelayDays) : null;
        WriterApplicationResult? blocker=
            !await db.Users.AnyAsync(u=>u.Id==userId && u.Status==AccountStatus.Active,ct) ? WriterApplicationResult.Forbidden
            : await IsWriterAsync(userId,ct) ? WriterApplicationResult.AlreadyWriter
            : history.Any(a=>a.Status==WriterApplicationStatus.Pending) ? WriterApplicationResult.AlreadySubmitted
            // Décision #51 : une nouvelle candidature suit un refus ; une candidature acceptée (rôle retiré depuis) n'en ouvre pas
            : history.Count>0 && history[^1].Status==WriterApplicationStatus.Accepted ? WriterApplicationResult.AlreadyWriter
            : count>=options.Value.MaxApplications ? WriterApplicationResult.LimitReached
            : reapplyAt>time.GetUtcNow().UtcDateTime ? WriterApplicationResult.ReapplyTooSoon
            : null;
        return new(count,remaining,reapplyAt,blocker,options.Value.MaxApplications);
    }
    public Task<WriterApplicationDto?> GetAsync(int id, CancellationToken ct = default) => db.WriterApplications.AsNoTracking().Where(a=>a.Id==id).Select(Projection).SingleOrDefaultAsync(ct);
    public Task<bool> IsWriterAsync(string userId, CancellationToken ct = default) => db.UserRoles.AnyAsync(ur=>ur.UserId==userId && db.Roles.Any(r=>r.Id==ur.RoleId && r.Name=="Redacteur"),ct);
    private Task<bool> CanReviewAsync(string id,CancellationToken ct) => db.Users.AnyAsync(u=>u.Id==id && u.Status==AccountStatus.Active && db.UserRoles.Any(ur=>ur.UserId==id && db.Roles.Any(r=>r.Id==ur.RoleId && WriterReviewAccess.Roles.Contains(r.Name!))),ct);
    public async Task<WriterApplicationPageDto> GetListAsync(int page,CancellationToken ct=default,string? search=null,WriterApplicationStatus? status=null)
    {
        search = (search ?? "").Trim();
        if (search.Length > 256) search = search[..256];
        var query = db.WriterApplications.AsNoTracking();
        if (status.HasValue) query = query.Where(a => a.Status == status.Value);
        if (search.Length > 0)
        {
            var normalized = search.ToUpperInvariant();
            query = query.Where(a => a.User.Email != null && a.User.Email.ToUpper().Contains(normalized));
        }
        var count=await query.CountAsync(ct);var pages=Math.Max(1,(int)Math.Ceiling(count/20d));page=Math.Clamp(page,1,pages);
        var items=await query.OrderBy(a=>a.Status!=WriterApplicationStatus.Pending).ThenByDescending(a=>a.SubmittedAt).ThenBy(a=>a.Id).Skip((page-1)*20).Take(20).Select(Projection).ToListAsync(ct);
        return new(items,page,pages,search,status);
    }
    public async Task<byte[]?> GetCvAsync(string reviewerId,int id,CancellationToken ct=default)
    {
        if(!await CanReviewAsync(reviewerId,ct)) return null;
        return await db.WriterApplications.AsNoTracking().Where(a=>a.Id==id && a.Status==WriterApplicationStatus.Pending).Select(a=>a.CvContent).SingleOrDefaultAsync(ct);
    }
    public async Task<SaveResult<WriterApplicationResult>> SubmitAsync(string userId,string? motivation,string? fileName,Stream cv,CancellationToken ct=default)
    {
        if((await GetEligibilityAsync(userId,ct)).Blocker is { } blocker) return blocker;
        motivation=motivation?.Trim() ?? "";
        if(motivation.Length is 0 or >5000) return Error("Motivation","Write a motivation of 1 to 5000 characters.");
        if(!string.Equals(Path.GetExtension(fileName),".pdf",StringComparison.OrdinalIgnoreCase)) return Error("Cv","Choose a valid, unencrypted PDF CV.");
        using var buffer=new MemoryStream();var chunk=new byte[81920];int read;
        while((read=await cv.ReadAsync(chunk,ct))>0)
        {
            if(buffer.Length+read>options.Value.MaxCvBytes) return Error("Cv","The CV exceeds the allowed size.");
            await buffer.WriteAsync(chunk.AsMemory(0,read),ct);
        }
        var content=buffer.ToArray();
        if(content.Length<5 || !content.AsSpan(0,5).SequenceEqual("%PDF-"u8)) return Error("Cv","Choose a valid, unencrypted PDF CV.");
        try
        {
            // Lecture structurelle uniquement, sans exécuter de scripts ni extraire les images du document.
            using var pdf=PdfDocument.Open(content,new ParsingOptions { UseLenientParsing=false });
            if(pdf.IsEncrypted || pdf.NumberOfPages<1) return Error("Cv","Choose a valid, unencrypted PDF CV.");
        }
        catch(Exception ex) when(ex is not OutOfMemoryException && ex is not OperationCanceledException)
        { return Error("Cv","Choose a valid, unencrypted PDF CV."); }
        // Admissibilité relue et insertion dans la même transaction sérialisable : une décision prise pendant
        // la lecture du PDF (refus, acceptation) ne peut pas faire passer une candidature hors délai ou hors limite.
        // Deux envois simultanés peuvent s'interbloquer sous Serializable (SQL Server, erreur 1205) : la transaction
        // perdante est rejouée et voit alors la candidature gagnante (AlreadySubmitted).
        for(var attempt=1;;attempt++)
        try
        {
            return await db.Database.CreateExecutionStrategy().ExecuteAsync<SaveResult<WriterApplicationResult>>(async()=>
            {
                db.ChangeTracker.Clear();
                await using var transaction=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
                if((await GetEligibilityAsync(userId,ct)).Blocker is { } late) return late;
                db.WriterApplications.Add(new WriterApplication {UserId=userId,Motivation=motivation,CvContent=content,SubmittedAt=time.GetUtcNow().UtcDateTime});
                await db.SaveChangesAsync(ct);await transaction.CommitAsync(ct);
                return WriterApplicationResult.Saved;
            });
        }
        catch(Exception ex) when(attempt<3 && IsDeadlock(ex)) { db.ChangeTracker.Clear(); }
        catch(DbUpdateException)
        {
            db.ChangeTracker.Clear();
            // Index unique filtré : une seule candidature en attente, même pour deux envois simultanés
            if(await db.WriterApplications.AnyAsync(a=>a.UserId==userId && a.Status==WriterApplicationStatus.Pending,ct)) return WriterApplicationResult.AlreadySubmitted;
            throw;
        }
    }
    public async Task<SaveResult<WriterApplicationResult>> DecideAsync(string reviewerId,int id,bool accepted,string? reason,CancellationToken ct=default)
    {
        reason=reason?.Trim();
        if(!accepted && (string.IsNullOrWhiteSpace(reason)||reason.Length>2000)) return Error("Reason","Give a rejection reason of 1 to 2000 characters.");
        return await db.Database.CreateExecutionStrategy().ExecuteAsync<SaveResult<WriterApplicationResult>>(async()=>
        {
            db.ChangeTracker.Clear();
            await using var transaction=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            if(!await CanReviewAsync(reviewerId,ct)) return WriterApplicationResult.Forbidden;
            var application=await db.WriterApplications.SingleOrDefaultAsync(a=>a.Id==id,ct);
            if(application is null) return WriterApplicationResult.NotFound;
            if(application.UserId==reviewerId) return WriterApplicationResult.Forbidden;
            if(application.Status!=WriterApplicationStatus.Pending) return WriterApplicationResult.AlreadyDecided;
            var applicant=await db.Users.SingleAsync(u=>u.Id==application.UserId,ct);
            if(accepted && applicant.Status!=AccountStatus.Active) return Error("","Reactivate this account before accepting its application.");
            if(accepted)
            {
                var role=await db.Roles.SingleAsync(r=>r.Name=="Redacteur",ct);
                if(!await db.UserRoles.AnyAsync(ur=>ur.UserId==applicant.Id && ur.RoleId==role.Id,ct))
                    db.UserRoles.Add(new IdentityUserRole<string>{UserId=applicant.Id,RoleId=role.Id});
                applicant.SecurityStamp=Guid.NewGuid().ToString();applicant.ConcurrencyStamp=Guid.NewGuid().ToString();
                applicant.UpdatedAt=time.GetUtcNow().UtcDateTime;
            }
            application.Status=accepted?WriterApplicationStatus.Accepted:WriterApplicationStatus.Rejected;
            application.RejectionReason=accepted?null:reason;application.ReviewedByUserId=reviewerId;
            application.DecidedAt=time.GetUtcNow().UtcDateTime;application.CvContent=null;
            db.AuditLogs.Add(new AuditLog { PerformedByUserId=reviewerId, AffectedUserId=applicant.Id,
                Action=AuditAction.ReviewWriterApplication, Category=AuditCategory.UserManagement,
                Details=accepted ? "Accepted: Redacteur" : "Rejected", CreatedAt=application.DecidedAt.Value });
            await db.SaveChangesAsync(ct);await transaction.CommitAsync(ct);
            return WriterApplicationResult.Saved;
        });
    }
    private static SaveResult<WriterApplicationResult> Error(string field,string message) => new(WriterApplicationResult.InvalidInput,[new(field,"invalid",message)]);
    /// <summary>Victime d'interblocage SQL Server (1205), où qu'elle apparaisse dans la chaîne d'exceptions.</summary>
    internal static bool IsDeadlock(Exception? ex)
    {
        for(var e=ex;e is not null;e=e.InnerException) if(e is Microsoft.Data.SqlClient.SqlException { Number: 1205 }) return true;
        return false;
    }
}

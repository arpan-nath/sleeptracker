using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using sleeptracker.Data;
using sleeptracker.DTOs.Admin;
using sleeptracker.DTOs.Common;
using sleeptracker.Enums;
using sleeptracker.Models;
using sleeptracker.Services.Identity;
namespace sleeptracker.Services;

public interface IAdminAccountCreationService
{
    Task<IReadOnlyList<string>> AllowedRolesAsync(string actorId, CancellationToken ct = default);
    Task<AdminAccountCreationResult> CreateAsync(string actorId, AdminAccountCreationCommand command, CancellationToken ct = default);
}
public sealed class AdminAccountCreationService(ApplicationDbContext db, UserManager<AppUser> users, TimeProvider time) : IAdminAccountCreationService
{
    public async Task<IReadOnlyList<string>> AllowedRolesAsync(string actorId, CancellationToken ct = default)
    {
        if (!await db.Users.AnyAsync(u=>u.Id==actorId && u.Status==AccountStatus.Active,ct)) return [];
        var roles=await AdminAuditService.RolesAsync(db,actorId,ct);
        if(roles.Contains("SuperAdmin")) return ["User","Redacteur",..AdminAccess.Roles];
        return roles.Contains("AdminUtilisateur") ? ["User"] : [];
    }
    public async Task<AdminAccountCreationResult> CreateAsync(string actorId, AdminAccountCreationCommand command, CancellationToken ct = default)
    {
        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async()=>
        {
            db.ChangeTracker.Clear();
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            try
            {
                var allowed=await AllowedRolesAsync(actorId,ct);
                if(allowed.Count==0 || command.Roles.Any(r=>!allowed.Contains(r))) return new AdminAccountCreationResult(null,true,[]);
                var roles=command.Roles.Distinct(StringComparer.Ordinal).ToArray();
                if(roles.Length==0) return new(null,false,[new("Roles","required","Select at least one role.")]);
                var personal = roles.Contains("User") || roles.Contains("Redacteur");
                var c=command.Account with {Email=command.Account.Email?.Trim() ?? "",Goal=command.Account.Goal?.Trim() ?? ""};
                var now=time.GetUtcNow().UtcDateTime;
                var errors=RegistrationService.Validate(c,DateOnly.FromDateTime(now),requireConsent:false,requirePersonalProfile:personal);
                if (c.PreferredLanguage is not ("fr" or "en" or "es"))
                    return new(null,false,[..errors,new("PreferredLanguage","invalid_language","Choose French, English or Spanish.")]);
                if(errors.Count>0) return new(null,false,errors);
                var user=new AppUser {UserName=c.Email,Email=c.Email,DateOfBirth=personal ? c.DateOfBirth : null,Timezone=personal ? c.Timezone : null,
                    TargetSleepHours=personal ? c.TargetSleepHours : null,Goal=personal ? c.Goal : null,Status=AccountStatus.Active,CreatedAt=now,UpdatedAt=now};
                var result=await users.CreateAsync(user,c.Password);
                if(!result.Succeeded) return new(null,false,result.Errors.Select(e=>new FieldError(e.Code.StartsWith("Password",StringComparison.Ordinal)?"Password":"Email",e.Code,e.Description)).ToArray());
                var assignment=await users.AddToRolesAsync(user,roles);
                if(!assignment.Succeeded) return new(null,false,[new("Roles","invalid","The account could not be created. Try again.")]);
                db.UserPreferences.Add(new UserPreference {UserId=user.Id,AutomaticTheme=true,PreferredLanguage=c.PreferredLanguage is "en" or "es" ? c.PreferredLanguage : "fr"});
                if(roles.Contains("User") || roles.Contains("Redacteur"))
                    db.CreditTransactions.Add(new CreditTransaction {UserId=user.Id,Type=CreditTransactionType.FreeGrant,Amount=RegistrationRules.FreeCredits,Balance=RegistrationRules.FreeCredits,ReferenceId=RegistrationRules.FreeCreditsReference,CreatedAt=now});
                db.AuditLogs.Add(new AuditLog {PerformedByUserId=actorId,AffectedUserId=user.Id,Action=AuditAction.CreateAccount,
                    Category=roles.Any(AdminAccess.Roles.Contains)?AuditCategory.AdminManagement:AuditCategory.UserManagement,
                    Details=JsonSerializer.Serialize(new {Roles=roles}),CreatedAt=now});
                await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
                return new(user.Id,false,[]);
            }
            catch (DbUpdateException)
            {
                return new(null,false,[new("Email","creation_failed","The account could not be created. Try again.")]);
            }
            finally {db.ChangeTracker.Clear();}
        });
    }
}

using sleeptracker.DTOs.Common;
using sleeptracker.DTOs.Writers;
namespace sleeptracker.Services.Writers;
public interface IWriterApplicationService
{
    /// <summary>Candidature la plus récente du compte (il peut y en avoir plusieurs, #65).</summary>
    Task<WriterApplicationDto?> GetMineAsync(string userId, CancellationToken ct = default);
    Task<WriterApplicationEligibilityDto> GetEligibilityAsync(string userId, CancellationToken ct = default);
    Task<(WriterApplicationDto? Latest, WriterApplicationEligibilityDto Eligibility)> GetMineWithEligibilityAsync(string userId, CancellationToken ct = default);
    Task<bool> IsWriterAsync(string userId, CancellationToken ct = default);
    Task<SaveResult<WriterApplicationResult>> SubmitAsync(string userId, string? motivation, string? fileName, Stream cv, CancellationToken ct = default);
    Task<WriterApplicationPageDto> GetListAsync(int page, CancellationToken ct = default, string? search = null, sleeptracker.Enums.WriterApplicationStatus? status = null);
    Task<WriterApplicationDto?> GetAsync(int id, CancellationToken ct = default);
    Task<byte[]?> GetCvAsync(string reviewerId, int id, CancellationToken ct = default);
    Task<SaveResult<WriterApplicationResult>> DecideAsync(string reviewerId, int id, bool accepted, string? reason, CancellationToken ct = default);
}

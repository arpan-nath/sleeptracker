using sleeptracker.DTOs.Writers;
namespace sleeptracker.Models.ViewModels.Writers;
public sealed record WriterApplicationViewModel(WriterApplicationDto? Application, bool IsWriter, int MaxCvSizeMb, string Motivation = "", WriterApplicationEligibilityDto? Eligibility = null);

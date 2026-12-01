using System.ComponentModel.DataAnnotations;
using sleeptracker.DTOs.Identity;
namespace sleeptracker.Models.ViewModels.Admin;

public sealed class AdminAccountForm
{
    public string Email {get;set;}="";
    [DataType(DataType.Password)] public string Password {get;set;}="";
    [DataType(DataType.Password)] public string ConfirmPassword {get;set;}="";
    public DateOnly? DateOfBirth {get;set;}
    public string Timezone {get;set;}="America/Toronto";
    public decimal? TargetSleepHours {get;set;}=8m;
    public string Goal {get;set;}="";
    public string PreferredLanguage {get;set;}="fr";
    public string[] Roles {get;set;}=[];
    public IReadOnlyList<string> AllowedRoles {get;set;}=[];
    public RegisterAccountCommand Command()=>new(Email,Password,ConfirmPassword,DateOfBirth,Timezone,TargetSleepHours,Goal,false,PreferredLanguage);
}

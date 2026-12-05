using System.ComponentModel.DataAnnotations;
using sleeptracker.DTOs.Identity;
namespace sleeptracker.Models.ViewModels.Admin;

public sealed class AdminAccountForm
{
    [Required(ErrorMessage = "Enter the account email address.")] public string Email {get;set;}="";
    [Required(ErrorMessage = "Choose an initial password for this account.")] [DataType(DataType.Password)] public string Password {get;set;}="";
    [Required(ErrorMessage = "Re-enter the same password to confirm it.")] [DataType(DataType.Password)] public string ConfirmPassword {get;set;}="";
    public DateOnly? DateOfBirth {get;set;}
    [Required(ErrorMessage = "Choose a time zone from the list.")] public string Timezone {get;set;}="America/Toronto";
    public decimal? TargetSleepHours {get;set;}=8m;
    [Required(ErrorMessage = "Describe the account holder’s personal goal.")] public string Goal {get;set;}="";
    [Required(ErrorMessage = "Choose French, English or Spanish.")] public string PreferredLanguage {get;set;}="fr";
    public string[] Roles {get;set;}=[];
    public IReadOnlyList<string> AllowedRoles {get;set;}=[];
    public RegisterAccountCommand Command()=>new(Email,Password,ConfirmPassword,DateOfBirth,Timezone,TargetSleepHours,Goal,false,PreferredLanguage);
}

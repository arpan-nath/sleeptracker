// Recalcul complet des scores : route POST réservée au rôle SuperAdmin, protégée par antiforgery.
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Controllers;

namespace sleeptracker.Tests.Controllers;

public class AdminScoresControllerTests
{
    [Fact]
    public void Le_controleur_est_reserve_au_role_SuperAdmin()
    {
        var authorize = Assert.Single(typeof(AdminScoresController).GetCustomAttributes<AuthorizeAttribute>());
        Assert.Equal("SuperAdmin", authorize.Roles);
        Assert.Empty(typeof(AdminScoresController).GetCustomAttributes<AllowAnonymousAttribute>());
    }

    [Fact]
    public void Le_recalcul_est_un_POST_avec_antiforgery()
    {
        var action = typeof(AdminScoresController).GetMethod(nameof(AdminScoresController.Recalculate))!;

        Assert.NotNull(action.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(action.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        Assert.Null(action.GetCustomAttribute<AllowAnonymousAttribute>());
    }
}

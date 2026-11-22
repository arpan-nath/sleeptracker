// Controllers/Mvc/CultureController.cs — changement de langue (cookie de culture)
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

namespace sleeptracker.Controllers;

public class CultureController : Controller
{
    private static readonly string[] Supported = ["fr", "en", "es"];

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Set(string culture, string? returnUrl)
    {
        if (!Supported.Contains(culture)) culture = "fr";

        Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
            new CookieOptions
            {
                Expires = DateTimeOffset.UtcNow.AddYears(1),
                IsEssential = true,
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Lax
            });

        // Seulement une URL locale, pour éviter les redirections ouvertes
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl : "~/");
    }
}

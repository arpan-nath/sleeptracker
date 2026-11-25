// Controllers/Mvc/ArticlesController.cs — articles publics (cahier des charges 4.G) : liste filtrable (/Articles)
// et détail par slug (/Articles/{slug}). Aucun calcul ni accès aux données ici : tout vient de IArticleService.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using sleeptracker.Services;

namespace sleeptracker.Controllers;

[AllowAnonymous]
[Route("Articles")]
public class ArticlesController(IArticleService articles) : Controller
{
    /// <summary>Filtres en GET (?type=1&amp;tag=3) : la liste filtrée a une adresse partageable.</summary>
    [HttpGet("")]
    public async Task<IActionResult> Index(int? type, int? tag, CancellationToken cancellationToken) =>
        View(await articles.GetListAsync(type, tag, cancellationToken));

    [HttpGet("{slug}")]
    public async Task<IActionResult> Details(string slug, CancellationToken cancellationToken) =>
        await articles.GetBySlugAsync(slug, cancellationToken) is { } article ? View(article) : NotFound();
}

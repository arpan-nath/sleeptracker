using System.ComponentModel.DataAnnotations;
using sleeptracker.DTOs.Articles;
using sleeptracker.Services.Localization;

namespace sleeptracker.Models.ViewModels.AdminArticles;

public sealed class ArticleInputModel
{
    [Required(ErrorMessage = ModelBindingMessages.RequiredValue)]
    public string Title { get; set; } = "";
    public string? Slug { get; set; }
    [Required(ErrorMessage = ModelBindingMessages.RequiredValue)]
    public int? TypeId { get; set; }
    [Required(ErrorMessage = ModelBindingMessages.RequiredValue)]
    public string Summary { get; set; } = "";
    [Required(ErrorMessage = ModelBindingMessages.RequiredValue)]
    public string Body { get; set; } = "";
    public string? CoverImageUrl { get; set; }
    public string? TagsText { get; set; }

    public SaveArticleCommand ToCommand(int? id) => new(id, Title, Slug, TypeId ?? 0, Summary, Body, CoverImageUrl,
        (TagsText ?? "").Split([',', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}

public sealed record ArticleEditorViewModel(int? Id, ArticleInputModel Form, IReadOnlyList<ArticleFilterOptionDto> Types);
public sealed record AdminArticleListViewModel(IReadOnlyList<AdminArticleDto> Articles, DateTime UtcNow, string Search = "", string? State = null, int? TypeId = null, IReadOnlyList<ArticleFilterOptionDto>? Types = null, int Page = 1, int PageCount = 1, int Total = 0);

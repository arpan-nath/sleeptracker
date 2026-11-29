namespace sleeptracker.Models;

/// <summary>Page d'erreur HTTP des pages de l'app (Views/Home/StatusCode.cshtml) : 404 a son propre texte.</summary>
public sealed record StatusCodeViewModel(int Code)
{
    public bool IsNotFound => Code == 404;
}

// Services/Navigation/RouteAvailability.cs — dit si une page MVC existe vraiment.
// Sert à masquer les liens vers des pages pas encore construites : un chemin écrit en dur ou Url.Action
// ne vérifient pas l'existence du contrôleur, et le lien mènerait à une 404.
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace sleeptracker.Services.Navigation;

public class RouteAvailability(IActionDescriptorCollectionProvider provider)
{
    private readonly Lock _gate = new();
    private int _version = -1;
    private HashSet<string> _actions = [];

    /// <summary>Vrai si l'action <paramref name="action"/> du contrôleur <paramref name="controller"/> est enregistrée.</summary>
    public bool Exists(string controller, string action = "Index") =>
        Actions().Contains(Key(controller, action));

    // Liste recalculée seulement quand les actions enregistrées changent (version du fournisseur)
    private HashSet<string> Actions()
    {
        var collection = provider.ActionDescriptors;
        lock (_gate)
        {
            if (collection.Version != _version)
            {
                _actions = collection.Items
                    .OfType<ControllerActionDescriptor>()
                    .Select(a => Key(a.ControllerName, a.ActionName))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                _version = collection.Version;
            }
            return _actions;
        }
    }

    private static string Key(string controller, string action) => $"{controller}/{action}";
}

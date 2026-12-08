using System.Text.Json.Serialization;

namespace sleeptracker.Enums;

/// <summary>
/// Statut d'une demande d'assistance (#109) : ouverte (au support de répondre), en attente de l'utilisateur
/// (le support a répondu) ou résolue (fil en lecture seule).
/// </summary>
// Noms (« Open », « Reports ») dans l'API : le client React ne dépend pas de l'ordre des valeurs
[JsonConverter(typeof(JsonStringEnumConverter<SupportRequestStatus>))]
public enum SupportRequestStatus { Open, AwaitingUser, Resolved }

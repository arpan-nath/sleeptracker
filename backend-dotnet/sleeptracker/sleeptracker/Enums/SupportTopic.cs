using System.Text.Json.Serialization;

namespace sleeptracker.Enums;

/// <summary>Sujet d'une demande d'assistance (#109), choisi par l'utilisateur à l'ouverture.</summary>
// Noms (« Open », « Reports ») dans l'API : le client React ne dépend pas de l'ordre des valeurs
[JsonConverter(typeof(JsonStringEnumConverter<SupportTopic>))]
public enum SupportTopic { Reports, Credits, Account, Other }

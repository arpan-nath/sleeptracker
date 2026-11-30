namespace sleeptracker.Tests.Integration;

/// <summary>
/// Tests sensibles au temps (travail en arrière-plan sur SQLite, délais d'attente) : exécutés seuls, après les autres,
/// pour qu'une charge processeur concurrente (connexions et hachage des mots de passe des autres classes) ne les fasse
/// pas échouer de manière aléatoire en CI.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SequentialCollection
{
    public const string Name = "Tests séquentiels";
}

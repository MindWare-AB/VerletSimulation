namespace VerletSimulation;

/// <summary>
/// Ett skript som ändrar den öppna scenen. Gör en ny klass i mappen Scripts som ärver den här, så dyker den upp i menyn Script
/// av sig själv.
/// </summary>
public abstract class SceneScript
{
    /// <summary>Namnet i menyn Script.</summary>
    public abstract string Name { get; }

    /// <summary>
    /// Ändrar scenen. Skriptet får en kopia: kastar det ett fel visas felets text, och scenen i fönstret lämnas som den var.
    /// </summary>
    public abstract void Run(Scene scene);

    /// <summary>
    /// Körs när man klickar på en Verlet som inte är fäst, sedan skriptet har körts från menyn. Gör ingenting om skriptet inte har
    /// en egen Click.
    /// </summary>
    public virtual void Click(RunningScene running, SceneVerlet verlet) { }

    /// <summary>Ett av varje skript i projektet, i bokstavsordning.</summary>
    public static IReadOnlyList<SceneScript> All() =>
        [.. typeof(SceneScript).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(SceneScript)) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null)
            .Select(t => (SceneScript)Activator.CreateInstance(t)!).OrderBy(s => s.Name)];
}

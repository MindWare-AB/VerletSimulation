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
    /// Körs varje gång simuleringen startar från början med Iterate, även efter Reset, sedan skriptet har körts från menyn. Här kan
    /// skriptet ge Verlets fart, som inte finns i en scenfil. Gör inget om skriptet inte har en egen Start.
    /// </summary>
    public virtual void Start(RunningScene running) { }

    /// <summary>
    /// Körs när man klickar på en Verlet som inte är fäst, sedan skriptet har körts från menyn. Har skriptet ingen egen Click tappar
    /// kroppen som Verleten hör till sin rörelse och faller ihop, som när inget skript har körts.
    /// </summary>
    public virtual void Click(RunningScene running, SceneVerlet verlet) => running.ReleaseMotions(verlet);

    /// <summary>Ett av varje skript i projektet, i bokstavsordning.</summary>
    public static IReadOnlyList<SceneScript> All() =>
        [.. typeof(SceneScript).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(SceneScript)) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null)
            .Select(t => (SceneScript)Activator.CreateInstance(t)!).OrderBy(s => s.Name)];
}

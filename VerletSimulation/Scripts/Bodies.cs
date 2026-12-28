namespace VerletSimulation.Scripts;

/// <summary>
/// Fyller skålen, till exempel i BodyBowl.verlet, med gubbar. Gubben som redan finns kopieras, med alla leder och sin rörelse, till
/// slumpvisa lediga platser på samma höjd tills det är så många som Count säger. Finns det fler tas de bort. Alla beter sig som med
/// Test > Iterate i VerletEditor.
/// </summary>
public class Bodies : SceneScript
{
    private const int Count = 10;

    public override string Name => "Bodies";

    public override void Run(Scene scene)
    {
        // Skålen är den största fästa Verleten, och en gubbe är en omslutande Verlet med alla leder inuti sig.
        var bowl = scene.Verlets.Where(v => v.Pinned).MaxBy(v => v.Radius)
            ?? throw new InvalidOperationException("Scenen har ingen skål, alltså ingen fäst (pinned) Verlet.");
        var bodies = scene.Verlets.Where(v => v.Enclosing).ToList();
        if (bodies.Count == 0) throw new InvalidOperationException("Scenen har ingen gubbe att kopiera.");

        while (bodies.Count > Count)
        {
            scene.RemoveWithInner(bodies[^1]);
            bodies.RemoveAt(bodies.Count - 1);
        }

        // Annat som sitter fast i skålen får gubbarna inte heller hamna i.
        var obstacles = scene.Verlets.Where(v => v.Pinned && v != bowl).ToList();
        var random = new Random();
        while (bodies.Count < Count)
        {
            var place = SceneTools.FreePlace(bowl, bodies[0].Radius, bodies.Concat(obstacles), random, bodies[0].Y);
            var copy = scene.Copy(bodies[0]);
            scene.MoveTo(copy, place);
            bodies.Add(copy);
        }

        // Gubbarna krockar med varandra.
        scene.KeepApart(bodies);
    }
}

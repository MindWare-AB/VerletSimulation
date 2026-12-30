namespace VerletSimulation.Scripts;

/// <summary>
/// Exempel: fyller skålen i BallBowl.verlet med bollar. Bollen som redan finns där kopieras, med allt inuti den, till slumpvisa
/// lediga platser tills det är så många som Count säger. Finns det fler tas de bort. Ett klick på en boll skjuter den uppåt.
/// </summary>
public class Balls : SceneScript
{
    private const int Count = 100;

    // Hur mycket fart uppåt, i m/s, som en boll får av ett klick.
    private const float ClickSpeed = 20f;

    public override string Name => "Balls";

    public override void Run(Scene scene)
    {
        // Skålen är den största fästa Verleten, och bollarna är de som ligger direkt i den.
        var bowl = scene.Verlets.Where(v => v.Pinned).MaxBy(v => v.Radius)
            ?? throw new InvalidOperationException("Scenen har ingen skål, alltså ingen fäst (pinned) Verlet.");
        var balls = scene.Inner(bowl);
        if (balls.Count == 0) throw new InvalidOperationException("Skålen har ingen boll att kopiera.");

        var random = new Random();
        while (balls.Count > Count)
        {
            scene.RemoveWithInner(balls[^1]);
            balls.RemoveAt(balls.Count - 1);
        }
        while (balls.Count < Count)
        {
            var place = SceneTools.FreePlace(bowl, balls[0].Radius, balls, random);
            var copy = scene.Copy(balls[0]);
            scene.MoveTo(copy, place);
            balls.Add(copy);
        }

        // Utan det här faller bollarna rakt igenom varandra.
        scene.KeepApart(balls);
    }

    /// <summary>Ett klick på en boll ökar dess fart rakt uppåt, i y-led.</summary>
    public override void Click(RunningScene running, SceneVerlet verlet) =>
        running.AddVelocity(verlet, new Vector3(0f, ClickSpeed, 0f));
}

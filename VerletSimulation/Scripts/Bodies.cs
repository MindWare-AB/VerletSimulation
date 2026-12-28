namespace VerletSimulation.Scripts;

/// <summary>
/// Fyller skålen, till exempel i BodyBowl.verlet, med gubbar. Gubben som redan finns kopieras, med alla leder och sin rörelse, till
/// slumpvisa lediga platser på samma höjd tills det är så många som Count säger. Finns det fler tas de bort. Armarna, benen och bålen får texturen Texture. När simuleringen startar kastas en fotboll in mot en av gubbarna. Alla beter sig som med
/// Test > Iterate i VerletEditor.
/// </summary>
public class Bodies : SceneScript
{
    private const int Count = 10;
    private const string Texture = "skin";

    // Fotbollen är nästan dubbelt så stor som en riktig, så att den syns i skålen och inte går mellan två leder.
    private const string BallTexture = "football";
    private const float BallRadius = 0.2f, BallMass = 0.43f;

    // Hur bollen rör sig: hur mycket av farten som är kvar efter en studs, friktionen, rullmotståndet och luftmotståndet.
    private const float Bounce = 0.65f, Friction = 0.5f, RollingResistance = 0.03f, Drag = 0.013f;

    // Kastet: hur långt från gubben och hur mycket högre det börjar, i meter, och hur många sekunder det tar.
    private const float ThrowDistance = 5f, ThrowHeight = 1.5f, ThrowSeconds = 0.5f;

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

        // Bara constraints för fast avstånd, som ritas som cylindrar, kan ha en textur.
        foreach (var constraint in scene.Constraints.Where(c => c.Type == SceneConstraintType.Distance)) constraint.Texture = Texture;

        // Gubbarna krockar med varandra.
        scene.KeepApart(bodies);

        AddBall(scene, bowl, bodies, obstacles);
    }

    /// <summary>Lägger fotbollen, som bara skapas om den inte redan finns, där den ska kastas ifrån.</summary>
    private static void AddBall(Scene scene, SceneVerlet bowl, List<SceneVerlet> bodies, List<SceneVerlet> obstacles)
    {
        var ball = BallIn(scene);
        if (ball == null)
        {
            ball = new SceneVerlet { Id = scene.NextId(), Radius = BallRadius, Mass = BallMass, Texture = BallTexture, Parent = bodies[0].Parent };
            scene.Verlets.Add(ball);
            scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Inside, A = ball.Id, B = bowl.Id });
        }

        // Utan det här går bollen rakt igenom gubbarna.
        scene.KeepApart([.. bodies, .. obstacles, ball]);

        // Det håll från gubben där det är längst till närmaste andra gubbe, så att inget är i vägen för bollen.
        var places = Enumerable.Range(0, 36).Select(i => bodies[0].Position + new Vector3(
            MathF.Cos(i * MathF.Tau / 36f) * ThrowDistance, ThrowHeight, MathF.Sin(i * MathF.Tau / 36f) * ThrowDistance));
        ball.Position = places.Where(p => Vector3.Distance(p, bowl.Position) < bowl.Radius - ball.Radius)
            .OrderByDescending(p => bodies.Skip(1).Concat(obstacles).Min(v => (float?)DistanceToLine(v.Position, p, bodies[0].Position) - v.Radius) ?? 0f)
            .Cast<Vector3?>().FirstOrDefault() ?? throw new InvalidOperationException("Fotbollen får inte plats i skålen.");
    }

    private static SceneVerlet? BallIn(Scene scene) => scene.Verlets.FirstOrDefault(v => v.Texture == BallTexture && !v.Pinned);

    /// <summary>Avståndet från en punkt till sträckan mellan två andra.</summary>
    private static float DistanceToLine(Vector3 point, Vector3 from, Vector3 to)
    {
        var line = to - from;
        float share = Math.Clamp(Vector3.Dot(point - from, line) / line.LengthSquared(), 0f, 1f);
        return Vector3.Distance(point, from + line * share);
    }

    /// <summary>Kastar fotbollen mot den första gubben.</summary>
    public override void Start(RunningScene running)
    {
        if (BallIn(running.Scene) is { } ball && running.Scene.Verlets.FirstOrDefault(v => v.Enclosing) is { } body)
        {
            running.MakeBall(ball, Bounce, Friction, RollingResistance, Drag);
            running.Throw(ball, running.PositionOf(body), ThrowSeconds);
        }
    }
}

namespace VerletSimulation;

/// <summary>Scenen medan den simuleras, för skript som gör något när den startar eller när man klickar, se <see cref="SceneScript.Start"/> och <see cref="SceneScript.Click"/>.</summary>
public class RunningScene(Scene scene, Simulation simulation)
{
    /// <summary>Scenen som simuleras. Positionerna i den är från före starten; de aktuella finns i <see cref="PositionOf"/>.</summary>
    public Scene Scene => scene;

    // Simuleringens Verlets ligger i samma ordning som scenens.
    private Verlet Simulated(SceneVerlet verlet) => simulation.Verlets[scene.Verlets.IndexOf(verlet)];

    /// <summary>Var Verleten är just nu.</summary>
    public Vector3 PositionOf(SceneVerlet verlet) => Simulated(verlet).Position;

    /// <summary>
    /// Får en Verlet att studsa, snurra och rulla som en boll, se <see cref="RollingBall"/>, som också förklarar talen. Gäller tills simuleringen
    /// börjar om, och ska därför göras i skriptets Start.
    /// </summary>
    public void MakeBall(SceneVerlet verlet, float bounce, float friction, float rollingResistance, float drag) =>
        simulation.RollingBalls.Add(new RollingBall(Simulated(verlet), simulation.Constraints)
        {
            Bounce = bounce, Friction = friction, RollingResistance = rollingResistance, Drag = drag
        });

    /// <summary>
    /// Kastar en Verlet, och allt inuti den, så att den efter <paramref name="seconds"/> är vid <paramref name="target"/>, i en båge efter
    /// gravitationen, om inget är i vägen. Farten den redan har ska vara noll.
    /// </summary>
    public void Throw(SceneVerlet verlet, Vector3 target, float seconds) =>
        AddVelocity(verlet, (target - PositionOf(verlet)) / seconds - simulation.Gravity * seconds / 2f);

    /// <summary>
    /// Ökar hastigheten hos en Verlet, och hos allt inuti den, med <paramref name="change"/> i m/s. Farten den redan har finns kvar.
    /// </summary>
    public void AddVelocity(SceneVerlet verlet, Vector3 change)
    {
        // Farten är skillnaden mellan positionen nu och före det senaste delsteget.
        foreach (var v in scene.AllInner(verlet).Prepend(verlet).Select(Simulated).Where(v => v.InverseMass > 0f))
            v.PreviousPosition -= change * simulation.LastSubStep;
    }

    /// <summary>
    /// Tar bort alla rörelser (motion) från kroppen som Verleten är, eller ligger i, så att den bara följer fysiken och faller ihop.
    /// Den behåller farten den har. Rörelserna tas också bort ur scenen, så att kroppen inte börjar gå igen när den sparas och öppnas.
    /// Detsamma gäller vinklarna som styr gången, se <see cref="MotionConstraints.SteeringOf"/>. Returnerar hur många rörelser som togs bort.
    /// </summary>
    public int ReleaseMotions(SceneVerlet verlet)
    {
        var body = new HashSet<int>();
        for (SceneVerlet? v = verlet; v != null && body.Add(v.Id); v = v.Parent is int parent ? scene.Find(parent) : null) { }
        var motions = MotionConstraints.In(scene).Where(c => body.Contains(c.A)).ToList();
        foreach (var drive in simulation.Constraints.OfType<MotionConstraint>().Where(d => d.Settings is { } c && motions.Contains(c)))
            drive.Release();
        var steering = motions.SelectMany(m => MotionConstraints.SteeringOf(scene, m)).ToHashSet();
        scene.Constraints.RemoveAll(c => motions.Contains(c) || steering.Contains(c));
        return motions.Count;
    }
}

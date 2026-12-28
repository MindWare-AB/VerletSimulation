namespace VerletSimulation;

/// <summary>Scenen medan den simuleras, för skript som gör något när man klickar, se <see cref="SceneScript.Click"/>.</summary>
public class RunningScene(Scene scene, Simulation simulation)
{
    /// <summary>Scenen som simuleras. Positionerna i den är från före starten; de aktuella finns i <see cref="PositionOf"/>.</summary>
    public Scene Scene => scene;

    // Simuleringens Verlets ligger i samma ordning som scenens.
    private Verlet Simulated(SceneVerlet verlet) => simulation.Verlets[scene.Verlets.IndexOf(verlet)];

    /// <summary>Var Verleten är just nu.</summary>
    public Vector3 PositionOf(SceneVerlet verlet) => Simulated(verlet).Position;

    /// <summary>
    /// Ökar hastigheten hos en Verlet, och hos allt inuti den, med <paramref name="change"/> i m/s. Farten den redan har finns kvar.
    /// </summary>
    public void AddVelocity(SceneVerlet verlet, Vector3 change)
    {
        // Farten är skillnaden mellan positionen nu och före det senaste delsteget.
        foreach (var v in scene.AllInner(verlet).Prepend(verlet).Select(Simulated).Where(v => v.InverseMass > 0f))
            v.PreviousPosition -= change * simulation.LastSubStep;
    }
}

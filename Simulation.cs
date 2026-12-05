using System.Numerics;

namespace VerletSimulation
{
    /// <summary>
    /// Positions-Verlet: hastigheten lagras inte separat, utan är skillnaden mellan
    /// nuvarande och förra positionen. Varje delsteg flyttar varje rörlig Verlet lika
    /// långt som förra delsteget plus gravitationens bidrag, och sedan löses constraints
    /// genom att flytta positioner. Verlet.Velocity räknas fram efteråt, bara för information.
    /// </summary>
    public class Simulation
    {
        /// <summary>Skala mellan meter och pixlar.</summary>
        public const float PixelsPerMeter = 100f;

        /// <summary>Gravitation, 9,81 m/s² nedåt (positiv Y är nedåt på skärmen).</summary>
        public Vector2 Gravity { get; set; } = new(0f, 9.81f * PixelsPerMeter);

        /// <summary>Verlets på översta nivån. Deras inre Verlets (Verlet.Inner) simuleras också.</summary>
        public List<Verlet> Verlets { get; } = new();
        public List<Constraint> Constraints { get; } = new();

        public int SubSteps { get; set; } = 8;
        public int SolverIterations { get; set; } = 4;

        // Längden på senaste delsteget. Behövs för att omvandla en hastighet till en
        // förskjutning av förra positionen, och för att skala förskjutningen när dt ändras.
        private float _lastSubStep = 1f / 60f / 8f;

        public void Step(float dt)
        {
            if (dt <= 0f) return;
            float h = dt / SubSteps;
            var all = Verlets.SelectMany(v => v.SelfAndDescendants()).ToList();

            for (int s = 0; s < SubSteps; s++)
            {
                // Skala så att hastigheten behålls även när delstegets längd ändras mellan bildrutor.
                float scale = h / _lastSubStep;

                foreach (var verlet in all)
                {
                    if (verlet.InverseMass == 0f) continue;
                    var displacement = (verlet.Position - verlet.PreviousPosition) * scale;
                    verlet.PreviousPosition = verlet.Position;
                    verlet.Position += displacement + Gravity * h * h;
                }

                for (int i = 0; i < SolverIterations; i++)
                    foreach (var c in Constraints)
                        c.Solve();

                foreach (var verlet in all)
                {
                    if (verlet.InverseMass == 0f) continue;
                    var v = (verlet.Position - verlet.PreviousPosition) / h;
                    verlet.Velocity = new Vector3(v.X, v.Y, verlet.Velocity.Z);
                }

                _lastSubStep = h;
            }
        }

        /// <summary>
        /// Ger en Verlet och alla dess inre Verlets hastigheten <paramref name="speed"/> (pixlar/s) rakt uppåt.
        /// Det görs genom att flytta förra positionen nedåt, så att skillnaden mot nuvarande
        /// position motsvarar hastigheten uppåt.
        /// </summary>
        public void LaunchUp(Verlet verlet, float speed)
        {
            foreach (var v in verlet.SelfAndDescendants())
            {
                if (v.InverseMass == 0f) continue;
                v.PreviousPosition = v.Position + new Vector2(0f, speed * _lastSubStep);
                v.Velocity = new Vector3(0f, -speed, v.Velocity.Z);
            }
        }
    }
}

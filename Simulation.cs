using System.Diagnostics;
using System.Numerics;

namespace VerletSimulation
{
    /// <summary>
    /// Positions-Verlet i 3D: hastigheten lagras inte separat, utan är skillnaden mellan
    /// nuvarande och förra positionen. Varje delsteg flyttar varje rörlig Verlet lika
    /// långt som förra delsteget plus gravitationens bidrag, och sedan löses constraints
    /// genom att flytta positioner. Verlet.Velocity räknas fram efteråt, bara för information.
    /// Enheterna är meter och sekunder, med Y uppåt.
    /// </summary>
    public class Simulation
    {
        /// <summary>Gravitation, 9,81 m/s² nedåt i Y.</summary>
        public Vector3 Gravity { get; set; } = new(0f, -9.81f, 0f);

        /// <summary>Verlets på översta nivån. Deras inre Verlets (Verlet.Inner) simuleras också.</summary>
        public List<Verlet> Verlets { get; } = new();
        public List<Constraint> Constraints { get; } = new();

        public int SubSteps { get; set; } = 8;
        public int SolverIterations { get; set; } = 4;

        /// <summary>Mätningen av senaste Step: tid per del i millisekunder och hur mycket som räknades.</summary>
        public StepStats LastStats { get; private set; } = new();

        // Det som löses i varje varv: constraints i listans ordning, men alla constraints för utanför ersatta av
        // ett rutnät (CollisionGrid) där den första av dem låg. Byggs om när listan Constraints har ändrats.
        private Constraint[] _plan = [];
        private Constraint[] _planSource = [];
        private CollisionGrid? _grid;

        private void UpdatePlan()
        {
            if (_planSource.Length == Constraints.Count)
            {
                bool same = true;
                for (int i = 0; i < _planSource.Length && same; i++) same = ReferenceEquals(_planSource[i], Constraints[i]);
                if (same) return;
            }
            _planSource = [.. Constraints];
            _grid = CollisionGrid.Create(Constraints);
            var plan = new List<Constraint>();
            bool gridAdded = false;
            foreach (var c in Constraints)
            {
                if (c is OutsideConstraint)
                {
                    if (!gridAdded && _grid != null) plan.Add(_grid);
                    gridAdded = true;
                    continue;
                }
                plan.Add(c);
            }
            _plan = [.. plan];
        }

        // Längden på senaste delsteget. Behövs för att omvandla en hastighet till en
        // förskjutning av förra positionen, och för att skala förskjutningen när dt ändras.
        private float _lastSubStep = 1f / 60f / 8f;

        public void Step(float dt)
        {
            if (dt <= 0f) return;
            long start = Stopwatch.GetTimestamp();
            long integration = 0, collisions = 0, constraints = 0;
            float h = dt / SubSteps;
            var all = Verlets.SelectMany(v => v.SelfAndDescendants()).ToList();

            // Kollisioner är rutnätet för constraints för utanför. Tiden mäts bara där planen växlar mellan
            // kollisioner och andra constraints, så att mätningen inte kostar något per constraint.
            UpdatePlan();
            var plan = _plan;
            var isCollision = new bool[plan.Length];
            for (int i = 0; i < isCollision.Length; i++) isCollision[i] = plan[i] is CollisionGrid;
            int collisionCount = _grid?.PairCount ?? 0;
            _grid?.ResetCounts();

            for (int s = 0; s < SubSteps; s++)
            {
                // Skala så att hastigheten behålls även när delstegets längd ändras mellan bildrutor.
                float scale = h / _lastSubStep;
                long t = Stopwatch.GetTimestamp();

                foreach (var verlet in all)
                {
                    if (verlet.InverseMass == 0f) continue;
                    var displacement = (verlet.Position - verlet.PreviousPosition) * scale;
                    verlet.PreviousPosition = verlet.Position;
                    verlet.Position += displacement + Gravity * h * h;
                }

                long now = Stopwatch.GetTimestamp();
                integration += now - t;
                t = now;

                for (int i = 0; i < SolverIterations; i++)
                {
                    bool collision = false;
                    for (int k = 0; k < plan.Length; k++)
                    {
                        if (isCollision[k] != collision)
                        {
                            now = Stopwatch.GetTimestamp();
                            if (collision) collisions += now - t; else constraints += now - t;
                            t = now;
                            collision = isCollision[k];
                        }
                        plan[k].Solve();
                    }
                    now = Stopwatch.GetTimestamp();
                    if (collision) collisions += now - t; else constraints += now - t;
                    t = now;
                }

                foreach (var verlet in all)
                {
                    if (verlet.InverseMass == 0f) continue;
                    verlet.Velocity = (verlet.Position - verlet.PreviousPosition) / h;
                }
                integration += Stopwatch.GetTimestamp() - t;

                _lastSubStep = h;
            }

            static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
            LastStats = new StepStats
            {
                TotalMs = Ms(Stopwatch.GetTimestamp() - start),
                IntegrationMs = Ms(integration),
                CollisionMs = Ms(collisions),
                ConstraintMs = Ms(constraints),
                VerletCount = all.Count,
                ConstraintCount = Constraints.Count - collisionCount,
                CollisionCount = collisionCount,
                RingTests = _grid?.RingTests ?? 0,
                CollisionTests = _grid?.VerletTests ?? 0
            };
        }

        /// <summary>
        /// Ger en Verlet och alla dess inre Verlets hastigheten <paramref name="speed"/> (m/s) rakt uppåt.
        /// Det görs genom att flytta förra positionen nedåt, så att skillnaden mot nuvarande
        /// position motsvarar hastigheten uppåt.
        /// </summary>
        public void LaunchUp(Verlet verlet, float speed)
        {
            foreach (var v in verlet.SelfAndDescendants())
            {
                if (v.InverseMass == 0f) continue;
                v.PreviousPosition = v.Position - new Vector3(0f, speed * _lastSubStep, 0f);
                v.Velocity = new Vector3(0f, speed, 0f);
            }
        }

        /// <summary>
        /// Följer en stråle från <paramref name="origin"/> i riktningen <paramref name="direction"/>
        /// och returnerar den närmaste av <paramref name="candidates"/> som den träffar, eller null.
        /// </summary>
        public static T? FirstHit<T>(IEnumerable<T> candidates, Vector3 origin, Vector3 direction) where T : Verlet
        {
            direction = Vector3.Normalize(direction);
            T? nearest = null;
            float nearestT = float.PositiveInfinity;

            foreach (var c in candidates)
            {
                // Lös |origin + t·direction − center|² = r² för t.
                Vector3 oc = origin - c.Position;
                float b = Vector3.Dot(oc, direction);
                float cc = Vector3.Dot(oc, oc) - c.Radius * c.Radius;
                float discriminant = b * b - cc;
                if (discriminant < 0f) continue;

                float root = MathF.Sqrt(discriminant);
                float t = -b - root;
                if (t < 0f) t = -b + root; // strålen startar inuti klotet
                if (t < 0f || t >= nearestT) continue;

                nearestT = t;
                nearest = c;
            }

            return nearest;
        }
    }

    /// <summary>
    /// Vad ett fysiksteg kostade. Kollisioner är constraints för utanför, och övriga constraints är resten.
    /// Integrering är att flytta Verlets med hastighet och gravitation och räkna fram hastigheten efteråt.
    /// </summary>
    public sealed class StepStats
    {
        public double TotalMs { get; init; }
        public double IntegrationMs { get; init; }
        public double CollisionMs { get; init; }
        public double ConstraintMs { get; init; }
        public int VerletCount { get; init; }

        /// <summary>Constraints som inte är kollisioner, t.ex. fast avstånd, inuti och vinkel.</summary>
        public int ConstraintCount { get; init; }

        /// <summary>Kollisionspar: constraints för utanför.</summary>
        public int CollisionCount { get; init; }

        /// <summary>Test mellan två kroppars yttre ringar i steget, för kroppar i samma eller angränsande rutor i rutnätet.</summary>
        public long RingTests { get; init; }

        /// <summary>Kollisionstester mellan två Verlets i steget: bara för kroppar vars yttre ringar överlappar.</summary>
        public long CollisionTests { get; init; }
    }
}

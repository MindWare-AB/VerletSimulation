using System.Diagnostics;
using System.Numerics;

namespace VerletCore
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

        /// <summary>De Verlets som studsar och rullar som bollar.</summary>
        public List<RollingBall> RollingBalls { get; } = new();

        /// <summary>Vrider <paramref name="verlets"/> runt <paramref name="center"/>. Farten vrids med dem, och blir varken större eller mindre.</summary>
        public void Turn(IReadOnlyCollection<Verlet> verlets, Vector3 center, Quaternion turn)
        {
            foreach (var v in verlets)
            {
                v.Position = SceneTurn.Around(v.Position, center, turn);
                v.PreviousPosition = SceneTurn.Around(v.PreviousPosition, center, turn);
                v.Spin = Vector3.Transform(v.Spin, turn);
            }
            foreach (var ball in RollingBalls)
                if (verlets.Contains(ball.Ball)) ball.Turn(turn);
        }

        public int SubSteps { get; set; } = 8;
        /// <summary>Hur många gånger alla constraints löses i varje delsteg. Minst 10, så att kroppens leder håller ihop.</summary>
        public int SolverIterations { get; set; } = 10;

        /// <summary>
        /// Simulerad tid i sekunder sedan start: summan av alla delsteg. Den ökar i början av varje delsteg,
        /// så att constraints som löses i delsteget ser dess sluttid.
        /// </summary>
        public double Time { get; private set; }

        /// <summary>Mätningen av senaste Step: tid per del i millisekunder och hur mycket som räknades.</summary>
        public StepStats LastStats { get; private set; } = new();

        // Det som löses i varje varv: constraints i listans ordning, men alla constraints för utanför ersatta av
        // ett rutnät (CollisionGrid) där den första av dem låg. Byggs om när listan Constraints har ändrats.
        private Constraint[] _plan = [];
        private Constraint[] _planSource = [];
        private CollisionGrid? _grid;
        private TouchConstraint[] _bouncing = []; // ytorna och volymerna som något studsar mot

        private InsideConstraint[] _bouncingInside = []; // det som studsar mot insidan av en fast behållare, som skålen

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
            _bouncing = [.. Constraints.OfType<TouchConstraint>().Where(c => c.Bounce > 0f)];
            _bouncingInside = [.. Constraints.OfType<InsideConstraint>().Where(c => c.Bounce > 0f)];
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

        /// <summary>
        /// Längden på det delsteg som pågår, i sekunder: tiden har redan räknats fram med den. Constraints kan
        /// använda den för att veta var tiden var vid förra delsteget.
        /// </summary>
        public float SubStepLength { get; private set; } = 1f / 60f / 8f;

        /// <summary>Hur många delsteg som har räknats. Ställs aldrig tillbaka, så att det som bara gäller ett delsteg vet när ett nytt börjar.</summary>
        internal long SubStepNumber { get; private set; }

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
            var bouncing = _bouncing.Where(c => !RollingBalls.Any(b => b.Ball == c.A)).ToArray(); // en RollingBall räknar sina egna studsar
            var inside = _bouncingInside.Where(c => !RollingBalls.Any(b => b.Ball == c.A)).ToArray();
            int collisionCount = _grid?.PairCount ?? 0;
            _grid?.ResetCounts();

            for (int s = 0; s < SubSteps; s++)
            {
                // Skala så att hastigheten behålls även när delstegets längd ändras mellan bildrutor.
                float scale = h / _lastSubStep;
                Time += h;
                SubStepLength = h;
                SubStepNumber++;
                long t = Stopwatch.GetTimestamp();

                foreach (var ball in RollingBalls) ball.Begin();
                foreach (var verlet in all)
                {
                    if (verlet.InverseMass == 0f) continue;
                    var displacement = (verlet.Position - verlet.PreviousPosition) * scale;
                    verlet.PreviousPosition = verlet.Position;
                    verlet.Position += displacement + Gravity * h * h;
                }
                foreach (var ball in RollingBalls) ball.Moved(h);
                foreach (var touch in bouncing) touch.Begin();
                foreach (var c in inside) c.Begin();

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

                foreach (var ball in RollingBalls) ball.End(h);
                foreach (var touch in bouncing) touch.End(h);
                foreach (var c in inside) c.End(h);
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
        /// Ställer simuleringens tid, till exempel för att visa en viss bildruta i en rörelse. Den kan vara negativ,
        /// före starten. Verlets ändras inte.
        /// </summary>
        public void SetTime(double time) => Time = time;

        /// <summary>
        /// Längden på senaste delsteget, i sekunder. Nästa steg skalar förskjutningen med den, så att hastigheten
        /// behålls; den sparas därför med ett tillstånd som ska fortsätta exakt. Värden som inte är positiva ignoreras.
        /// </summary>
        public float LastSubStep
        {
            get => _lastSubStep;
            set { if (value > 0f && float.IsFinite(value)) _lastSubStep = value; }
        }

        /// <summary>Sparar simuleringens tillstånd, så att den senare kan ställas tillbaka dit med <see cref="RestoreState"/>.</summary>
        public SimulationState SaveState() =>
            new(Time, _lastSubStep, [.. Verlets.SelectMany(v => v.SelfAndDescendants())]);

        /// <summary>
        /// Ställer tillbaka simuleringen till ett sparat tillstånd: tiden och varje Verlets position, förra position,
        /// hastighet och tyngd. Ett steg därifrån blir då exakt som när tillståndet sparades. Verlets som har
        /// lagts till efteråt ändras inte.
        /// </summary>
        public void RestoreState(SimulationState state)
        {
            Time = state.Time;
            _lastSubStep = state.LastSubStep;
            for (int i = 0; i < state.Verlets.Length; i++)
            {
                var v = state.Verlets[i];
                v.Position = state.Positions[i];
                v.PreviousPosition = state.PreviousPositions[i];
                v.Velocity = state.Velocities[i];
                v.IsPinned = state.Pinned[i];
                v.Spin = state.Spins[i];
            }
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
}

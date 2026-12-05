using System.Diagnostics;
using System.Numerics;

namespace VerletSimulation
{
    public partial class Form1 : Form
    {
        private const int BallCount = 100;

        /// <summary>Skålens radie i meter. Skålen är en sfär med mitten i origo.</summary>
        private const float BowlRadius = 4f;

        private readonly Simulation _simulation = new();
        private readonly Verlet _container;
        private readonly System.Windows.Forms.Timer _timer = new();
        private readonly Stopwatch _clock = new();

        // Mätning av hur lång tid varje fysiksteg tar att beräkna.
        private readonly Stopwatch _stepTimer = new();
        private readonly Queue<(double time, double ms)> _recentSteps = new();

        public Form1()
        {
            InitializeComponent();

            // Stor, fast sfär som skål.
            _container = new Verlet(0, 0, 0, BowlRadius, 0, Color.FromArgb(45, 55, 80)) { IsFixed = true };

            // Skålen innehåller bara Ball, placerade så att ingen överlappar en annan eller skålens kant.
            var (ballRadius, positions) = PlaceBalls(_container, BallCount);
            foreach (var p in positions)
                _container.Inner.Add(new Ball(p.X, p.Y, p.Z, ballRadius, 3f,
                                              Color.FromArgb(70, 150, 230), Color.DeepSkyBlue));
            _simulation.Verlets.Add(_container);

            var balls = _container.Inner.OfType<Ball>().ToList();
            foreach (var ball in balls)
            {
                _simulation.Constraints.AddRange(ball.Constraints);
                _simulation.Constraints.Add(new InsideConstraint(ball, _container));
            }

            // Varje Ball ska vara utanför varje annan Ball i skålen (ett constraint per par).
            for (int i = 0; i < balls.Count; i++)
                for (int j = i + 1; j < balls.Count; j++)
                    _simulation.Constraints.Add(new OutsideConstraint(balls[i], balls[j]));

            // Kameran tittar på skålen snett ovanifrån och kan zoomas från nära mitten till långt utanför.
            simulationView.Simulation = _simulation;
            simulationView.Camera.Target = _container.Position;
            simulationView.Camera.MinDistance = BowlRadius * 0.25f;
            simulationView.Camera.MaxDistance = BowlRadius * 10f;
            simulationView.Camera.Distance = BowlRadius * 3f;
            simulationView.RayClicked += OnRayClicked;

            _timer.Interval = 15;
            _timer.Tick += OnTick;
            _clock.Start();
            _timer.Start();
        }

        /// <summary>
        /// Klick på en Ball ger den och dess inre Verlets en kraftig hastighet rakt uppåt.
        /// Bollen som träffas är den första som strålen från kameran genom muspekaren går igenom.
        /// </summary>
        private void OnRayClicked(Vector3 origin, Vector3 direction)
        {
            var ball = Simulation.FirstHit(_container.Inner.OfType<Ball>(), origin, direction);
            if (ball == null) return;

            _simulation.LaunchUp(ball, (float)launchStrengthInput.Value);
        }

        /// <summary>
        /// Väljer en bollradie och startpositioner i ett kubiskt rutnät inuti skålen.
        /// Radien börjar på 10 % av skålens radie och krymps tills alla bollar får plats,
        /// med ett litet mellanrum till varandra och till skålens kant.
        /// Bollarna placeras i de lägsta positionerna i rutnätet.
        /// </summary>
        private static (float radius, List<Vector3> positions) PlaceBalls(Verlet bowl, int count)
        {
            const float gap = 0.02f; // meter
            float radius = bowl.Radius * 0.10f;

            while (true)
            {
                float spacing = 2f * radius + gap;
                float maxDistance = bowl.Radius - radius - gap;
                int n = (int)(maxDistance / spacing);
                var candidates = new List<Vector3>();

                for (int i = -n; i <= n; i++)
                    for (int j = -n; j <= n; j++)
                        for (int k = -n; k <= n; k++)
                        {
                            var offset = new Vector3(i, j, k) * spacing;
                            if (offset.Length() <= maxDistance)
                                candidates.Add(bowl.Position + offset);
                        }

                if (candidates.Count >= count || radius < 0.001f)
                    return (radius, candidates.OrderBy(c => c.Y).ThenBy(c => c.X).ThenBy(c => c.Z).Take(count).ToList());

                radius *= 0.95f;
            }
        }

        private void OnTick(object? sender, EventArgs e)
        {
            float dt = (float)_clock.Elapsed.TotalSeconds;
            _clock.Restart();

            // Begränsa steget så att simuleringen inte exploderar efter t.ex. fönsterflytt eller minimering.
            dt = Math.Min(dt, 1f / 30f);

            if (WindowState != FormWindowState.Minimized)
            {
                _stepTimer.Restart();
                _simulation.Step(dt);
                _stepTimer.Stop();
                ShowStepTime(_stepTimer.Elapsed.TotalMilliseconds);
            }

            simulationView.Invalidate();
        }

        /// <summary>Visar senaste stegets tid och medelvärdet över den senaste sekunden i statuspanelen.</summary>
        private void ShowStepTime(double ms)
        {
            double now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
            _recentSteps.Enqueue((now, ms));
            while (_recentSteps.Peek().time < now - 1.0)
                _recentSteps.Dequeue();

            // Texten uppdateras högst fyra gånger per sekund, så att den hinner läsas och inte flimrar.
            if (now - _lastStatusUpdate < 0.25) return;
            _lastStatusUpdate = now;

            double average = _recentSteps.Average(s => s.ms);
            statusLabel.Text = $"Fysiksteg: {ms:F2} ms    Medel senaste sekunden: {average:F2} ms ({_recentSteps.Count} steg)";
        }
        private double _lastStatusUpdate;

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _timer.Stop();
            _timer.Dispose();
            base.OnFormClosed(e);
        }
    }
}

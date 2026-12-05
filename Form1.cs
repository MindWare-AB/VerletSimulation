using System.Diagnostics;
using System.Numerics;

namespace VerletSimulation
{
    public partial class Form1 : Form
    {
        private const int BallCount = 100;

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

            // Stor, fast Verlet som fyller ritytan.
            _container = new Verlet(0, 0, 0, 1, 0, Color.FromArgb(45, 55, 80)) { IsFixed = true };
            simulationView.Resize += (_, _) => FitContainerToView();
            simulationView.MouseDown += OnSimulationMouseDown;
        }

        /// <summary>Klick på en Ball ger den och dess inre Verlets en kraftig hastighet rakt uppåt.</summary>
        private void OnSimulationMouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;

            var point = new Vector2(e.X, e.Y);
            var ball = _container.Inner.OfType<Ball>()
                .FirstOrDefault(b => Vector2.Distance(b.Position, point) <= b.Radius);
            if (ball == null) return;

            float speed = (float)launchStrengthInput.Value * Simulation.PixelsPerMeter;
            _simulation.LaunchUp(ball, speed);
        }

        /// <summary>
        /// Bygger skålen med bollarna först när fönstret visas, eftersom fönstret startar
        /// maximerat och ritytan inte har sin slutliga storlek förrän då.
        /// </summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            FitContainerToView();

            // Skålen innehåller bara Ball, placerade så att ingen överlappar en annan eller skålens kant.
            var (ballRadius, positions) = PlaceBalls(_container, BallCount);
            foreach (var p in positions)
                _container.Inner.Add(new Ball(p.X, p.Y, 1, ballRadius, 3f,
                                              Color.FromArgb(30, 90, 130), Color.DeepSkyBlue));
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

            simulationView.Simulation = _simulation;

            _timer.Interval = 15;
            _timer.Tick += OnTick;
            _clock.Start();
            _timer.Start();
        }

        /// <summary>
        /// Väljer en bollradie och startpositioner i ett hexagonalt rutnät inuti skålen.
        /// Radien börjar på 8 % av skålens radie och krymps tills alla bollar får plats,
        /// med ett litet mellanrum till varandra och till skålens kant.
        /// Bollarna placeras i de lägsta positionerna i rutnätet.
        /// </summary>
        private static (float radius, List<Vector2> positions) PlaceBalls(Verlet bowl, int count)
        {
            const float gap = 2f;
            float radius = bowl.Radius * 0.08f;

            while (true)
            {
                float spacing = 2f * radius + gap;
                float rowHeight = spacing * MathF.Sqrt(3f) / 2f;
                float maxDistance = bowl.Radius - radius - gap;
                var candidates = new List<Vector2>();

                int rows = (int)(maxDistance / rowHeight);
                int cols = (int)(maxDistance / spacing) + 1;
                for (int row = -rows; row <= rows; row++)
                {
                    float shift = (row & 1) != 0 ? spacing / 2f : 0f;
                    for (int col = -cols; col <= cols; col++)
                    {
                        var offset = new Vector2(col * spacing + shift, row * rowHeight);
                        if (offset.Length() <= maxDistance)
                            candidates.Add(new Vector2(bowl.X, bowl.Y) + offset);
                    }
                }

                if (candidates.Count >= count || radius < 1f)
                    return (radius, candidates.OrderByDescending(c => c.Y).ThenBy(c => c.X).Take(count).ToList());

                radius *= 0.95f;
            }
        }

        /// <summary>Centrerar skålen i ritytan och låter den fylla den.</summary>
        private void FitContainerToView()
        {
            var size = simulationView.ClientSize;
            if (size.Width <= 0 || size.Height <= 0) return;
            _container.X = size.Width / 2f;
            _container.Y = size.Height / 2f;
            _container.Radius = Math.Max(1f, Math.Min(size.Width, size.Height) / 2f - 2f);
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

            double average = _recentSteps.Average(s => s.ms);
            statusLabel.Text = $"Fysiksteg: {ms:F2} ms    Medel senaste sekunden: {average:F2} ms ({_recentSteps.Count} steg)";
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _timer.Stop();
            _timer.Dispose();
            base.OnFormClosed(e);
        }
    }
}

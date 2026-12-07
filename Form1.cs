using System.Diagnostics;
using System.Numerics;

namespace VerletSimulation
{
    public partial class Form1 : Form
    {
        private const string SceneFileFilter = "Verlet-scen (*.json)|*.json|Alla filer (*.*)|*.*";

        private Simulation _simulation = new();

        // Verlets som ett klick kan skjuta upp: rörliga och inte behållare för andra Verlets.
        private List<Verlet> _launchable = new();
        private readonly System.Windows.Forms.Timer _timer = new();
        private readonly Stopwatch _clock = new();

        // Mätning av hur lång tid varje fysiksteg tar att beräkna.
        private readonly Stopwatch _stepTimer = new();
        private readonly Queue<(double time, double ms)> _recentSteps = new();

        /// <param name="scenePath">En scenfil att öppna från start, eller null för standardscenen.</param>
        public Form1(string? scenePath = null)
        {
            InitializeComponent();

            simulationView.RayClicked += OnRayClicked;
            openSceneButton.Click += (_, _) => OpenSceneWithDialog();
            defaultSceneButton.Click += (_, _) => LoadScene(Scene.CreateDefault(), null);

            // Standardscenen är en stor fast Verlet med 100 små inuti. En scenfil kan ges på kommandoraden.
            if (scenePath == null || !TryLoadSceneFile(scenePath))
                LoadScene(Scene.CreateDefault(), null);

            _timer.Interval = 15;
            _timer.Tick += OnTick;
            _clock.Start();
            _timer.Start();
        }

        /// <summary>
        /// Bygger en ny simulering ur scenens Verlets och constraints. Kameran riktas mot mitten
        /// av alla Verlets och anpassas efter hur stor plats de tar.
        /// </summary>
        private void LoadScene(Scene scene, string? path)
        {
            var built = SceneBuilder.Build(scene);

            var simulation = new Simulation();
            simulation.Verlets.AddRange(built.Verlets);
            simulation.Constraints.AddRange(built.Constraints);
            simulationView.Containers = built.Containers;
            _simulation = simulation;
            _launchable = built.Verlets.Where(v => !v.IsFixed && !built.Containers.Contains(v)).ToList();

            // Kameran tittar snett ovanifrån på en sfär som rymmer alla Verlets.
            var (center, radius) = BoundingSphere(built.Verlets);
            var camera = simulationView.Camera;
            camera.Target = center;
            camera.MinDistance = radius * 0.25f;
            camera.MaxDistance = radius * 10f;
            camera.Distance = radius * 3f;
            simulationView.Simulation = simulation;

            _recentSteps.Clear();
            _clock.Restart();
            Text = path == null ? "Verlet-simulering – standardscen" : $"Verlet-simulering – {Path.GetFileName(path)}";
            simulationView.Invalidate();
        }

        /// <summary>Mitten av alla Verlets och radien på en sfär runt mitten som rymmer dem, minst 1 m.</summary>
        private static (Vector3 center, float radius) BoundingSphere(List<Verlet> verlets)
        {
            if (verlets.Count == 0) return (Vector3.Zero, 4f);
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            foreach (var v in verlets)
            {
                min = Vector3.Min(min, v.Position - new Vector3(v.Radius));
                max = Vector3.Max(max, v.Position + new Vector3(v.Radius));
            }
            var center = (min + max) / 2f;
            float radius = verlets.Max(v => Vector3.Distance(v.Position, center) + v.Radius);
            return (center, MathF.Max(radius, 1f));
        }

        /// <summary>Öppnar en scenfil. Visar felet och returnerar false om den inte gick att öppna eller köra.</summary>
        private bool TryLoadSceneFile(string path)
        {
            try
            {
                LoadScene(Scene.Load(path), path);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                MessageBox.Show(this, $"Kunde inte öppna scenen {Path.GetFileName(path)}:\n\n{ex.Message}",
                                "Öppna scen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        private void OpenSceneWithDialog()
        {
            using var dialog = new OpenFileDialog { Filter = SceneFileFilter, Title = "Öppna scen" };
            if (dialog.ShowDialog(this) == DialogResult.OK)
                TryLoadSceneFile(dialog.FileName);
        }

        /// <summary>
        /// Klick på en rörlig Verlet ger den en kraftig hastighet rakt uppåt. Verleten som träffas
        /// är den första som strålen från kameran genom muspekaren går igenom. Behållare räknas
        /// inte, så att ett klick genom skålen träffar Verlets inuti den.
        /// </summary>
        private void OnRayClicked(Vector3 origin, Vector3 direction)
        {
            var verlet = Simulation.FirstHit(_launchable, origin, direction);
            if (verlet == null) return;

            _simulation.LaunchUp(verlet, (float)launchStrengthInput.Value);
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

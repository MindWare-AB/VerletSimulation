using System.Diagnostics;
using System.Numerics;

namespace VerletSimulation
{
    /// <summary>
    /// Simulation > Balls: standardscenen, skålen med 100 bollar, eller en scenfil, som står still tills <see cref="Running"/> sätts med Body > Iterate. Ett klick
    /// skjuter upp en Verlet, och statusraderna visar hur lång tid varje steg tar. Till och med version 4.12 var det ett eget
    /// program.
    /// </summary>
    public partial class SceneSimulation : UserControl
    {
        private Simulation _simulation = new();

        // Verlets som ett klick kan skjuta upp: rörliga och inte behållare för andra Verlets.
        private List<Verlet> _launchable = new();
        private readonly System.Windows.Forms.Timer _timer = new();
        private readonly Stopwatch _clock = new();

        // Mätning av hur lång tid varje fysiksteg tar att beräkna.
        private readonly Stopwatch _stepTimer = new();
        private readonly Queue<(double time, StepStats stats, double paintMs)> _recentSteps = new();

        // Statusraden längst ner: tid per del av steget och vad som räknades, se ShowStepTime.
        private readonly BufferedLabel _measureLabel = new()
        {
            Dock = DockStyle.Bottom,
            AutoSize = false,
            BackColor = Color.FromArgb(35, 35, 45),
            ForeColor = Color.Gainsboro,
            Padding = new Padding(8, 0, 8, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            Text = "Mätning: –"
        };

        public SceneSimulation()
        {
            InitializeComponent();
            // Bakgrunden är annars systemets ljusa grå, som syns vitt om något i fönstret
            // för ett ögonblick lämnar en yta fri. Samma mörka färg som statusraderna.
            BackColor = statusPanel.BackColor;
            _measureLabel.Height = _measureLabel.Font.Height * 2 + LogicalToDeviceUnits(8);
            Controls.Add(_measureLabel);

            simulationView.RayClicked += OnRayClicked;
            openSceneButton.Click += (_, _) => OpenSceneWithDialog();
            defaultSceneButton.Click += (_, _) => LoadDefaultScene();

            _timer.Interval = 15;
            _timer.Tick += OnTick;
        }

        /// <summary>
        /// Laddar en scen, som står still tills <see cref="Running"/> sätts. Utan <paramref name="scenePath"/>, eller om filen inte går att öppna, blir
        /// det standardscenen: skålen med 100 bollar, från mappen Verlets på skrivbordet.
        /// </summary>
        public void ShowScene(string? scenePath = null)
        {
            if (scenePath == null || !TryLoadSceneFile(scenePath)) LoadDefaultScene();
        }

        /// <summary>Vad som simuleras, till fönstrets titel.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string SceneName { get; private set; } = "";

        /// <summary>Scenen som simuleras.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Scene Scene { get; private set; } = new();

        /// <summary>Filen som scenen öppnades från eller senast sparades i, eller null för standardscenen.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string? ScenePath { get; private set; }

        /// <summary>
        /// En kopia av scenen med varje Verlet där den är just nu i simuleringen, till File > Save. Farterna följer inte med,
        /// så att en scen som sparas medan den går startar från vila när den öppnas.
        /// </summary>
        public Scene CurrentScene()
        {
            var copy = Scene.FromJson(Scene.ToJson());
            // SceneBuilder gör simuleringens Verlets i samma ordning som scenens.
            for (int i = 0; i < copy.Verlets.Count; i++) copy.Verlets[i].Position = _simulation.Verlets[i].Position;
            return copy;
        }

        /// <summary>Sparar <paramref name="scene"/>, från <see cref="CurrentScene"/>, som en scenfil som VerletEditor kan öppna.</summary>
        public void Save(Scene scene, string path)
        {
            SceneRoot.SaveWithRoot(scene, path);
            ScenePath = path;
            SceneName = Path.GetFileName(path);
        }

        /// <summary>Vyn som scenen ritas i, till statusradens zoom och musposition.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public SimulationView View => simulationView;

        /// <summary>En annan scen har laddats, se <see cref="SceneName"/>.</summary>
        public event EventHandler? SceneLoaded;

        /// <summary>
        /// Om simuleringen går. Annars står scenen still, men den ritas och kameran
        /// går att styra. Tiden medan den står still räknas inte med när den startas igen.
        /// </summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Running
        {
            get => _timer.Enabled;
            set
            {
                if (value == _timer.Enabled) return;
                _clock.Restart();
                _timer.Enabled = value;
            }
        }

        /// <summary>
        /// Bygger en ny simulering ur scenens Verlets och constraints, som står still. Kameran riktas mot mitten
        /// av alla Verlets och anpassas efter hur stor plats de tar.
        /// </summary>
        private void LoadScene(Scene scene, string? path)
        {
            Running = false; // en ny scen står still före det första steget, tills Body > Iterate startar den
            var built = SceneBuilder.Build(scene);

            var simulation = new Simulation();
            simulation.Verlets.AddRange(built.Verlets);
            simulation.Constraints.AddRange(built.Constraints);
            simulationView.Scene = scene;
            _simulation = simulation;
            _launchable = built.Verlets.Where(v => !v.IsPinned && !built.Containers.Contains(v)).ToList();

            // Kameran tittar snett ovanifrån på en sfär som rymmer alla Verlets.
            var (center, radius) = BoundingSphere(built.Verlets);
            var camera = simulationView.Camera;
            camera.ShowWhole(center, radius * 3f);
            simulationView.Simulation = simulation;
            Scene = scene;

            _recentSteps.Clear();
            _clock.Restart();
            ScenePath = path;
            SceneName = path == null ? "standardscen" : Path.GetFileName(path);
            SceneLoaded?.Invoke(this, EventArgs.Empty);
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

        /// <summary>Mappen Verlets på skrivbordet, där skålen och bollen sparats med VerletEditor.</summary>
        private static string DefaultSceneFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "Verlets");

        /// <summary>
        /// Standardscenen: skålen från bowl och bollen från ball, .verlet eller .json, i mappen Verlets på skrivbordet,
        /// med bollen kopierad 100 gånger inuti skålen. Går filerna inte att läsa visas varför, och
        /// simuleringen blir tom.
        /// </summary>
        private void LoadDefaultScene()
        {
            string folder = DefaultSceneFolder, bowl = SceneFileName.In(folder, "bowl"), ball = SceneFileName.In(folder, "ball");
            try
            {
                LoadScene(Scene.CreateDefault(bowl, ball), null);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                MessageBox.Show(this, $"Kunde inte bygga standardscenen av {Path.GetFileName(bowl)} och {Path.GetFileName(ball)} i {folder}:\n\n{ex.Message}",
                                "Standardscen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LoadScene(new Scene(), null);
            }
        }

        /// <summary>Öppnar en scenfil. Visar felet och returnerar false om den inte gick att öppna eller köra.</summary>
        private bool TryLoadSceneFile(string path)
        {
            try
            {
                LoadScene(EditorSceneFile.Load(path).Scene, path);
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
            using var dialog = new OpenFileDialog { Filter = SceneFileName.OpenFilter, Title = "Öppna scen", InitialDirectory = DataFolder.Find(DataFolder.Scenes) ?? "" };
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

            if (FindForm()?.WindowState != FormWindowState.Minimized)
            {
                _stepTimer.Restart();
                _simulation.Step(dt);
                _stepTimer.Stop();
                ShowStepTime(_stepTimer.Elapsed.TotalMilliseconds, _simulation.LastStats, simulationView.LastPaintMs);
            }

            simulationView.Invalidate();
        }

        /// <summary>
        /// Tangenten C slår på och av ritningen av constraint-strecken och V av vinklarna, var fokus än är i fönstret: Form1
        /// skickar hit tangenterna medan vyn visas. Returnerar om tangenten användes.
        /// </summary>
        public bool HandleKey(Keys key)
        {
            if (key == Keys.C) simulationView.ShowConstraints = !simulationView.ShowConstraints;
            else if (key == Keys.V) simulationView.ShowAngles = !simulationView.ShowAngles;
            else return false;
            simulationView.Invalidate();
            return true;
        }

        /// <summary>
        /// Visar senaste stegets tid och medelvärdet över den senaste sekunden i statuspanelen, och längst ner
        /// medelvärdena för kollisioner, constraints, integrering och ritning, och antalet Verlets, constraints,
        /// kollisionspar och kollisionstester per steg. Ritningen är den senaste, som gjordes efter förra steget.
        /// </summary>
        private void ShowStepTime(double ms, StepStats stats, double paintMs)
        {
            double now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
            _recentSteps.Enqueue((now, stats, paintMs));
            while (_recentSteps.Peek().time < now - 1.0)
                _recentSteps.Dequeue();

            // Texten uppdateras högst en gång per sekund, så att den hinner läsas och inte kostar tid varje bildruta.
            if (now - _lastStatusUpdate < 1.0) return;
            _lastStatusUpdate = now;
            long rebuildStart = Stopwatch.GetTimestamp();

            // Statusradernas egen kostnad: förra ombyggnaden av texterna (formatering, textbyte och den
            // layout det ger) och den senaste ritningen av dem, som görs efter ombyggnaden.
            double statusPaint = statusLabel.LastPaintMs + _measureLabel.LastPaintMs;
            double average = _recentSteps.Average(s => s.stats.TotalMs);
            statusLabel.SetText($"Fysiksteg: {ms:F2} ms    Medel senaste sekunden: {average:F2} ms ({_recentSteps.Count} steg)    " +
                                $"Statusrader: ombyggnad {_lastStatusRebuildMs:F2} ms, ritning {statusPaint:F2} ms");

            double Avg(Func<StepStats, double> part) => _recentSteps.Average(s => part(s.stats));
            double paint = _recentSteps.Average(s => s.paintMs);
            _measureLabel.SetText(
                $"Per steg, medel senaste sekunden:  kollisioner {Avg(s => s.CollisionMs):F2} ms   constraints {Avg(s => s.ConstraintMs):F2} ms   " +
                $"integrering {Avg(s => s.IntegrationMs):F2} ms   ritning {paint:F2} ms\n" +
                $"{stats.VerletCount:N0} Verlets   {stats.ConstraintCount:N0} constraints   {stats.CollisionCount:N0} kollisionspar   " +
                $"{stats.RingTests:N0} ringtester och {stats.CollisionTests:N0} kollisionstester per steg ({_simulation.SubSteps} delsteg × {_simulation.SolverIterations} varv)");
            _lastStatusRebuildMs = Stopwatch.GetElapsedTime(rebuildStart).TotalMilliseconds;
        }
        private double _lastStatusUpdate;
        private double _lastStatusRebuildMs;
    }
}

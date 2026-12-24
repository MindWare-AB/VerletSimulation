using System.Diagnostics;
using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Innehållet i statusraden längst ner i VerletEditor och VerletSimulation: en text, musens position i pixlar på
    /// skärmen och i meter i scenen, bilder per sekund, och zoomen med ett reglage och en knapp på var sida om det. Delarna
    /// skapas här och inte i formulärens InitializeComponent, eftersom Visual Studios designer inte kan spara reglagets
    /// ToolStripControlHost och gör om den till en TrackBar direkt i statusraden, som inte går att bygga.
    /// </summary>
    public sealed class ViewStatusBar
    {
        /// <summary>Minsta och största zoom, som faktor mot den som visar hela scenen.</summary>
        public const float MinZoom = 1f / 16f, MaxZoom = 1024f;

        // Zoomreglagets värde v ger zoomen 2^(v / ZoomTicksPerDoubling).
        private const int ZoomTicksPerDoubling = 4;

        private readonly StatusStrip _strip;
        private readonly ToolStripStatusLabel _textLabel = new() { Name = "statusLabel", AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };
        private readonly ToolStripStatusLabel _mouseScreenLabel, _mouseWorldLabel, _frameRateLabel;
        private readonly ToolStripStatusLabel _zoomLabel = new() { Name = "zoomLabel", Text = "Zoom 100 %" };
        private readonly TrackBar _zoomTrackBar = new()
        {
            AutoSize = false, Name = "zoomTrackBar", Size = new Size(320, 22), TickStyle = TickStyle.None,
            Minimum = TicksOf(MinZoom), Maximum = TicksOf(MaxZoom)
        };
        private readonly ToolStripButton _zoomOutButton, _zoomInButton;
        private readonly System.ComponentModel.Container _timers = new();

        private bool _updating; // medan reglaget ställs från koden, så att det inte räknas som användarens val

        /// <summary>Användaren har valt en zoom med reglaget eller knapparna.</summary>
        public event Action<float>? ZoomChosen;

        /// <param name="strip">Den tomma statusraden som delarna läggs i.</param>
        /// <param name="running">Om simuleringen går, så att bilder per sekund ska visas.</param>
        public ViewStatusBar(StatusStrip strip, Func<bool> running)
        {
            _strip = strip;
            _running = running;
            _zoomOutButton = ZoomButton("zoomOutButton", "−", -1, "Zooma ut");
            _zoomInButton = ZoomButton("zoomInButton", "+", 1, "Zooma in");
            var zoomHost = new ToolStripControlHost(_zoomTrackBar)
            {
                AutoSize = false,
                Name = "zoomHost",
                Size = new Size(320, 22),
                // Ingen hjälptext, varken här, på reglaget eller på knapparna: den lade sig ovanpå dem.
                AutoToolTip = false
            };
            strip.Items.AddRange([_textLabel, _zoomLabel, _zoomOutButton, zoomHost, _zoomInButton]);
            _mouseScreenLabel = Field("mouseScreenLabel", "Skärm: -8888, -8888 px", "Musens position på skärmen, i pixlar från övre vänstra hörnet.");
            _mouseWorldLabel = Field("mouseWorldLabel", "Värld: x -888,88  y -888,88  z -888,88 m", "Musens position i scenen, i meter, i planet genom origo som är vänt mot dig.");
            _frameRateLabel = Field("frameRateLabel", "F/S: 888,8", "Ritade bilder per sekund medan simuleringen går, i medeltal under de senaste sekunderna.");
            strip.ShowItemToolTips = true; // hela texten som tooltip, se Text
            strip.SizeChanged += (_, _) => FitText();
            _zoomTrackBar.BringToFront(); // reglaget överst bland statusradens kontroller
            _zoomTrackBar.ValueChanged += (_, _) =>
            {
                if (!_updating) ZoomChosen?.Invoke(MathF.Pow(2f, _zoomTrackBar.Value / (float)ZoomTicksPerDoubling));
            };
            UpdateMousePosition();
            // Tillräckligt sällan för att siffran ska gå att läsa.
            var frameRateTimer = new System.Windows.Forms.Timer(_timers) { Interval = 500 };
            frameRateTimer.Tick += (_, _) => UpdateFrameRate();
            UpdateFrameRate();
            frameRateTimer.Start();
            strip.Disposed += (_, _) => _timers.Dispose();
        }

        /// <summary>Ett fält före zoomtexten med fast bredd efter en lång text, så att statusraden inte hoppar när siffrorna ändras.</summary>
        private ToolStripStatusLabel Field(string name, string widest, string tip)
        {
            var label = new ToolStripStatusLabel
            {
                Name = name,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                BorderSides = ToolStripStatusLabelBorderSides.Left,
                ToolTipText = tip,
                Size = new Size(TextRenderer.MeasureText(widest, _strip.Font).Width + 8, _textLabel.Height)
            };
            _strip.Items.Insert(_strip.Items.IndexOf(_zoomLabel), label);
            return label;
        }

        // ---- Vyn ----

        // Vyn som musens position och bilderna gäller, och hur en punkt i den blir en punkt i scenen.
        private Control? _view;
        private Func<Point, Vector3>? _worldAt;
        private readonly HashSet<Control> _known = [];

        /// <summary>
        /// Musens position och bilder per sekund gäller <paramref name="view"/> från och med nu. <paramref name="worldAt"/> ger
        /// punkten i scenen under en punkt i vyn.
        /// </summary>
        public void Follow(Control view, Func<Point, Vector3> worldAt)
        {
            _view = view;
            _worldAt = worldAt;
            _mouseAt = null;
            ForgetFrames();
            UpdateMousePosition();
            if (!_known.Add(view)) return;
            view.Paint += (_, _) => { if (_view == view) _paintedFrames++; };
            view.MouseMove += (_, e) => MouseAt(e.Location);
            view.MouseLeave += (_, _) => MouseAt(null);
            void MouseAt(Point? at)
            {
                if (_view != view) return;
                _mouseAt = at;
                UpdateMousePosition();
            }
        }

        // ---- Musens position ----

        // Var musen är i vyn, eller null när den är utanför.
        private Point? _mouseAt;

        /// <summary>Visar musens position, eller ett streck när den är utanför vyn. Anropas också när vyn har ändrats under musen.</summary>
        public void UpdateMousePosition()
        {
            if (_mouseAt is not { } at || _view == null || _worldAt == null)
            {
                _mouseScreenLabel.Text = "Skärm: –";
                _mouseWorldLabel.Text = "Värld: –";
                return;
            }
            var screen = _view.PointToScreen(at);
            var world = _worldAt(at);
            _mouseScreenLabel.Text = $"Skärm: {screen.X}, {screen.Y} px";
            _mouseWorldLabel.Text = $"Värld: x {Meters(world.X)}  y {Meters(world.Y)}  z {Meters(world.Z)} m";
        }

        // Avrundat först, och + 0 så att ett litet negativt tal inte visas som -0,00.
        private static string Meters(float value) => (MathF.Round(value, 2) + 0f).ToString("0.00");

        // ---- Bilder per sekund ----

        private readonly Func<bool> _running;
        private readonly Stopwatch _frameRateClock = new();
        private int _paintedFrames;

        // Medelvärdet gäller så här många mätningar, en varje halv sekund, så att siffran inte hoppar.
        private const int AveragedMeasurements = 6;
        private readonly Queue<(int Frames, double Seconds)> _measurements = new();

        /// <summary>Börjar om mätningen, så att medelvärdet inte räknar med en annan vy eller tiden före ett stopp.</summary>
        private void ForgetFrames()
        {
            _measurements.Clear();
            _paintedFrames = 0;
            _frameRateClock.Reset();
        }

        /// <summary>
        /// Visar hur många bilder per sekund som har ritats, i medeltal under de senaste tre sekunderna. När simuleringen står still ritas vyn bara om när
        /// något ändras, och då säger antalet inget om farten; fältet visar i stället ett streck.
        /// </summary>
        private void UpdateFrameRate()
        {
            double seconds = _frameRateClock.Elapsed.TotalSeconds;
            // Klockan går bara medan simuleringen går, så att den första mätningen inte räknar med tiden före starten.
            if (!_running())
            {
                ForgetFrames();
                _frameRateLabel.Text = "F/S: –";
                return;
            }
            if (seconds > 0)
            {
                _measurements.Enqueue((_paintedFrames, seconds));
                if (_measurements.Count > AveragedMeasurements) _measurements.Dequeue();
                // Alla bilder genom hela tiden, så att en lång mätning väger mer än en kort.
                _frameRateLabel.Text = $"F/S: {_measurements.Sum(m => m.Frames) / _measurements.Sum(m => m.Seconds):0.0}";
            }
            _frameRateClock.Restart();
            _paintedFrames = 0;
        }

        // ---- Zoom ----

        private static int TicksOf(float zoom) => (int)MathF.Round(MathF.Log2(zoom) * ZoomTicksPerDoubling);

        /// <summary>Visar zoomen <paramref name="zoom"/>, där 1 visar hela scenen, i texten och på reglaget.</summary>
        public void ShowZoom(float zoom)
        {
            _updating = true;
            try { _zoomTrackBar.Value = Math.Clamp(TicksOf(zoom), _zoomTrackBar.Minimum, _zoomTrackBar.Maximum); }
            finally { _updating = false; }
            _zoomOutButton.Enabled = _zoomTrackBar.Value > _zoomTrackBar.Minimum;
            _zoomInButton.Enabled = _zoomTrackBar.Value < _zoomTrackBar.Maximum;
            string text = $"Zoom {zoom * 100f:0} %";
            if (_zoomLabel.Text == text) return;
            _zoomLabel.Text = text;
            FitText(); // zoomtexten kan ha blivit bredare eller smalare
        }

        /// <summary>
        /// En knapp som flyttar zoomreglaget ett steg, <paramref name="step"/>: ett klick är ett steg, och hålls
        /// knappen nere fortsätter den efter en kort stund.
        /// </summary>
        private ToolStripButton ZoomButton(string name, string text, int step, string accessibleName)
        {
            var button = new ToolStripButton(text)
            {
                Name = name, DisplayStyle = ToolStripItemDisplayStyle.Text, AutoToolTip = false, AccessibleName = accessibleName
            };
            var repeat = new System.Windows.Forms.Timer(_timers);
            bool repeated = false;
            void Step() => _zoomTrackBar.Value = Math.Clamp(_zoomTrackBar.Value + step, _zoomTrackBar.Minimum, _zoomTrackBar.Maximum);
            button.MouseDown += (_, e) =>
            {
                repeated = false;
                if (e.Button != MouseButtons.Left) return;
                repeat.Interval = 400;
                repeat.Start();
            };
            button.MouseUp += (_, _) => repeat.Stop();
            button.MouseLeave += (_, _) => repeat.Stop();
            repeat.Tick += (_, _) =>
            {
                if (!button.Enabled || Control.MouseButtons != MouseButtons.Left) { repeat.Stop(); return; }
                repeated = true;
                repeat.Interval = 80;
                Step();
            };
            button.Click += (_, _) =>
            {
                if (!repeated) Step(); // släpps knappen efter att ha hållits nere är stegen redan tagna
                repeated = false;
            };
            return button;
        }

        // ---- Texten ----

        // Hela texten; etiketten visar den avkortad till sin bredd.
        private string _text = "";

        /// <summary>
        /// Visar hur många Verlets och constraints som finns i <paramref name="scene"/> och, om det inte är tomt,
        /// <paramref name="message"/>. Ett långt meddelande får inte plats; hela texten syns när muspekaren hålls över den.
        /// </summary>
        public void ShowText(Scene scene, string message)
        {
            int pinnedCount = scene.Verlets.Count(v => v.Pinned);
            string counts = $"{scene.Verlets.Count} Verlets ({pinnedCount} pinned)   ·   {scene.Constraints.Count} constraints";
            _text = message.Length > 0 ? $"{counts}   ·   {message}" : counts;
            _textLabel.ToolTipText = _text.Replace("   ·   ", "\n").Replace(". ", ".\n");
            FitText();
        }

        /// <summary>
        /// Ger texten den bredd som blir över i statusraden när de andra delarna har fått sin plats, och kortar av den med "…"
        /// om den inte får plats. Med Spring räknade statusraden med hela textens bredd, så att en lång text kunde knuffa ut
        /// zoomreglaget eller hamna över det, och då gick det inte att dra i.
        /// </summary>
        private void FitText()
        {
            int others = 0;
            // Den önskade bredden och inte den nuvarande, som kan vara gammal, och även för delar som statusraden har
            // gömt för att de inte fick plats.
            foreach (ToolStripItem item in _strip.Items)
            {
                if (item == _textLabel) continue;
                int itemWidth = item.AutoSize ? item.GetPreferredSize(Size.Empty).Width : item.Width;
                others += itemWidth + item.Margin.Horizontal;
            }
            int grip = _strip.SizingGrip ? _strip.SizeGripBounds.Width : 0;
            int width = Math.Max(0, _strip.DisplayRectangle.Width - grip - others - _textLabel.Margin.Horizontal - 2);

            _textLabel.Size = new Size(width, _textLabel.Height);
            _textLabel.Text = Ellipsize(_text, _textLabel.Font, width - _textLabel.Padding.Horizontal - 8);
        }

        /// <summary>Texten som den är om den får plats på bredden, annars så lång början av den som får plats, följd av "…".</summary>
        private static string Ellipsize(string text, Font font, int width)
        {
            static int Measure(string s, Font f) => TextRenderer.MeasureText(s, f, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
            if (Measure(text, font) <= width) return text;

            // Den längsta början som får plats tillsammans med "…".
            int lo = 0, hi = text.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (Measure(text[..mid].TrimEnd() + "…", font) <= width) lo = mid;
                else hi = mid - 1;
            }
            return lo == 0 ? "" : text[..lo].TrimEnd() + "…";
        }
    }
}

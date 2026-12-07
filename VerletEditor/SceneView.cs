using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Från vilket håll scenen visas.</summary>
    public enum EditorView
    {
        /// <summary>Ovanifrån: x åt höger och z nedåt på skärmen.</summary>
        Top,
        /// <summary>Från sidan: x åt höger och y uppåt på skärmen.</summary>
        Side
    }

    /// <summary>
    /// Ritar en Scene i 2D, ovanifrån eller från sidan, och låter användaren lägga till,
    /// markera, dra och ta bort Verlets och constraints. Allt i scenen är Verlets: en Verlet
    /// som andra ska vara inuti ritas genomskinlig, som en behållare, och alla andra fyllda.
    /// Koordinaten som inte syns i vyn (y ovanifrån, z från sidan) ändras aldrig av att dra.
    /// </summary>
    public class SceneView : UserControl
    {
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Scene? Scene
        {
            get => _scene;
            set
            {
                _scene = value;
                CancelPending();
                Selected = null;
                FitToScene();
            }
        }
        private Scene? _scene;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public EditorView View
        {
            get => _view;
            set { _view = value; FitToScene(); }
        }
        private EditorView _view = EditorView.Top;

        /// <summary>Vilka typer av constraints som ritas. Det markerades constraints ritas alltid.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public HashSet<SceneConstraintType> VisibleConstraintTypes { get; } = [.. Enum.GetValues<SceneConstraintType>()];

        /// <summary>
        /// Det markerade som panelen visar: en Verlet (SceneVerlet), en constraint (SceneConstraint) eller inget.
        /// När flera Verlets är markerade med Ctrl-klick är det den senast markerade. Att sätta
        /// Selected ersätter hela markeringen.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public object? Selected
        {
            get => _selected;
            set => SetSelection(value is SceneVerlet v ? [v] : [], value is SceneConstraint c ? [c] : [], value);
        }
        private object? _selected;

        /// <summary>Alla markerade Verlets, i den ordning de markerades.</summary>
        [Browsable(false)]
        public IReadOnlyList<SceneVerlet> SelectedVerlets => _selectedVerlets;
        private readonly List<SceneVerlet> _selectedVerlets = new();

        /// <summary>Alla markerade constraints, i den ordning de markerades.</summary>
        [Browsable(false)]
        public IReadOnlyList<SceneConstraint> SelectedConstraints => _selectedConstraints;
        private readonly List<SceneConstraint> _selectedConstraints = new();

        private void SetSelection(List<SceneVerlet> verlets, List<SceneConstraint> constraints, object? primary)
        {
            if (ReferenceEquals(_selected, primary) && _selectedVerlets.SequenceEqual(verlets)
                && _selectedConstraints.SequenceEqual(constraints)) return;
            _selectedVerlets.Clear();
            _selectedVerlets.AddRange(verlets);
            _selectedConstraints.Clear();
            _selectedConstraints.AddRange(constraints);
            _selectedVerletIds.Clear();
            _selectedVerletIds.UnionWith(verlets.Select(v => v.Id));
            _selectedConstraintSet.Clear();
            _selectedConstraintSet.UnionWith(constraints);
            _selected = primary;
            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Ctrl-klick: lägger till en Verlet eller en constraint i markeringen, eller tar bort den om den
        /// redan är markerad. Det senast tillagda blir det som panelen visar.
        /// </summary>
        private void ToggleSelected(object item)
        {
            var verlets = _selectedVerlets.ToList();
            var constraints = _selectedConstraints.ToList();
            bool added = item switch
            {
                SceneVerlet v => verlets.Remove(v) ? false : Add(verlets, v),
                SceneConstraint c => constraints.Remove(c) ? false : Add(constraints, c),
                _ => false
            };
            object? primary = added ? item
                : ReferenceEquals(_selected, item) ? (object?)constraints.LastOrDefault() ?? verlets.LastOrDefault()
                : _selected;
            SetSelection(verlets, constraints, primary);

            static bool Add<T>(List<T> list, T value) { list.Add(value); return true; }
        }

        /// <summary>Markerar alla Verlets i scenen.</summary>
        public void SelectAllVerlets()
        {
            if (_scene == null) return;
            CancelPending();
            var verlets = _scene.Verlets.ToList();
            SetSelection(verlets, [], verlets.LastOrDefault());
            StatusMessage = $"{verlets.Count} Verlets markerade.";
        }

        /// <summary>Markerar alla constraints i scenen. Markerade constraints ritas även om deras typ är dold.</summary>
        public void SelectAllConstraints()
        {
            if (_scene == null) return;
            CancelPending();
            var constraints = _scene.Constraints.ToList();
            SetSelection([], constraints, constraints.LastOrDefault());
            StatusMessage = $"{constraints.Count} constraints markerade.";
        }

        // Samma markering som mängder, så att det går snabbt att fråga även när tusentals är markerade.
        private readonly HashSet<int> _selectedVerletIds = new();
        private readonly HashSet<SceneConstraint> _selectedConstraintSet = new(ReferenceEqualityComparer.Instance);

        private bool IsSelectedVerlet(int id) => _selectedVerletIds.Contains(id);

        private bool IsSelectedConstraint(SceneConstraint constraint) => _selectedConstraintSet.Contains(constraint);

        /// <summary>Skapar en ny Verlet med egenskaperna från panelen. Id och position sätts av SceneView.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Func<SceneVerlet>? NewVerletFactory { get; set; }

        /// <summary>Instruktion eller meddelande till användaren, t.ex. vad som ska klickas härnäst.</summary>
        [Browsable(false)]
        public string StatusMessage
        {
            get => _statusMessage;
            private set { _statusMessage = value; StatusMessageChanged?.Invoke(this, EventArgs.Empty); }
        }
        private string _statusMessage = "";

        public event EventHandler? SelectionChanged;

        /// <summary>Scenen har ändrats: något har lagts till, flyttats eller tagits bort.</summary>
        public event EventHandler? SceneChanged;

        public event EventHandler? StatusMessageChanged;

        private const float HandlePixels = 8f; // hur nära en behållares kant eller mitt, eller en linje, ett klick måste vara
        private float _halfExtent = 5f;        // halva bredden av det som syns, i meter

        // Pågående drag: alla markerade Verlets flyttas, var och en med sin förskjutning från muspekaren.
        private List<(SceneVerlet verlet, Vector2 offset)>? _drag;
        private bool _dragMoved;

        // Pågående tillägg: en Verlet som placeras vid nästa klick, eller en constraint vars två Verlets klickas.
        private bool _placingVerlet;
        private SceneConstraintType? _pendingConstraint;
        private SceneVerlet? _pendingFirst;   // för inuti och utanför: den yttre, t.ex. skålen
        private int _pendingAdded;            // hur många constraints som lagts till mot den yttre

        public SceneView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            DoubleBuffered = true;
            BackColor = Color.FromArgb(20, 20, 28);
        }

        /// <summary>Svenskt namn på en constrainttyp, för panel och statusrad.</summary>
        public static string NameOf(SceneConstraintType type) => type switch
        {
            SceneConstraintType.Distance => "fast avstånd",
            SceneConstraintType.Inside => "inuti",
            _ => "utanför"
        };

        // ---- Koordinater ----

        /// <summary>Pixlar per meter.</summary>
        private float PixelsPerMeter => MathF.Min(ClientSize.Width, ClientSize.Height) / 2f / _halfExtent;

        /// <summary>De två koordinater som syns i vyn: (x, z) ovanifrån och (x, y) från sidan.</summary>
        private Vector2 PlaneOf(Vector3 p) => _view == EditorView.Top ? new(p.X, p.Z) : new(p.X, p.Y);

        /// <summary>Byter ut de två synliga koordinaterna och behåller den dolda.</summary>
        private Vector3 WithPlane(Vector3 p, Vector2 plane) =>
            _view == EditorView.Top ? new(plane.X, p.Y, plane.Y) : new(plane.X, plane.Y, p.Z);

        private PointF ToScreen(Vector2 plane)
        {
            float s = PixelsPerMeter;
            float sign = _view == EditorView.Top ? 1f : -1f; // z nedåt ovanifrån, y uppåt från sidan
            return new PointF(ClientSize.Width / 2f + plane.X * s, ClientSize.Height / 2f + sign * plane.Y * s);
        }

        private PointF ToScreen(SceneVerlet verlet) => ToScreen(PlaneOf(verlet.Position));

        private float ScreenRadius(SceneVerlet verlet) => MathF.Max(2f, verlet.Radius * PixelsPerMeter);

        private Vector2 ToPlane(Point screen)
        {
            float s = PixelsPerMeter;
            float sign = _view == EditorView.Top ? 1f : -1f;
            return new Vector2((screen.X - ClientSize.Width / 2f) / s, sign * (screen.Y - ClientSize.Height / 2f) / s);
        }

        /// <summary>Den dolda koordinaten sorterar Verlets så att de närmaste ritas sist.</summary>
        private float NearDepth(Vector3 p) => _view == EditorView.Top ? p.Y : p.Z;

        /// <summary>Den dolda koordinaten: y ovanifrån, z från sidan.</summary>
        private float HiddenOf(Vector3 p) => _view == EditorView.Top ? p.Y : p.Z;

        /// <summary>Ställer in skalan så att hela scenen syns, minst 5 m åt varje håll.</summary>
        public void FitToScene()
        {
            _halfExtent = 5f;
            GrowToFit();
            Invalidate();
        }

        /// <summary>Zoomar ut om någon Verlet hamnat utanför det som syns, men zoomar aldrig in.</summary>
        private void GrowToFit()
        {
            if (_scene == null) return;
            foreach (var v in _scene.Verlets)
            {
                var p = PlaneOf(v.Position);
                float needed = (MathF.Max(MathF.Abs(p.X), MathF.Abs(p.Y)) + v.Radius) * 1.15f;
                if (needed > _halfExtent) _halfExtent = needed;
            }
        }

        // ---- Ritning ----

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;

            DrawGrid(g);
            if (_scene == null) return;

            var containers = _scene.ContainerIds();
            float width = LineWidth;

            // Behållare först, de största längst bak, genomskinliga så att det som är inuti syns.
            foreach (var v in _scene.Verlets.Where(v => containers.Contains(v.Id)).OrderByDescending(v => v.Radius))
            {
                var c = ToScreen(v);
                float r = ScreenRadius(v);
                using var fill = new SolidBrush(Color.FromArgb(45, Lighten(v.Color, 0.35f)));
                using var pen = new Pen(Lighten(v.Color, 0.6f), width);
                g.FillEllipse(fill, c.X - r, c.Y - r, 2 * r, 2 * r);
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
                if (v.Fixed) DrawPin(g, c, Lighten(v.Color, 0.6f));
            }

            // Övriga Verlets fyllda, sorterade efter den dolda koordinaten.
            foreach (var v in _scene.Verlets.Where(v => !containers.Contains(v.Id)).OrderBy(v => NearDepth(v.Position)))
            {
                var c = ToScreen(v);
                float r = ScreenRadius(v);
                using var fill = new SolidBrush(v.Color);
                using var pen = new Pen(Darken(v.Color), 1.5f);
                g.FillEllipse(fill, c.X - r, c.Y - r, 2 * r, 2 * r);
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
                if (v.Fixed) DrawPin(g, c, IsLight(v.Color) ? Color.Black : Color.White);
            }

            // Constraints ritas ovanpå, som linjer mellan mittpunkterna i typens färg. Inuti ritas
            // som en ring runt den inre Verleten, och linjen till behållarens mitt bara när
            // constrainten eller någon av dess Verlets är markerad; annars blir det en stjärna av
            // linjer mot mitten när många Verlets ligger i samma behållare.
            var byId = _scene.Verlets.ToDictionary(v => v.Id);
            foreach (var constraint in _scene.Constraints)
            {
                bool selected = IsSelectedConstraint(constraint);
                if (!selected && !IsVisible(constraint)) continue;
                if (!byId.TryGetValue(constraint.A, out var va) || !byId.TryGetValue(constraint.B, out var vb)) continue;
                var a = ToScreen(va);
                var b = ToScreen(vb);
                bool inside = constraint.Type == SceneConstraintType.Inside;
                bool line = !inside || selected || IsSelectedVerlet(constraint.A) || IsSelectedVerlet(constraint.B);
                float ring = inside ? ScreenRadius(va) + 2f * width : 0f;
                if (selected)
                {
                    // Den constraint som panelen visar får en bredare guldkant än övriga markerade.
                    using var halo = new Pen(Color.Gold, width * (ReferenceEquals(constraint, _selected) ? 3f : 2.5f));
                    g.DrawLine(halo, a, b);
                    if (ring > 0f) g.DrawEllipse(halo, a.X - ring, a.Y - ring, 2 * ring, 2 * ring);
                }
                using var pen = new Pen(ConstraintStyle.ColorOf(constraint.Type), width) { DashStyle = DashOf(constraint.Type) };
                if (line) g.DrawLine(pen, a, b);
                if (ring > 0f) g.DrawEllipse(pen, a.X - ring, a.Y - ring, 2 * ring, 2 * ring);
            }

            // Varje markerad Verlet får en streckad guldring; den som panelen visar får en tjockare.
            foreach (var sel in _selectedVerlets)
            {
                var c = ToScreen(sel);
                float r = ScreenRadius(sel) + 3f;
                using var pen = new Pen(Color.Gold, ReferenceEquals(sel, _selected) ? width * 1.5f : width) { DashStyle = DashStyle.Dash };
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
            }

            // Första Verleten för en constraint som håller på att läggas till.
            if (_pendingFirst != null && _pendingConstraint is { } type)
            {
                var c = ToScreen(_pendingFirst);
                float r = ScreenRadius(_pendingFirst) + 2f * width;
                using var pen = new Pen(ConstraintStyle.ColorOf(type), width * 1.5f);
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
            }

            DrawLegend(g);
        }

        /// <summary>
        /// En constraint ritas om dess typ ska visas, om den gäller den markerade Verleten, eller om
        /// den gäller den yttre Verleten medan constraints läggs till mot den, så att man ser vilka
        /// Verlets som redan är klickade.
        /// </summary>
        private bool IsVisible(SceneConstraint constraint) =>
            VisibleConstraintTypes.Contains(constraint.Type) ||
            IsSelectedVerlet(constraint.A) || IsSelectedVerlet(constraint.B) ||
            (_pendingFirst != null && constraint.Type == _pendingConstraint && constraint.Involves(_pendingFirst.Id));

        /// <summary>Ett kors i mitten visar att Verleten är fast.</summary>
        private void DrawPin(Graphics g, PointF c, Color color)
        {
            float s = 2.5f * LineWidth;
            using var pen = new Pen(color, LineWidth);
            g.DrawLine(pen, c.X - s, c.Y - s, c.X + s, c.Y + s);
            g.DrawLine(pen, c.X - s, c.Y + s, c.X + s, c.Y - s);
        }

        /// <summary>Streckning per typ, så att typerna går att skilja åt även utan att se färgerna.</summary>
        private static DashStyle DashOf(SceneConstraintType type) => type switch
        {
            SceneConstraintType.Distance => DashStyle.Solid,
            SceneConstraintType.Inside => DashStyle.Dash,
            _ => DashStyle.Dot
        };

        /// <summary>Linjebredd: 2 pixlar vid 100 % skalning, och mer vid högre DPI.</summary>
        private float LineWidth => 2f * DeviceDpi / 96f;

        private void DrawGrid(Graphics g)
        {
            int range = (int)MathF.Ceiling(_halfExtent * MathF.Max(ClientSize.Width, ClientSize.Height) / MathF.Min(ClientSize.Width, ClientSize.Height));
            int step = range > 60 ? 10 : 1; // tätare än så blir rutnätet bara grått
            using var gridPen = new Pen(Color.FromArgb(38, 38, 52), 1f);
            using var axisPen = new Pen(Color.FromArgb(75, 75, 100), 1.5f);

            for (int i = -range / step * step; i <= range; i += step)
            {
                var pen = i == 0 ? axisPen : gridPen;
                g.DrawLine(pen, ToScreen(new Vector2(i, -range)), ToScreen(new Vector2(i, range)));
                g.DrawLine(pen, ToScreen(new Vector2(-range, i)), ToScreen(new Vector2(range, i)));
            }

            string axes = _view == EditorView.Top
                ? $"Ovanifrån   x →   z ↓   (rutor om {step} m)"
                : $"Från sidan   x →   y ↑   (rutor om {step} m, gravitation nedåt)";
            using var brush = new SolidBrush(Color.FromArgb(150, 150, 175));
            g.DrawString(axes, Font, brush, 8f, 8f);
        }

        /// <summary>Förklaring av constrainttypernas färger, i vänstra hörnet under axeltexten.</summary>
        private void DrawLegend(Graphics g)
        {
            float lineHeight = Font.GetHeight(g) * 1.3f;
            float y = 8f + lineHeight * 1.5f;
            using var textBrush = new SolidBrush(Color.FromArgb(150, 150, 175));
            foreach (var type in Enum.GetValues<SceneConstraintType>())
            {
                float mid = y + lineHeight / 2f;
                using var pen = new Pen(ConstraintStyle.ColorOf(type), LineWidth) { DashStyle = DashOf(type) };
                g.DrawLine(pen, 10f, mid, 10f + lineHeight * 2f, mid);
                string hidden = VisibleConstraintTypes.Contains(type) ? "" : " (dold)";
                g.DrawString(NameOf(type) + hidden, Font, textBrush, 16f + lineHeight * 2f, y);
                y += lineHeight;
            }
        }

        private static Color Darken(Color c) => Color.FromArgb(c.A, c.R / 2, c.G / 2, c.B / 2);

        private static Color Lighten(Color c, float f) =>
            Color.FromArgb(255, (int)(c.R + (255 - c.R) * f), (int)(c.G + (255 - c.G) * f), (int)(c.B + (255 - c.B) * f));

        private static bool IsLight(Color c) => c.R * 0.3f + c.G * 0.59f + c.B * 0.11f > 150f;

        // ---- Träff ----

        /// <summary>
        /// Verleten under muspekaren för att välja en Verlet till en constraint, eller för att ta den
        /// dolda koordinaten: en fylld Verlet som pekaren är på, annars den minsta behållaren pekaren är inuti.
        /// </summary>
        private SceneVerlet? VerletAt(Point screen)
        {
            if (_scene == null) return null;
            var containers = _scene.ContainerIds();
            return SolidAt(screen, containers)
                ?? _scene.Verlets
                    .Where(v => containers.Contains(v.Id) && Distance(ToScreen(v), screen) <= ScreenRadius(v))
                    .OrderBy(v => v.Radius)
                    .FirstOrDefault();
        }

        private SceneVerlet? SolidAt(Point screen, HashSet<int> containers)
        {
            foreach (var v in _scene!.Verlets.Where(v => !containers.Contains(v.Id)).OrderByDescending(v => NearDepth(v.Position)))
                if (Distance(ToScreen(v), screen) <= ScreenRadius(v))
                    return v;
            return null;
        }

        /// <summary>
        /// Det som ett klick markerar. Först ringen runt den inre Verleten för en synlig constraint inuti,
        /// sedan synliga constraint-streck, även där de går över Verlets, så att en constraint mellan två
        /// Verlets som nuddar varandra går att markera. Nära ändarna, alltså nära Verletens mitt, går
        /// Verleten före, så att den fortfarande går att markera och dra. Sedan fyllda Verlets, sist
        /// behållarnas kant eller mitt, så att ett klick på en tom plats inuti en behållare inte markerar den.
        /// </summary>
        private object? HitTest(Point screen)
        {
            if (_scene == null) return null;
            var containers = _scene.ContainerIds();
            var byId = _scene.Verlets.ToDictionary(v => v.Id);
            float tolerance = MathF.Max(HandlePixels * 0.75f, LineWidth * 2f);
            var visible = _scene.Constraints.Where(c => IsSelectedConstraint(c) || IsVisible(c)).Reverse().ToList();

            foreach (var c in visible.Where(c => c.Type == SceneConstraintType.Inside))
                if (byId.TryGetValue(c.A, out var inner) &&
                    MathF.Abs(Distance(ToScreen(inner), screen) - (ScreenRadius(inner) + 2f * LineWidth)) <= tolerance)
                    return c;

            // Linjen för inuti ritas bara när constrainten eller någon av dess Verlets är markerad.
            foreach (var c in visible.Where(c => c.Type != SceneConstraintType.Inside || IsSelectedConstraint(c)
                                                 || IsSelectedVerlet(c.A) || IsSelectedVerlet(c.B)))
            {
                if (!byId.TryGetValue(c.A, out var va) || !byId.TryGetValue(c.B, out var vb)) continue;
                PointF a = ToScreen(va), b = ToScreen(vb);
                if (DistanceToSegment(screen, a, b) > tolerance) continue;
                if (Distance(a, screen) <= EndZone(va, tolerance) || Distance(b, screen) <= EndZone(vb, tolerance)) continue;
                return c;
            }

            if (SolidAt(screen, containers) is { } solid) return solid;

            foreach (var v in _scene.Verlets.Where(v => containers.Contains(v.Id)).OrderBy(v => v.Radius))
            {
                float d = Distance(ToScreen(v), screen);
                if (d <= HandlePixels || MathF.Abs(d - ScreenRadius(v)) <= HandlePixels) return v;
            }
            return null;
        }

        /// <summary>Området runt en Verlets mitt där ett klick på ett constraint-streck tar Verleten i stället.</summary>
        private float EndZone(SceneVerlet verlet, float tolerance) => MathF.Max(2f * tolerance, ScreenRadius(verlet) * 0.4f);

        private static float Distance(PointF a, Point b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        private static float DistanceToSegment(Point p, PointF a, PointF b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float lengthSquared = dx * dx + dy * dy;
            float t = lengthSquared > 0f ? Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lengthSquared, 0f, 1f) : 0f;
            return Distance(new PointF(a.X + t * dx, a.Y + t * dy), p);
        }

        // ---- Lägga till och ta bort ----

        /// <summary>Börjar lägga till en Verlet: nästa klick placerar den. Esc avbryter.</summary>
        public void BeginAddVerlet()
        {
            if (_scene == null) return;
            CancelPending();
            _placingVerlet = true;
            StatusMessage = "Add Verlet: klicka där den nya Verleten ska ligga. Esc avbryter.";
            Focus();
            Cursor = Cursors.Cross;
        }

        /// <summary>Börjar lägga till en constraint: användaren klickar sedan på två Verlets. Esc avbryter.</summary>
        public void BeginAddConstraint(SceneConstraintType type)
        {
            if (_scene == null) return;
            CancelPending();
            if (_scene.Verlets.Count < 2)
            {
                StatusMessage = "Det behövs minst två Verlets för en constraint.";
                return;
            }

            // Fast avstånd med minst två markerade Verlets: en constraint mellan varje par, direkt.
            if (type == SceneConstraintType.Distance && _selectedVerlets.Count >= 2)
            {
                AddDistanceBetweenSelected();
                return;
            }

            _pendingConstraint = type;
            _pendingAdded = 0;
            StatusMessage = type == SceneConstraintType.Distance
                ? "Add constraint fast avstånd: klicka på första Verleten. Esc avbryter."
                : $"Add constraint {NameOf(type)}: klicka först på den yttre Verleten, t.ex. skålen. Esc avbryter.";
            Focus();
            Invalidate();
        }

        /// <summary>
        /// Lägger till en constraint för fast avstånd mellan varje par av markerade Verlets, med det
        /// avstånd de har nu. Par som redan har en sådan hoppas över. Markeringen behålls, så att de
        /// nya röda strecken syns även om fast avstånd är dolt under Visa constraints.
        /// </summary>
        private void AddDistanceBetweenSelected()
        {
            if (_scene == null) return;
            var verlets = _selectedVerlets.ToList();
            int added = 0, skipped = 0;
            for (int i = 0; i < verlets.Count; i++)
                for (int j = i + 1; j < verlets.Count; j++)
                {
                    SceneVerlet a = verlets[i], b = verlets[j];
                    if (_scene.Constraints.Any(c => c.Type == SceneConstraintType.Distance && c.Connects(a.Id, b.Id)))
                    {
                        skipped++;
                        continue;
                    }
                    _scene.Constraints.Add(new SceneConstraint
                    {
                        Type = SceneConstraintType.Distance,
                        A = a.Id,
                        B = b.Id,
                        Distance = MathF.Max(0.01f, Vector3.Distance(a.Position, b.Position))
                    });
                    added++;
                }

            StatusMessage = $"{added} constraints fast avstånd lades till mellan de {verlets.Count} markerade Verlets."
                + (skipped > 0 ? $" {skipped} par hade redan en och hoppades över." : "");
            if (added > 0) SceneChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        /// <summary>
        /// Avslutar ett pågående tillägg av en Verlet eller en constraint. För inuti och utanför
        /// behålls de constraints som redan lagts till, och statusraden säger hur många det blev.
        /// </summary>
        public void CancelPending()
        {
            if (!_placingVerlet && _pendingConstraint == null) return;
            string summary = _pendingConstraint is { } type && _pendingFirst != null && _pendingAdded > 0
                ? $"{_pendingAdded} constraints {NameOf(type)} lades till mot Verlet {_pendingFirst.Id}."
                : "";
            _placingVerlet = false;
            _pendingConstraint = null;
            _pendingFirst = null;
            _pendingAdded = 0;
            StatusMessage = summary;
            Invalidate();
        }

        /// <summary>Placerar en ny Verlet vid klicket och markerar den.</summary>
        private void PlaceVerlet(Point screen)
        {
            if (_scene == null) return;
            // Den dolda koordinaten tas från Verleten man klickar på eller inuti, t.ex. skålen,
            // annars från den markerade Verleten, annars 0.
            var reference = VerletAt(screen) ?? _selected as SceneVerlet;
            var hidden = reference?.Position ?? Vector3.Zero;

            var verlet = NewVerletFactory?.Invoke() ?? new SceneVerlet();
            verlet.Id = _scene.NextId();
            verlet.Position = WithPlane(hidden, ToPlane(screen));
            _scene.Verlets.Add(verlet);

            _placingVerlet = false;
            StatusMessage = $"Verlet {verlet.Id} tillagd. Lägg till constraints med Constraint > Add.";
            Selected = verlet;
            GrowToFit();
            SceneChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        /// <summary>
        /// Hanterar ett klick på en Verlet medan en constraint läggs till. Fast avstånd gäller två
        /// Verlets och är klar efter det andra klicket. För inuti och utanför är den första Verleten
        /// den yttre, t.ex. skålen, och varje Verlet som klickas sedan får en egen constraint mot
        /// den, tills användaren avslutar med Esc eller Enter.
        /// </summary>
        private void PickForConstraint(SceneVerlet verlet, SceneConstraintType type)
        {
            if (_scene == null) return;
            if (_pendingFirst == null)
            {
                _pendingFirst = verlet;
                StatusMessage = type == SceneConstraintType.Distance
                    ? $"Verlet {verlet.Id} vald: klicka på den andra Verleten. Esc avbryter."
                    : $"Verlet {verlet.Id} är den yttre: klicka på varje Verlet som ska vara {NameOf(type)} den. Esc eller Enter avslutar.";
                Invalidate();
                return;
            }

            var outer = _pendingFirst;
            if (ReferenceEquals(outer, verlet))
            {
                StatusMessage = $"Verlet {verlet.Id} är redan vald som {(type == SceneConstraintType.Distance ? "första" : "den yttre")}. Klicka på en annan Verlet, eller Esc.";
                return;
            }

            var between = _scene.Constraints.Where(c => c.Connects(outer.Id, verlet.Id)).ToList();
            string? problem =
                between.Any(c => c.Type == type)
                    ? $"Verlet {verlet.Id} har redan en constraint {NameOf(type)} mot Verlet {outer.Id}."
                : type == SceneConstraintType.Outside && between.Any(c => c.Type == SceneConstraintType.Inside)
                    ? $"Verlet {verlet.Id} och {outer.Id} har en constraint inuti och kan inte samtidigt vara utanför varandra."
                : type == SceneConstraintType.Inside && verlet.Radius >= outer.Radius
                    ? $"Verlet {verlet.Id} (radie {verlet.Radius:F2} m) får inte plats inuti Verlet {outer.Id} (radie {outer.Radius:F2} m)."
                : null;
            if (problem != null)
            {
                StatusMessage = type == SceneConstraintType.Distance
                    ? $"{problem} Välj en annan Verlet, eller Esc."
                    : $"{problem} Klicka på nästa Verlet, eller Esc/Enter för att avsluta.";
                return;
            }

            string replaced = "";
            if (type == SceneConstraintType.Inside)
            {
                // Inuti och utanför kan inte gälla samtidigt: inuti ersätter utanför.
                int removed = _scene.Constraints.RemoveAll(c => c.Type == SceneConstraintType.Outside && c.Connects(outer.Id, verlet.Id));
                if (removed > 0) replaced = " Constrainten utanför mellan dem togs bort.";
            }

            var constraint = type switch
            {
                // Fast avstånd: avståndet de har nu.
                SceneConstraintType.Distance => new SceneConstraint
                {
                    Type = type, A = outer.Id, B = verlet.Id,
                    Distance = MathF.Max(0.01f, Vector3.Distance(outer.Position, verlet.Position))
                },
                // Inuti: A ska vara inuti B, så den klickade är A och den yttre B.
                _ => new SceneConstraint { Type = type, A = verlet.Id, B = outer.Id }
            };
            _scene.Constraints.Add(constraint);
            SceneChanged?.Invoke(this, EventArgs.Empty);

            if (type == SceneConstraintType.Distance)
            {
                _pendingConstraint = null;
                _pendingFirst = null;
                StatusMessage = $"Constraint fast avstånd tillagd mellan Verlet {outer.Id} och {verlet.Id}.";
                Selected = constraint;
            }
            else
            {
                // Fortsätt: nästa klick lägger till ännu en constraint mot samma yttre Verlet.
                _pendingAdded++;
                StatusMessage = $"Verlet {verlet.Id} är nu {NameOf(type)} Verlet {outer.Id} ({_pendingAdded} tillagda).{replaced} Klicka på nästa, eller Esc/Enter för att avsluta.";
            }
            Invalidate();
        }

        /// <summary>
        /// Tar bort det markerade: de markerade constraints, och de markerade Verlets tillsammans med
        /// alla constraints de ingår i. Med <paramref name="verlets"/> eller <paramref name="constraints"/>
        /// false tas bara den andra sorten bort, som Verlet > Remove och Constraint > Remove gör.
        /// </summary>
        public void DeleteSelected(bool verlets = true, bool constraints = true)
        {
            if (_scene == null) return;
            var removeVerlets = verlets ? _selectedVerlets.ToList() : [];
            int removedConstraints = constraints ? _scene.Constraints.RemoveAll(IsSelectedConstraint) : 0;
            if (removeVerlets.Count == 0 && removedConstraints == 0) return;

            var ids = removeVerlets.Select(v => v.Id).ToHashSet();
            removedConstraints += _scene.Constraints.RemoveAll(c => ids.Contains(c.A) || ids.Contains(c.B));
            _scene.Verlets.RemoveAll(v => ids.Contains(v.Id));

            StatusMessage = removeVerlets.Count switch
            {
                0 => $"{removedConstraints} constraints togs bort.",
                1 => $"Verlet {removeVerlets[0].Id} och {removedConstraints} constraints togs bort.",
                _ => $"{removeVerlets.Count} Verlets och {removedConstraints} constraints togs bort."
            };

            // Det som inte togs bort är fortfarande markerat.
            var keepVerlets = _selectedVerlets.Where(v => !ids.Contains(v.Id)).ToList();
            var remaining = new HashSet<SceneConstraint>(_scene.Constraints, ReferenceEqualityComparer.Instance);
            var keepConstraints = _selectedConstraints.Where(remaining.Contains).ToList();
            SetSelection(keepVerlets, keepConstraints, (object?)keepConstraints.LastOrDefault() ?? keepVerlets.LastOrDefault());
            SceneChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        /// <summary>
        /// Gör en kopia av varje markerad Verlet, med nytt id och samma egenskaper, förskjuten i vyns plan
        /// med den största radien bland dem, så att kopiorna syns bredvid originalen. Kopiorna får också
        /// originalens constraints: constraints mellan två markerade Verlets kopieras mellan kopiorna,
        /// och constraints mot en Verlet som inte är markerad kopieras mot samma Verlet, så att en kopia
        /// av en boll i skålen också hålls i skålen. En kopia av en Verlet med constraints för utanför får
        /// dessutom en constraint för utanför mot sitt original, så att de inte går igenom varandra.
        /// Kopiorna blir markerade, så att de kan dras på plats.
        /// </summary>
        public void DuplicateSelected()
        {
            if (_scene == null || _selectedVerlets.Count == 0) return;
            CancelPending();

            float shift = _selectedVerlets.Max(v => v.Radius);
            var copyOf = new Dictionary<int, SceneVerlet>();
            foreach (var original in _selectedVerlets)
            {
                var copy = original.CopyProperties();
                copy.Id = _scene.NextId();
                copy.Position = WithPlane(original.Position, PlaneOf(original.Position) + new Vector2(shift, shift));
                _scene.Verlets.Add(copy);
                copyOf[original.Id] = copy;
            }

            int copiedConstraints = 0;
            foreach (var c in _scene.Constraints.ToList())
            {
                bool a = copyOf.TryGetValue(c.A, out var copyA), b = copyOf.TryGetValue(c.B, out var copyB);
                if (!a && !b) continue;
                _scene.Constraints.Add(new SceneConstraint
                {
                    Type = c.Type,
                    A = a ? copyA!.Id : c.A,
                    B = b ? copyB!.Id : c.B,
                    Distance = c.Distance
                });
                copiedConstraints++;
            }
            foreach (var (originalId, copy) in copyOf)
                if (_scene.Constraints.Any(c => c.Type == SceneConstraintType.Outside && c.Involves(originalId) && !c.Involves(copy.Id)))
                {
                    _scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Outside, A = originalId, B = copy.Id });
                    copiedConstraints++;
                }

            var copies = copyOf.Values.ToList();
            SetSelection(copies, [], copies[^1]);
            StatusMessage = copies.Count == 1
                ? $"Verlet {copies[0].Id} är en kopia, med {copiedConstraints} constraints."
                : $"{copies.Count} Verlets kopierades, med {copiedConstraints} constraints.";
            GrowToFit();
            SceneChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        /// <summary>
        /// Verlet > Import: lägger till alla Verlets och constraints från <paramref name="imported"/> i den
        /// öppna scenen, utan att ta bort något som redan finns. De importerade Verlets får nya id efter
        /// scenens största, så att de inte krockar, och constraints följer med till de nya id:na.
        /// Positionerna behålls. De importerade Verlets blir markerade efteråt.
        /// </summary>
        public void ImportScene(Scene imported, string sourceName)
        {
            if (_scene == null) return;
            CancelPending();

            int nextId = _scene.NextId();
            var idMap = new Dictionary<int, int>();
            var copies = new List<SceneVerlet>();
            foreach (var v in imported.Verlets)
            {
                var copy = v.CopyProperties();
                copy.Id = nextId++;
                copy.Position = v.Position;
                idMap[v.Id] = copy.Id;
                copies.Add(copy);
            }
            var constraints = imported.Constraints
                .Select(c => new SceneConstraint { Type = c.Type, A = idMap[c.A], B = idMap[c.B], Distance = c.Distance })
                .ToList();

            _scene.Verlets.AddRange(copies);
            _scene.Constraints.AddRange(constraints);

            SetSelection(copies, [], copies.LastOrDefault());
            StatusMessage = $"{copies.Count} Verlets och {constraints.Count} constraints importerades från {sourceName}.";
            GrowToFit();
            SceneChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        /// <summary>Största antal varv för Iterate.</summary>
        public const int MaxIterations = 1000;

        /// <summary>Hur nära, i meter, en constraint måste vara uppfylld för att Iterate ska räkna den som uppfylld.</summary>
        public const float IterateTolerance = 0.0001f;

        /// <summary>
        /// Constraint > Iterate: flyttar Verlets upprepade gånger tills alla constraints är uppfyllda,
        /// eller tills <see cref="MaxIterations"/> varv är nådda. Varje varv löser alla constraints en
        /// gång, med samma constraint-klasser som simuleringen, men utan gravitation och utan rörelse
        /// mellan varven. Fasta Verlets flyttas inte, eftersom deras inversa massa är 0. Till sist skrivs
        /// de nya positionerna tillbaka till scenen och vyn ritas om.
        /// </summary>
        public void IterateConstraints()
        {
            if (_scene == null || _scene.Constraints.Count == 0) return;
            CancelPending();

            var built = SceneBuilder.Build(_scene);
            int rounds = 0;
            float worst = WorstError(built.Constraints, out _);
            while (worst > IterateTolerance && rounds < MaxIterations)
            {
                foreach (var c in built.Constraints) c.Solve();
                rounds++;
                worst = WorstError(built.Constraints, out _);
            }
            WorstError(built.Constraints, out var worstConstraint);

            // SceneBuilder bygger Verlets i samma ordning som scenen.
            int moved = 0;
            for (int i = 0; i < _scene.Verlets.Count; i++)
            {
                var target = _scene.Verlets[i];
                var position = built.Verlets[i].Position;
                if (target.Position == position) continue;
                target.Position = position;
                moved++;
            }

            if (worst <= IterateTolerance)
                StatusMessage = rounds == 0
                    ? "Iterate: alla constraints var redan uppfyllda."
                    : $"Iterate: alla constraints uppfyllda efter {rounds} varv. {moved} Verlets flyttades.";
            else
            {
                int index = worstConstraint != null ? built.Constraints.IndexOf(worstConstraint) : -1;
                var c = index >= 0 ? _scene.Constraints[index] : null;
                string which = c != null ? $" i constraint {NameOf(c.Type)} mellan Verlet {c.A} och {c.B}" : "";
                StatusMessage = $"Iterate: inte alla constraints uppfyllda efter {MaxIterations} varv; största fel {worst * 1000f:F1} mm{which}. {moved} Verlets flyttades.";
            }

            GrowToFit();
            if (moved > 0) SceneChanged?.Invoke(this, EventArgs.Empty);
            SelectionChanged?.Invoke(this, EventArgs.Empty); // så att positionerna i panelen och egenskapsfönstret följer med
            Invalidate();
            Update(); // rita om direkt
        }

        /// <summary>Det största felet i meter bland alla constraints, och vilken constraint det är.</summary>
        private static float WorstError(List<Constraint> constraints, out Constraint? worstConstraint)
        {
            float worst = 0f;
            worstConstraint = null;
            foreach (var c in constraints)
            {
                float d = Vector3.Distance(c.A.Position, c.B.Position);
                float error = c switch
                {
                    DistanceConstraint dc => MathF.Abs(d - dc.Distance),
                    InsideConstraint => MathF.Max(0f, d + c.A.Radius - c.B.Radius),
                    _ => MathF.Max(0f, c.A.Radius + c.B.Radius - d)
                };
                if (error > worst)
                {
                    worst = error;
                    worstConstraint = c;
                }
            }
            return worst;
        }

        /// <summary>Anropas av panelen när något ändrats utanför vyn, t.ex. en position.</summary>
        public void OnEdited()
        {
            GrowToFit();
            Invalidate();
        }

        // ---- Mus och tangentbord ----

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus(); // så att Delete och Esc når kontrollen
            if (e.Button != MouseButtons.Left || _scene == null) return;

            if (_placingVerlet)
            {
                PlaceVerlet(e.Location);
                return;
            }

            // Medan en constraint läggs till väljer klicken Verlets och gör inget annat.
            if (_pendingConstraint is { } pending)
            {
                if (VerletAt(e.Location) is { } picked) PickForConstraint(picked, pending);
                return;
            }

            var hit = HitTest(e.Location);
            _drag = null;
            _dragMoved = false;

            if ((ModifierKeys & Keys.Control) != 0)
            {
                // Ctrl-klick lägger till en Verlet eller en constraint i markeringen, eller tar bort den om
                // den redan är markerad. En tom plats ändrar inte markeringen.
                if (hit is SceneVerlet or SceneConstraint) ToggleSelected(hit);
                return;
            }

            // Ett klick på en Verlet som redan är markerad behåller hela markeringen, så att alla kan dras.
            if (!(hit is SceneVerlet clicked && _selectedVerlets.Contains(clicked)))
                Selected = hit;
            else if (!ReferenceEquals(_selected, clicked))
                SetSelection(_selectedVerlets.ToList(), _selectedConstraints.ToList(), clicked);

            // Constraints kan inte dras, de följer med sina Verlets.
            if (hit is SceneVerlet)
            {
                var plane = ToPlane(e.Location);
                _drag = _selectedVerlets.Select(v => (v, PlaneOf(v.Position) - plane)).ToList();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_placingVerlet) Cursor = Cursors.Cross;
            else if (_pendingConstraint != null) Cursor = VerletAt(e.Location) != null ? Cursors.Hand : Cursors.No;
            else if (_drag == null)
                Cursor = HitTest(e.Location) switch
                {
                    SceneVerlet => Cursors.SizeAll,
                    SceneConstraint => Cursors.Hand,
                    _ => Cursors.Default
                };

            if (_drag == null || (e.Button & MouseButtons.Left) == 0) return;
            var plane = ToPlane(e.Location);
            foreach (var (verlet, offset) in _drag)
                verlet.Position = WithPlane(verlet.Position, plane + offset);
            _dragMoved = true;
            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty); // så att koordinaterna i panelen följer med
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            if (_drag != null && _dragMoved)
            {
                GrowToFit();
                SceneChanged?.Invoke(this, EventArgs.Empty);
                Invalidate();
            }
            _drag = null;
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData == Keys.Escape || keyData == Keys.Enter || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Delete)
            {
                DeleteSelected();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape || (e.KeyCode == Keys.Enter && _pendingConstraint != null))
            {
                CancelPending();
                e.Handled = true;
            }
            // Ctrl+A och Ctrl+Skift+A hanteras här och inte som kortkommandon i menyn, så att
            // Ctrl+A fortsätter markera text i panelens fält och i egenskapsfönstret.
            else if (e.KeyCode == Keys.A && e.Control)
            {
                if (e.Shift) SelectAllConstraints();
                else SelectAllVerlets();
                e.Handled = true;
            }
        }
    }
}

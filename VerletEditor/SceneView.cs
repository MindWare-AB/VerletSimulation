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
                ResetCompositePositions();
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
            set { _view = value; FitToScene(resetZoom: false); }
        }
        private EditorView _view = EditorView.Side;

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

        // ---- Sammansatta Verlets ----
        //
        // En sammansatt Verlet är en vanlig Verlet, en ring, som andra Verlets pekar på med Parent.
        // I editorn beter den sig som en enda Verlet: den markeras, Ctrl-klickas och dras som en
        // vanlig Verlet, och dess inre Verlets och constraints följer med men kan inte markeras.

        /// <summary>Id för alla sammansatta Verlets: de som någon annan Verlet pekar på med Parent.</summary>
        private HashSet<int> CompositeIds() =>
            _scene == null ? [] : _scene.Verlets.Where(v => v.Parent != null).Select(v => v.Parent!.Value).ToHashSet();

        /// <summary>Id för alla inre Verlets, på alla nivåer: de som ingår i en sammansatt Verlet.</summary>
        private HashSet<int> InnerIds() =>
            _scene == null ? [] : _scene.Verlets.Where(v => v.Parent != null).Select(v => v.Id).ToHashSet();

        /// <summary>En constraint mellan inre Verlets, eller mellan en inre och något annat, kan inte markeras.</summary>
        private static bool IsInternal(SceneConstraint c, HashSet<int> inner) =>
            inner.Contains(c.A) || inner.Contains(c.B) || (c.Joint is int joint && inner.Contains(joint));

        /// <summary>Alla Verlets inuti de givna, på alla nivåer, men inte de givna själva.</summary>
        private List<SceneVerlet> DescendantsOf(IEnumerable<SceneVerlet> verlets)
        {
            var result = new List<SceneVerlet>();
            if (_scene == null) return result;
            var children = _scene.Verlets.Where(v => v.Parent != null).ToLookup(v => v.Parent!.Value);
            var queue = new Queue<int>(verlets.Select(v => v.Id));
            var seen = new HashSet<int>(queue);
            while (queue.Count > 0)
                foreach (var child in children[queue.Dequeue()])
                    if (seen.Add(child.Id))
                    {
                        result.Add(child);
                        queue.Enqueue(child.Id);
                    }
            return result;
        }

        private List<SceneVerlet> WithDescendants(IEnumerable<SceneVerlet> verlets)
        {
            var list = verlets.ToList();
            list.AddRange(DescendantsOf(list));
            return list;
        }

        /// <summary>Var varje sammansatt Verlet låg senast, så att dess inre kan flyttas lika mycket när den flyttas.</summary>
        private readonly Dictionary<SceneVerlet, Vector3> _compositePositions = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// Flyttar de inre Verlets i varje sammansatt Verlet som har flyttats sedan förra gången, lika
        /// mycket som den. Anropas efter att något flyttats: när den dras, eller ändras i panelen eller
        /// i egenskapsfönstret.
        /// </summary>
        private void SyncComposites()
        {
            if (_scene == null) return;
            var composites = CompositeIds();
            foreach (var composite in _scene.Verlets.Where(v => composites.Contains(v.Id)).ToList())
            {
                if (!_compositePositions.TryGetValue(composite, out var old))
                {
                    _compositePositions[composite] = composite.Position;
                    continue;
                }
                var delta = composite.Position - old;
                if (delta == Vector3.Zero) continue;
                foreach (var inner in DescendantsOf([composite]))
                {
                    inner.Position += delta;
                    // En sammansatt Verlet inuti har flyttats med, och ska inte flytta sina inre en gång till.
                    if (_compositePositions.TryGetValue(inner, out var innerOld)) _compositePositions[inner] = innerOld + delta;
                }
                _compositePositions[composite] = composite.Position;
            }
        }

        /// <summary>Glömmer var de sammansatta Verlets låg, när alla positioner ändrats på en gång, t.ex. av Iterate.</summary>
        private void ResetCompositePositions()
        {
            _compositePositions.Clear();
            SyncComposites();
        }

        /// <summary>Avmarkerar alla Verlets. Markerade constraints förblir markerade.</summary>
        public void DeselectAllVerlets()
        {
            CancelPending();
            var constraints = _selectedConstraints.ToList();
            SetSelection([], constraints, constraints.LastOrDefault());
        }

        /// <summary>Avmarkerar alla constraints. Markerade Verlets förblir markerade.</summary>
        public void DeselectAllConstraints()
        {
            CancelPending();
            var verlets = _selectedVerlets.ToList();
            SetSelection(verlets, [], verlets.LastOrDefault());
        }

        /// <summary>Markerar alla Verlets i scenen.</summary>
        public void SelectAllVerlets()
        {
            if (_scene == null) return;
            CancelPending();
            // De inre i en sammansatt Verlet markeras inte, bara den sammansatta.
            var verlets = _scene.Verlets.Where(v => v.Parent == null).ToList();
            SetSelection(verlets, [], verlets.LastOrDefault());
            StatusMessage = $"{verlets.Count} Verlets markerade.";
        }

        /// <summary>Markerar alla constraints i scenen. Markerade constraints ritas även om deras typ är dold.</summary>
        public void SelectAllConstraints()
        {
            if (_scene == null) return;
            CancelPending();
            var inner = InnerIds();
            var constraints = _scene.Constraints.Where(c => !IsInternal(c, inner)).ToList();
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
        private SceneVerlet? _pendingJoint;   // för vinkel: ledpunkten, den andra som klickades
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
            SceneConstraintType.Angle => "vinkel",
            _ => "utanför"
        };

        // ---- Koordinater ----

        /// <summary>Pixlar per meter: så att scenen ryms vid zoom 1, gånger zoomen.</summary>
        private float PixelsPerMeter => MathF.Max(1, MathF.Min(ClientSize.Width, ClientSize.Height)) / 2f / _halfExtent * _zoom;

        /// <summary>Minsta och största zoom, som faktor mot den som visar hela scenen.</summary>
        public const float MinZoom = 1f / 16f, MaxZoom = 16f;

        /// <summary>Zoomen: 1 visar hela scenen, större förstorar och mindre förminskar. Vyns mitt ligger kvar.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float Zoom
        {
            get => _zoom;
            set
            {
                float zoom = Math.Clamp(value, MinZoom, MaxZoom);
                if (zoom == _zoom) return;
                _zoom = zoom;
                Invalidate();
                ViewChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        private float _zoom = 1f;

        /// <summary>
        /// Vyns mitt i meter, med x åt höger och y nedåt på skärmen: (x, z) ovanifrån och (x, −y) från sidan.
        /// Rullningslisterna flyttar den; inga Verlets flyttas.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Vector2 ViewCenter
        {
            get => _center;
            set
            {
                if (value == _center) return;
                _center = value;
                Invalidate();
                ViewChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        private Vector2 _center;

        /// <summary>Hur stor del av scenen som syns, i meter, på bredden och höjden.</summary>
        [Browsable(false)]
        public SizeF VisibleSize => new(ClientSize.Width / PixelsPerMeter, ClientSize.Height / PixelsPerMeter);

        /// <summary>Scenens utsträckning i meter åt varje håll från origo, minst 5 m. Rullningslisterna går så långt.</summary>
        [Browsable(false)]
        public float ContentExtent { get; private set; } = 5f;

        /// <summary>Vyn har panorerats eller zoomats, eller scenens utsträckning har ändrats.</summary>
        public event EventHandler? ViewChanged;

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ViewChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>De två koordinater som syns i vyn: (x, z) ovanifrån och (x, y) från sidan.</summary>
        private Vector2 PlaneOf(Vector3 p) => _view == EditorView.Top ? new(p.X, p.Z) : new(p.X, p.Y);

        /// <summary>Byter ut de två synliga koordinaterna och behåller den dolda.</summary>
        private Vector3 WithPlane(Vector3 p, Vector2 plane) =>
            _view == EditorView.Top ? new(plane.X, p.Y, plane.Y) : new(plane.X, plane.Y, p.Z);

        /// <summary>z nedåt ovanifrån, y uppåt från sidan.</summary>
        private float Sign => _view == EditorView.Top ? 1f : -1f;

        private PointF ToScreen(Vector2 plane)
        {
            float s = PixelsPerMeter;
            return new PointF(ClientSize.Width / 2f + (plane.X - _center.X) * s,
                              ClientSize.Height / 2f + (Sign * plane.Y - _center.Y) * s);
        }

        private PointF ToScreen(SceneVerlet verlet) => ToScreen(PlaneOf(verlet.Position));

        private float ScreenRadius(SceneVerlet verlet) => MathF.Max(2f, verlet.Radius * PixelsPerMeter);

        private Vector2 ToPlane(Point screen) => ToPlane((PointF)screen);

        private Vector2 ToPlane(PointF screen)
        {
            float s = PixelsPerMeter;
            return new Vector2((screen.X - ClientSize.Width / 2f) / s + _center.X,
                               Sign * ((screen.Y - ClientSize.Height / 2f) / s + _center.Y));
        }

        /// <summary>Den dolda koordinaten sorterar Verlets så att de närmaste ritas sist.</summary>
        private float NearDepth(Vector3 p) => _view == EditorView.Top ? p.Y : p.Z;

        /// <summary>Den dolda koordinaten: y ovanifrån, z från sidan.</summary>
        private float HiddenOf(Vector3 p) => _view == EditorView.Top ? p.Y : p.Z;

        /// <summary>
        /// Ställer in skalan så att hela scenen syns vid zoom 1, minst 5 m åt varje håll, och lägger vyns mitt
        /// i origo. Med <paramref name="resetZoom"/> blir zoomen 1 igen, som när en scen öppnas.
        /// </summary>
        public void FitToScene(bool resetZoom = true)
        {
            GrowToFit();
            _halfExtent = ContentExtent;
            _center = Vector2.Zero;
            if (resetZoom) _zoom = 1f;
            Invalidate();
            ViewChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Räknar om hur långt scenen sträcker sig, så att rullningslisterna når allt, även det som flyttats
        /// utanför det som syns. Skalan ändras inte; det gör bara zoomen.
        /// </summary>
        private void GrowToFit()
        {
            float extent = 5f;
            if (_scene != null)
                foreach (var v in _scene.Verlets)
                {
                    var p = PlaneOf(v.Position);
                    extent = MathF.Max(extent, (MathF.Max(MathF.Abs(p.X), MathF.Abs(p.Y)) + v.Radius) * 1.15f);
                }
            if (extent == ContentExtent) return;
            ContentExtent = extent;
            ViewChanged?.Invoke(this, EventArgs.Empty);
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

            var composites = CompositeIds();
            var inner = InnerIds();
            var containers = _scene.ContainerIds();
            containers.ExceptWith(composites); // en sammansatt Verlet ritas som en ring, inte som en behållare
            float width = LineWidth;

            // Först det som inte ingår i en sammansatt Verlet, sedan de inre, så att det en sammansatt
            // Verlet innehåller syns ovanpå det som ligger bakom den. Sist ringarna runt de sammansatta.
            DrawVerlets(g, _scene.Verlets.Where(v => !inner.Contains(v.Id) && !composites.Contains(v.Id)), containers, width);
            DrawVerlets(g, _scene.Verlets.Where(v => inner.Contains(v.Id) && !composites.Contains(v.Id)), containers, width);
            foreach (var v in _scene.Verlets.Where(v => composites.Contains(v.Id)).OrderByDescending(v => v.Radius))
            {
                var c = ToScreen(v);
                float r = ScreenRadius(v);
                using var fill = new SolidBrush(Color.FromArgb(22, v.Color));
                using var pen = new Pen(v.Color, width * 1.5f);
                if (!v.Transparent) g.FillEllipse(fill, c.X - r, c.Y - r, 2 * r, 2 * r);
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
                if (v.Heavy) DrawPin(g, c, v.Color);
            }

            // Scenens egen Verlet: den minsta ringen runt Verlets på översta nivån, uträknad på nytt varje
            // gång, så att den följer när de flyttas, läggs till, tas bort eller ändrar radie. Den sparas
            // i filen och blir den sammansatta Verleten när scenen importeras, men kan inte markeras här.
            var top = _scene.Verlets.Where(v => v.Parent == null).ToList();
            if (top.Count > 0)
            {
                var (rootCenter, rootRadius) = SceneRoot.Enclosing(top);
                var c = ToScreen(PlaneOf(rootCenter));
                float r = MathF.Max(2f, rootRadius * PixelsPerMeter);
                using var pen = new Pen(Color.FromArgb(150, CompositeColor), width);
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
            }

            // Constraints ritas ovanpå, alla som ett heldraget streck mellan mittpunkterna i typens färg.
            // Inuti går från den inre Verletens mitt till den yttres mitt, utan ring. De constraints som
            // hör till en markerad Verlet framhävs, oavsett typ: för en sammansatt Verlet även de som
            // gäller dess inre Verlets.
            var byId = _scene.Verlets.ToDictionary(v => v.Id);
            var related = RelatedIds();
            // De framhävda ritas sist, så att de ligger ovanpå de andra.
            bool Related(SceneConstraint c) => related.Contains(c.A) || related.Contains(c.B) || (c.Joint is int j && related.Contains(j));
            foreach (var constraint in _scene.Constraints.OrderBy(Related))
            {
                bool selected = IsSelectedConstraint(constraint);
                bool highlighted = Related(constraint);
                if (!selected && !highlighted && !IsVisible(constraint)) continue;
                if (!byId.TryGetValue(constraint.A, out var va) || !byId.TryGetValue(constraint.B, out var vb)) continue;
                // Vinkel: en liten båge vid ledpunkten, mellan riktningarna mot ändpunkterna.
                if (constraint.Type == SceneConstraintType.Angle)
                {
                    if (ArcOf(constraint, byId) is not { } arc) continue;
                    void DrawArc(Pen p) => g.DrawArc(p, arc.Center.X - arc.Radius, arc.Center.Y - arc.Radius, 2 * arc.Radius, 2 * arc.Radius, arc.Start, arc.Sweep);
                    if (highlighted)
                    {
                        using var glow = new Pen(Color.FromArgb(150, 255, 255, 255), width * 3.5f);
                        DrawArc(glow);
                    }
                    if (selected)
                    {
                        using var halo = new Pen(Color.Gold, width * (ReferenceEquals(constraint, _selected) ? 3f : 2.5f));
                        DrawArc(halo);
                    }
                    using var arcPen = new Pen(ColorOf(constraint.Type), highlighted ? width * 1.6f : width);
                    DrawArc(arcPen);
                    continue;
                }
                // Att de inre ligger inuti sin egen sammansatta Verlet syns redan på dess ring, utom när
                // den sammansatta är markerad och alla dess constraints framhävs.
                if (constraint.Type == SceneConstraintType.Inside && va.Parent == vb.Id && !highlighted) continue;
                var a = ToScreen(va);
                var b = ToScreen(vb);
                if (highlighted)
                {
                    using var glow = new Pen(Color.FromArgb(150, 255, 255, 255), width * 3.5f);
                    g.DrawLine(glow, a, b);
                }
                if (selected)
                {
                    // Den constraint som egenskapsfönstret visar får en bredare guldkant än övriga markerade.
                    using var halo = new Pen(Color.Gold, width * (ReferenceEquals(constraint, _selected) ? 3f : 2.5f));
                    g.DrawLine(halo, a, b);
                }
                using var pen = new Pen(ColorOf(constraint.Type), highlighted ? width * 1.6f : width);
                g.DrawLine(pen, a, b);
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
                using var pen = new Pen(ColorOf(type), width * 1.5f);
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
            }
            // Ledpunkten för en vinkel som håller på att läggas till får en dubbel ring.
            if (_pendingJoint != null && _pendingConstraint is { } angleType)
            {
                var c = ToScreen(_pendingJoint);
                using var pen = new Pen(ColorOf(angleType), width * 1.5f);
                foreach (float extra in new[] { 2f, 4f })
                {
                    float r = ScreenRadius(_pendingJoint) + extra * width;
                    g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
                }
            }
        }

        /// <summary>Var en vinkel ritas i vyn: en båge kring ledpunkten, i grader medurs som Graphics.DrawArc.</summary>
        private readonly record struct Arc(PointF Center, float Radius, float Start, float Sweep);

        /// <summary>
        /// Bågen för en vinkel: kring ledpunkten, från riktningen mot A till riktningen mot B den kortaste
        /// vägen, med en radie strax utanför ledpunkten och högst en bit in på de kortaste av strecken. Null
        /// om en Verlet saknas, eller om en ändpunkt ligger på ledpunkten i vyn.
        /// </summary>
        private Arc? ArcOf(SceneConstraint c, Dictionary<int, SceneVerlet> byId)
        {
            if (c.Joint is not int jointId || !byId.TryGetValue(jointId, out var joint) ||
                !byId.TryGetValue(c.A, out var va) || !byId.TryGetValue(c.B, out var vb)) return null;
            PointF j = ToScreen(joint), a = ToScreen(va), b = ToScreen(vb);
            float la = MathF.Sqrt((a.X - j.X) * (a.X - j.X) + (a.Y - j.Y) * (a.Y - j.Y)), lb = MathF.Sqrt((b.X - j.X) * (b.X - j.X) + (b.Y - j.Y) * (b.Y - j.Y));
            if (la < 1f || lb < 1f) return null;
            float scale = DeviceDpi / 96f;
            float radius = MathF.Max(ScreenRadius(joint) + 4f * scale, MathF.Min(16f * scale, 0.45f * MathF.Min(la, lb)));
            float start = MathF.Atan2(a.Y - j.Y, a.X - j.X) * 180f / MathF.PI;
            float end = MathF.Atan2(b.Y - j.Y, b.X - j.X) * 180f / MathF.PI;
            float sweep = end - start;
            while (sweep > 180f) sweep -= 360f;
            while (sweep <= -180f) sweep += 360f;
            if (MathF.Abs(sweep) < 1f) sweep = sweep < 0f ? -1f : 1f; // syns även när strecken ligger på varandra i vyn
            return new Arc(j, radius, start, sweep);
        }

        /// <summary>Om punkten ligger på bågen, inom <paramref name="tolerance"/> pixlar.</summary>
        private static bool OnArc(Arc arc, Point p, float tolerance)
        {
            if (MathF.Abs(Distance(arc.Center, p) - arc.Radius) > tolerance) return false;
            float angle = MathF.Atan2(p.Y - arc.Center.Y, p.X - arc.Center.X) * 180f / MathF.PI;
            float from = arc.Sweep >= 0f ? arc.Start : arc.Start + arc.Sweep;
            float offset = angle - from;
            while (offset < 0f) offset += 360f;
            while (offset >= 360f) offset -= 360f;
            float slack = arc.Radius > 0f ? tolerance / arc.Radius * 180f / MathF.PI : 0f;
            return offset <= MathF.Abs(arc.Sweep) + slack || offset >= 360f - slack;
        }

        /// <summary>
        /// Id för de markerade Verlets och, för en markerad sammansatt Verlet, alla dess inre. Constraints
        /// som gäller någon av dem hör till det markerade och framhävs.
        /// </summary>
        private HashSet<int> RelatedIds()
        {
            var ids = new HashSet<int>(_selectedVerletIds);
            foreach (var inner in DescendantsOf(_selectedVerlets)) ids.Add(inner.Id);
            return ids;
        }

        /// <summary>
        /// Ritar Verlets: behållare först, de största längst bak, genomskinliga så att det som är inuti
        /// syns, och sedan övriga fyllda, sorterade efter den dolda koordinaten.
        /// </summary>
        private void DrawVerlets(Graphics g, IEnumerable<SceneVerlet> verlets, HashSet<int> containers, float width)
        {
            var list = verlets.ToList();
            foreach (var v in list.Where(v => containers.Contains(v.Id)).OrderByDescending(v => v.Radius))
            {
                var c = ToScreen(v);
                float r = ScreenRadius(v);
                using var fill = new SolidBrush(Color.FromArgb(45, Lighten(v.Color, 0.35f)));
                using var pen = new Pen(Lighten(v.Color, 0.6f), width);
                if (!v.Transparent) g.FillEllipse(fill, c.X - r, c.Y - r, 2 * r, 2 * r);
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
                if (v.Heavy) DrawPin(g, c, Lighten(v.Color, 0.6f));
            }
            foreach (var v in list.Where(v => !containers.Contains(v.Id)).OrderBy(v => NearDepth(v.Position)))
            {
                var c = ToScreen(v);
                float r = ScreenRadius(v);
                if (v.Transparent)
                {
                    // Genomskinlig: bara kantlinjen i Verletens färg, så att det som ligger inuti syns.
                    using var outline = new Pen(v.Color, 1.5f);
                    g.DrawEllipse(outline, c.X - r, c.Y - r, 2 * r, 2 * r);
                    if (v.Heavy) DrawPin(g, c, v.Color);
                    continue;
                }
                using var fill = new SolidBrush(v.Color);
                using var pen = new Pen(Darken(v.Color), 1.5f);
                g.FillEllipse(fill, c.X - r, c.Y - r, 2 * r, 2 * r);
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
                if (v.Heavy) DrawPin(g, c, IsLight(v.Color) ? Color.Black : Color.White);
            }
        }

        /// <summary>
        /// En constraint ritas om dess typ ska visas, om den gäller den markerade Verleten, eller om
        /// den gäller den yttre Verleten medan constraints läggs till mot den, så att man ser vilka
        /// Verlets som redan är klickade.
        /// </summary>
        private bool IsVisible(SceneConstraint constraint) =>
            VisibleConstraintTypes.Contains(constraint.Type) ||
            IsSelectedVerlet(constraint.A) || IsSelectedVerlet(constraint.B) ||
            (constraint.Joint is int joint && IsSelectedVerlet(joint)) ||
            (_pendingFirst != null && constraint.Type == _pendingConstraint && constraint.Involves(_pendingFirst.Id));

        /// <summary>Ett kors i mitten visar att Verleten är tung (Heavy) och aldrig rör sig.</summary>
        private void DrawPin(Graphics g, PointF c, Color color)
        {
            float s = 2.5f * LineWidth;
            using var pen = new Pen(color, LineWidth);
            g.DrawLine(pen, c.X - s, c.Y - s, c.X + s, c.Y + s);
            g.DrawLine(pen, c.X - s, c.Y + s, c.X + s, c.Y - s);
        }

        /// <summary>Den mörkblå färgen för inuti i editorn. Simuleringen ritar inte inuti som streck.</summary>
        public static readonly Color InsideColor = Color.FromArgb(35, 80, 210);

        /// <summary>Den gröna färgen för utanför i editorn. Simuleringen ritar inte utanför som streck.</summary>
        public static readonly Color OutsideColor = Color.FromArgb(80, 220, 120);

        /// <summary>
        /// Typens färg i editorn, där alla constraints ritas heldragna: fast avstånd röd som i
        /// ConstraintStyle, inuti mörkblå och utanför grön.
        /// </summary>
        private static Color ColorOf(SceneConstraintType type) => type switch
        {
            SceneConstraintType.Inside => InsideColor,
            SceneConstraintType.Outside => OutsideColor,
            _ => ConstraintStyle.ColorOf(type)
        };

        /// <summary>Linjebredd: 2 pixlar vid 100 % skalning, och mer vid högre DPI.</summary>
        private float LineWidth => 2f * DeviceDpi / 96f;

        /// <summary>
        /// Rutnätets steg i meter, i serien … 0,1, 0,2, 0,5, 1, 2, 5, 10 …: det minsta steg som blir minst
        /// 24 pixlar på skärmen, så att det alltid finns ett lämpligt rutnät, hur mycket man än zoomar.
        /// </summary>
        [Browsable(false)]
        public float GridStep
        {
            get
            {
                float minMeters = 24f * DeviceDpi / 96f / PixelsPerMeter;
                float decade = MathF.Pow(10f, MathF.Floor(MathF.Log10(minMeters)));
                foreach (float f in new[] { 1f, 2f, 5f })
                    if (decade * f >= minMeters) return decade * f;
                return decade * 10f;
            }
        }

        private void DrawGrid(Graphics g)
        {
            float step = GridStep;
            var corner1 = ToPlane(new PointF(0, 0));
            var corner2 = ToPlane(new PointF(ClientSize.Width, ClientSize.Height));
            float minX = MathF.Min(corner1.X, corner2.X), maxX = MathF.Max(corner1.X, corner2.X);
            float minY = MathF.Min(corner1.Y, corner2.Y), maxY = MathF.Max(corner1.Y, corner2.Y);
            using var gridPen = new Pen(Color.FromArgb(38, 38, 52), 1f);
            using var majorPen = new Pen(Color.FromArgb(54, 54, 72), 1f);
            using var axisPen = new Pen(Color.FromArgb(75, 75, 100), 1.5f);

            // Var femte linje är lite ljusare, och axlarna genom origo ljusast.
            Pen PenFor(long i) => i == 0 ? axisPen : i % 5 == 0 ? majorPen : gridPen;
            for (long i = (long)MathF.Floor(minX / step); i * step <= maxX; i++)
                g.DrawLine(PenFor(i), ToScreen(new Vector2(i * step, minY)), ToScreen(new Vector2(i * step, maxY)));
            for (long i = (long)MathF.Floor(minY / step); i * step <= maxY; i++)
                g.DrawLine(PenFor(i), ToScreen(new Vector2(minX, i * step)), ToScreen(new Vector2(maxX, i * step)));
        }

        /// <summary>Ett avstånd som text, t.ex. "2 m", "50 cm" eller "5 mm".</summary>
        public static string FormatMeters(float meters) =>
            meters >= 1f ? $"{meters:0.###} m" : meters >= 0.01f ? $"{meters * 100f:0.###} cm" : $"{meters * 1000f:0.###} mm";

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
            var containers = PickableContainers();
            return SolidAt(screen, containers)
                ?? _scene.Verlets
                    .Where(v => containers.Contains(v.Id) && Distance(ToScreen(v), screen) <= ScreenRadius(v))
                    .OrderBy(v => v.Radius)
                    .FirstOrDefault();
        }

        /// <summary>
        /// Behållare som kan klickas på: inte de inre i en sammansatt Verlet, och inte de sammansatta,
        /// som i stället klickas på som fyllda Verlets var som helst innanför ringen.
        /// </summary>
        private HashSet<int> PickableContainers()
        {
            var containers = _scene!.ContainerIds();
            containers.ExceptWith(CompositeIds());
            containers.ExceptWith(InnerIds());
            return containers;
        }

        /// <summary>
        /// Den fyllda Verlet som pekaren är på, den närmaste först. Ligger en träffad Verlet helt inuti en
        /// annan träffad i vyn, till exempel en sammansatt Verlet i en stor Verlet, går den inre före, så
        /// att den går att klicka på. De inre i en sammansatta Verlet kan inte träffas.
        /// </summary>
        private SceneVerlet? SolidAt(Point screen, HashSet<int> containers)
        {
            var inner = InnerIds();
            var hits = _scene!.Verlets
                .Where(v => !containers.Contains(v.Id) && !inner.Contains(v.Id) && Distance(ToScreen(v), screen) <= ScreenRadius(v))
                .OrderByDescending(v => NearDepth(v.Position))
                .ToList();
            bool Encloses(SceneVerlet outer, SceneVerlet v) => !ReferenceEquals(outer, v) && outer.Radius > v.Radius &&
                Vector2.Distance(PlaneOf(outer.Position), PlaneOf(v.Position)) + v.Radius <= outer.Radius;
            return hits.FirstOrDefault(h => !hits.Any(other => Encloses(h, other))) ?? hits.FirstOrDefault();
        }

        /// <summary>
        /// Det som ett klick markerar. Först synliga constraint-streck, även där de går över Verlets, så att
        /// en constraint mellan två Verlets som nuddar varandra går att markera. Nära ändarna, alltså nära
        /// Verletens mitt, går Verleten före, så att den fortfarande går att markera och dra. Sedan den
        /// minsta Verlet som innehåller punkten, så att ett klick på en behållares yta utanför de inre
        /// markerar behållaren; ett nytt klick på samma punkt går vidare till nästa större, se CycleClick.
        /// </summary>
        private object? HitTest(Point screen)
        {
            if (_scene == null) return null;
            var inner = InnerIds();
            var byId = _scene.Verlets.ToDictionary(v => v.Id);
            float tolerance = MathF.Max(HandlePixels * 0.75f, LineWidth * 2f);
            // Constraints inuti en sammansatt Verlet kan inte markeras, bara den sammansatta själv.
            var visible = _scene.Constraints
                .Where(c => !IsInternal(c, inner) && (IsSelectedConstraint(c) || IsVisible(c)))
                .Reverse().ToList();

            var composites = CompositeIds();
            // Innanför ringen på en sammansatt Verlet är det den som träffas, så att den alltid går att dra,
            // även där dess egna constraints ritas.
            bool InsideComposite(SceneVerlet v) => composites.Contains(v.Id) && Distance(ToScreen(v), screen) <= ScreenRadius(v);

            // Alla constraints, även inuti, träffas på strecket mellan mittpunkterna.
            foreach (var c in visible)
            {
                // Vinkel: på bågen vid ledpunkten.
                if (c.Type == SceneConstraintType.Angle)
                {
                    if (ArcOf(c, byId) is { } arc && OnArc(arc, screen, tolerance) &&
                        !(byId.TryGetValue(c.Joint!.Value, out var joint) && InsideComposite(joint)))
                        return c;
                    continue;
                }
                if (!byId.TryGetValue(c.A, out var va) || !byId.TryGetValue(c.B, out var vb)) continue;
                PointF a = ToScreen(va), b = ToScreen(vb);
                if (DistanceToSegment(screen, a, b) > tolerance) continue;
                if (Distance(a, screen) <= EndZone(va, tolerance) || Distance(b, screen) <= EndZone(vb, tolerance)) continue;
                if (InsideComposite(va) || InsideComposite(vb)) continue;
                return c;
            }

            // Sedan den minsta Verlet som innehåller punkten, även en behållare eller en sammansatt Verlet.
            return VerletsContaining(screen).FirstOrDefault();
        }

        /// <summary>
        /// Alla Verlets som innehåller punkten i vyn, den minsta först, och vid samma storlek den närmaste.
        /// De inre i en sammansatt Verlet räknas inte; där är det den sammansatta som innehåller punkten.
        /// </summary>
        private List<SceneVerlet> VerletsContaining(Point screen)
        {
            if (_scene == null) return [];
            var inner = InnerIds();
            return _scene.Verlets
                .Where(v => !inner.Contains(v.Id) && Distance(ToScreen(v), screen) <= ScreenRadius(v))
                .OrderBy(v => v.Radius)
                .ThenByDescending(v => NearDepth(v.Position))
                .ToList();
        }

        /// <summary>
        /// Förra klicket på en Verlet: var det var, vilka Verlets som innehöll punkten, vilken av dem som
        /// valdes och om det var ett Ctrl-klick. Ett nytt likadant klick på samma punkt går vidare till
        /// nästa större Verlet.
        /// </summary>
        private (Point at, List<SceneVerlet> candidates, int index, bool ctrl)? _clickCycle;

        /// <summary>Den större Verlet som ett klick växlar till när musknappen släpps, om musen inte flyttats.</summary>
        private SceneVerlet? _pendingCycle;
        private Point _mouseDownAt;

        /// <summary>Hur nära förra klicket, i pixlar, ett klick ska vara för att räknas som samma punkt.</summary>
        private float SamePointPixels => 4f * DeviceDpi / 96f;

        /// <summary>
        /// Vilken Verlet ett klick på en Verlet ska gälla: den minsta som innehåller punkten, eller, om
        /// förra klicket var likadant och på samma punkt, nästa större, och efter den största den minsta igen.
        /// Ger också den Verlet som förra klicket gällde, om det här klicket går vidare från den.
        /// </summary>
        private SceneVerlet CycleClick(Point at, SceneVerlet hit, bool ctrl, out SceneVerlet? previous)
        {
            previous = null;
            var candidates = VerletsContaining(at);
            int index = candidates.IndexOf(hit);
            if (index < 0) { _clickCycle = null; return hit; }

            if (_clickCycle is { } last && last.ctrl == ctrl &&
                Distance(new PointF(last.at.X, last.at.Y), at) <= SamePointPixels &&
                last.candidates.SequenceEqual(candidates))
            {
                previous = candidates[last.index];
                index = (last.index + 1) % candidates.Count;
            }
            _clickCycle = (at, candidates, index, ctrl);
            return candidates[index];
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
            if (_scene.Verlets.Count < (type == SceneConstraintType.Angle ? 3 : 2))
            {
                StatusMessage = type == SceneConstraintType.Angle
                    ? "Det behövs minst tre Verlets för en vinkel."
                    : "Det behövs minst två Verlets för en constraint.";
                return;
            }

            // Vinkel med tre markerade Verlets: den som markerades i mitten är ledpunkten, direkt.
            if (type == SceneConstraintType.Angle && _selectedVerlets.Count == 3)
            {
                if (TryAddAngle(_selectedVerlets[0], _selectedVerlets[1], _selectedVerlets[2], out var problem) is { } added)
                    Selected = added;
                else
                    ReportError(problem!);
                Invalidate();
                return;
            }
            if (type == SceneConstraintType.Angle && _selectedVerlets.Count > 3)
            {
                ReportError($"Markera exakt tre Verlets för en vinkel, inte {_selectedVerlets.Count}: en ändpunkt, ledpunkten och den andra ändpunkten, i den ordningen.");
                return;
            }

            // Fast avstånd med minst två markerade Verlets: en constraint mellan varje par, direkt.
            if (type == SceneConstraintType.Distance && _selectedVerlets.Count >= 2)
            {
                AddDistanceBetweenSelected();
                return;
            }

            // Inuti med minst två markerade Verlets: den som helt omsluter de andra är den yttre, oavsett
            // i vilken ordning de markerades. Finns ingen sådan skapas ingenting.
            if (type == SceneConstraintType.Inside && _selectedVerlets.Count >= 2)
            {
                var outer = _selectedVerlets.FirstOrDefault(o => _selectedVerlets.All(v => ReferenceEquals(v, o) || EnclosesFully(o, v)));
                if (outer == null)
                {
                    ReportError(_selectedVerlets.Count == 2
                        ? WhyNotEnclosing(_selectedVerlets[0], _selectedVerlets[1])
                        : $"Ingen av de {_selectedVerlets.Count} markerade Verlets omsluter alla de andra helt, så ingen constraint inuti skapades.");
                    return;
                }
                AddAgainst(outer, type);
                return;
            }

            // Utanför med minst två markerade Verlets: mot den som markerades först, direkt.
            if (type == SceneConstraintType.Outside && _selectedVerlets.Count >= 2)
            {
                AddAgainst(_selectedVerlets[0], type);
                return;
            }

            _pendingConstraint = type;
            _pendingAdded = 0;
            StatusMessage = type switch
            {
                SceneConstraintType.Distance => "Add constraint fast avstånd: klicka på första Verleten. Esc avbryter.",
                SceneConstraintType.Inside => "Add constraint inuti: klicka på en Verlet, och sedan på varje Verlet som den ska ligga inuti eller som ska ligga inuti den. Esc avbryter.",
                SceneConstraintType.Angle => "Add constraint vinkel: klicka på den första ändpunkten, sedan på ledpunkten och sist på den andra ändpunkten. Esc avbryter.",
                _ => $"Add constraint {NameOf(type)}: klicka först på den yttre Verleten, t.ex. skålen. Esc avbryter."
            };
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
            // Inga constraints alls om något par skulle gå mellan en inre Verlet och en Verlet utanför den.
            for (int i = 0; i < verlets.Count; i++)
                for (int j = i + 1; j < verlets.Count; j++)
                    if (CrossingProblem(verlets[i], verlets[j]) is { } crossing)
                    {
                        ReportError(crossing + " Ingen constraint fast avstånd skapades.");
                        return;
                    }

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
            _pendingJoint = null;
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
        /// <summary>
        /// Varför det inte får finnas en constraint mellan <paramref name="a"/> och <paramref name="b"/> för att
        /// den skulle gå mellan en inre Verlet i en sammansatt Verlet och en Verlet utanför den, eller null.
        /// Tillåtet är mellan Verlets på samma nivå, alltså i samma sammansatta Verlet eller båda utanför alla,
        /// och mellan en inre Verlet och dess egen sammansatta Verlet.
        /// </summary>
        private string? CrossingProblem(SceneVerlet a, SceneVerlet b)
        {
            if (a.Parent == b.Parent || a.Parent == b.Id || b.Parent == a.Id) return null;
            // Den inre är den som ligger djupare; om båda är inre i olika sammansatta räcker den första.
            var inner = a.Parent != null && a.Parent != b.Id ? a : b;
            var other = ReferenceEquals(inner, a) ? b : a;
            var top = inner;
            for (int steps = 0; top.Parent is int parent && _scene!.Find(parent) is { } p && steps < _scene.Verlets.Count; steps++) top = p;
            return $"Verlet {inner.Id} ingår i den sammansatta Verleten {inner.Parent} och kan inte få en constraint mot Verlet {other.Id} utanför den. " +
                   $"Lägg constrainten mot den sammansatta Verleten {top.Id} i stället.";
        }

        /// <summary>Varför <paramref name="verlet"/> inte kan få en constraint av typen mot <paramref name="outer"/>, eller null.</summary>
        private string? ProblemWith(SceneVerlet outer, SceneVerlet verlet, SceneConstraintType type)
        {
            if (CrossingProblem(outer, verlet) is { } crossing) return crossing;
            var between = _scene!.Constraints.Where(c => c.Connects(outer.Id, verlet.Id)).ToList();
            return between.Any(c => c.Type == type)
                    ? $"Verlet {verlet.Id} har redan en constraint {NameOf(type)} mot Verlet {outer.Id}."
                : type == SceneConstraintType.Outside && between.Any(c => c.Type == SceneConstraintType.Inside)
                    ? $"Verlet {verlet.Id} och {outer.Id} har en constraint inuti och kan inte samtidigt vara utanför varandra."
                : type == SceneConstraintType.Inside && verlet.Radius >= outer.Radius
                    ? $"Verlet {verlet.Id} (radie {verlet.Radius:F2} m) får inte plats inuti Verlet {outer.Id} (radie {outer.Radius:F2} m)."
                : null;
        }

        /// <summary>
        /// Lägger till en constraint mellan <paramref name="outer"/> och <paramref name="verlet"/>. För inuti
        /// är <paramref name="verlet"/> A, inuti den yttre B, och en constraint utanför mellan dem tas bort.
        /// </summary>
        private SceneConstraint AddConstraint(SceneVerlet outer, SceneVerlet verlet, SceneConstraintType type, out bool replacedOutside)
        {
            replacedOutside = type == SceneConstraintType.Inside &&
                _scene!.Constraints.RemoveAll(c => c.Type == SceneConstraintType.Outside && c.Connects(outer.Id, verlet.Id)) > 0;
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
            _scene!.Constraints.Add(constraint);
            return constraint;
        }

        /// <summary>Visas som ett felmeddelande, t.ex. när ingen av två Verlets omsluter den andra.</summary>
        public event EventHandler<string>? ErrorReported;

        private void ReportError(string message)
        {
            StatusMessage = message;
            ErrorReported?.Invoke(this, message);
        }

        /// <summary>Om <paramref name="outer"/> helt omsluter <paramref name="inner"/> i 3D, med en liten marginal för avrundning.</summary>
        private static bool EnclosesFully(SceneVerlet outer, SceneVerlet inner) =>
            !ReferenceEquals(outer, inner) &&
            Vector3.Distance(outer.Position, inner.Position) + inner.Radius <= outer.Radius + 1e-4f;

        /// <summary>Varför ingen av två Verlets kan vara inuti den andra.</summary>
        private static string WhyNotEnclosing(SceneVerlet a, SceneVerlet b)
        {
            float d = Vector3.Distance(a.Position, b.Position);
            string how = d >= a.Radius + b.Radius ? "ligger utanför varandra" : "skär varandra";
            return $"Verlet {a.Id} och {b.Id} {how}: ingen av dem omsluter den andra helt, så ingen constraint inuti skapades.";
        }

        /// <summary>
        /// Constraint > Add > Inside eller Outside med minst två markerade Verlets: varje annan markerad
        /// Verlet får en constraint mot <paramref name="outer"/>, direkt. För inuti är den yttre den som
        /// omsluter de andra, och för utanför den som markerades först. De som inte går hoppas över, och
        /// statusraden säger hur många det blev.
        /// </summary>
        private void AddAgainst(SceneVerlet outer, SceneConstraintType type)
        {
            // Inga constraints alls om någon skulle gå mellan en inre Verlet och en Verlet utanför den.
            foreach (var verlet in _selectedVerlets.Where(v => !ReferenceEquals(v, outer)))
                if (CrossingProblem(outer, verlet) is { } crossing)
                {
                    ReportError(crossing + $" Ingen constraint {NameOf(type)} skapades.");
                    return;
                }

            int added = 0;
            var skipped = new List<string>();
            foreach (var verlet in _selectedVerlets.Where(v => !ReferenceEquals(v, outer)))
            {
                if (ProblemWith(outer, verlet, type) is { } problem)
                {
                    skipped.Add(problem);
                    continue;
                }
                AddConstraint(outer, verlet, type, out _);
                added++;
            }

            string which = type == SceneConstraintType.Inside ? "som omsluter de andra" : "som markerades först";
            StatusMessage = $"{added} constraints {NameOf(type)} lades till mot Verlet {outer.Id}, {which}."
                + (skipped.Count == 0 ? "" : skipped.Count == 1 ? $" Hoppade över: {skipped[0]}" : $" {skipped.Count} hoppades över.");
            if (added > 0) SceneChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        /// <summary>Standardintervallet för en ny vinkel: vinkeln den har nu, plus och minus så här många grader.</summary>
        public const float DefaultAngleRange = 30f;

        /// <summary>
        /// Lägger till en vinkel vid <paramref name="joint"/> mellan ändpunkterna <paramref name="a"/> och
        /// <paramref name="b"/>, med vinkeln de har nu plus och minus <see cref="DefaultAngleRange"/> grader som
        /// minsta och största vinkel. Returnerar den, eller null och varför inte.
        /// </summary>
        private SceneConstraint? TryAddAngle(SceneVerlet a, SceneVerlet joint, SceneVerlet b, out string? problem)
        {
            problem = null;
            var three = new[] { a, joint, b };
            for (int i = 0; i < 3; i++)
                for (int k = i + 1; k < 3; k++)
                {
                    if (ReferenceEquals(three[i], three[k]))
                    {
                        problem = "En vinkel behöver tre olika Verlets.";
                        return null;
                    }
                    if (CrossingProblem(three[i], three[k]) is { } crossing)
                    {
                        problem = crossing + " Ingen vinkel skapades.";
                        return null;
                    }
                }
            if (_scene!.Constraints.Any(c => c.Type == SceneConstraintType.Angle && c.Joint == joint.Id && c.Connects(a.Id, b.Id)))
            {
                problem = $"Det finns redan en vinkel vid Verlet {joint.Id} mellan Verlet {a.Id} och {b.Id}.";
                return null;
            }
            float angle = AngleConstraint.AngleAt(a.Position, joint.Position, b.Position);
            if (float.IsNaN(angle))
            {
                problem = $"Verlet {(Vector3.Distance(a.Position, joint.Position) < 1e-6f ? a.Id : b.Id)} ligger på ledpunkten {joint.Id}, så det finns ingen vinkel att hålla.";
                return null;
            }
            var constraint = new SceneConstraint
            {
                Type = SceneConstraintType.Angle,
                A = a.Id,
                B = b.Id,
                Joint = joint.Id,
                MinAngle = MathF.Round(MathF.Max(0f, angle - DefaultAngleRange), 1),
                MaxAngle = MathF.Round(MathF.Min(180f, angle + DefaultAngleRange), 1)
            };
            _scene.Constraints.Add(constraint);
            StatusMessage = $"Vinkel tillagd vid Verlet {joint.Id} mellan Verlet {a.Id} och {b.Id}: nu {angle:0.#}°, tillåtet {constraint.MinAngle:0.#}–{constraint.MaxAngle:0.#}°. Ändra gränserna i egenskapsfönstret.";
            SceneChanged?.Invoke(this, EventArgs.Empty);
            return constraint;
        }

        /// <summary>
        /// Ett klick medan en vinkel läggs till: först den ena ändpunkten, sedan ledpunkten och sist den
        /// andra ändpunkten. Efter det tredje klicket läggs vinkeln till och markeras.
        /// </summary>
        private void PickForAngle(SceneVerlet verlet)
        {
            if (_pendingFirst == null)
            {
                _pendingFirst = verlet;
                StatusMessage = $"Verlet {verlet.Id} är den första ändpunkten: klicka på ledpunkten. Esc avbryter.";
            }
            else if (_pendingJoint == null)
            {
                if (ReferenceEquals(verlet, _pendingFirst))
                {
                    StatusMessage = $"Verlet {verlet.Id} är redan vald. Klicka på ledpunkten, eller Esc.";
                    return;
                }
                _pendingJoint = verlet;
                StatusMessage = $"Verlet {verlet.Id} är ledpunkten: klicka på den andra ändpunkten. Esc avbryter.";
            }
            else
            {
                if (ReferenceEquals(verlet, _pendingFirst) || ReferenceEquals(verlet, _pendingJoint))
                {
                    StatusMessage = $"Verlet {verlet.Id} är redan vald. Klicka på den andra ändpunkten, eller Esc.";
                    return;
                }
                if (TryAddAngle(_pendingFirst, _pendingJoint, verlet, out var problem) is { } added)
                {
                    string message = StatusMessage;
                    _pendingConstraint = null;
                    _pendingFirst = null;
                    _pendingJoint = null;
                    Selected = added;
                    StatusMessage = message;
                }
                else
                {
                    ReportError(problem! + " Klicka på en annan ändpunkt, eller Esc.");
                }
            }
            Invalidate();
        }

        private void PickForConstraint(SceneVerlet verlet, SceneConstraintType type)
        {
            if (_scene == null) return;
            if (type == SceneConstraintType.Angle)
            {
                PickForAngle(verlet);
                return;
            }
            if (_pendingFirst == null)
            {
                _pendingFirst = verlet;
                StatusMessage = type switch
                {
                    SceneConstraintType.Distance => $"Verlet {verlet.Id} vald: klicka på den andra Verleten. Esc avbryter.",
                    SceneConstraintType.Inside => $"Verlet {verlet.Id} vald: klicka på varje Verlet som den ska ligga inuti eller som ska ligga inuti den. Esc eller Enter avslutar.",
                    _ => $"Verlet {verlet.Id} är den yttre: klicka på varje Verlet som ska vara {NameOf(type)} den. Esc eller Enter avslutar."
                };
                Invalidate();
                return;
            }

            var first = _pendingFirst;
            if (ReferenceEquals(first, verlet))
            {
                StatusMessage = $"Verlet {verlet.Id} är redan vald. Klicka på en annan Verlet, eller Esc.";
                return;
            }

            // Inuti: den av de två som helt omsluter den andra är den yttre, oavsett vilken som klickades först.
            var outer = first;
            if (type == SceneConstraintType.Inside)
            {
                if (EnclosesFully(first, verlet)) outer = first;
                else if (EnclosesFully(verlet, first)) (outer, verlet) = (verlet, first);
                else
                {
                    ReportError(WhyNotEnclosing(first, verlet) + " Klicka på nästa Verlet, eller Esc/Enter för att avsluta.");
                    return;
                }
            }

            if (CrossingProblem(outer, verlet) is { } crossing)
            {
                ReportError(crossing + (type == SceneConstraintType.Distance
                    ? " Välj en annan Verlet, eller Esc."
                    : " Klicka på nästa Verlet, eller Esc/Enter för att avsluta."));
                return;
            }

            if (ProblemWith(outer, verlet, type) is { } problem)
            {
                StatusMessage = type == SceneConstraintType.Distance
                    ? $"{problem} Välj en annan Verlet, eller Esc."
                    : $"{problem} Klicka på nästa Verlet, eller Esc/Enter för att avsluta.";
                return;
            }

            var constraint = AddConstraint(outer, verlet, type, out bool replacedOutside);
            string replaced = replacedOutside ? " Constrainten utanför mellan dem togs bort." : "";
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

            // En sammansatt Verlet tas bort tillsammans med allt den innehåller.
            var ids = WithDescendants(removeVerlets).Select(v => v.Id).ToHashSet();
            removedConstraints += _scene.Constraints.RemoveAll(c => ids.Contains(c.A) || ids.Contains(c.B) || (c.Joint is int j && ids.Contains(j)));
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
            // En sammansatt Verlet kopieras med allt den innehåller, och kopiorna av de inre pekar på kopian.
            var originals = WithDescendants(_selectedVerlets);
            foreach (var original in originals)
            {
                var copy = original.CopyProperties();
                copy.Id = _scene.NextId();
                copy.Position = WithPlane(original.Position, PlaneOf(original.Position) + new Vector2(shift, shift));
                _scene.Verlets.Add(copy);
                copyOf[original.Id] = copy;
            }
            foreach (var original in originals.Where(v => v.Parent != null))
                copyOf[original.Id].Parent = copyOf.TryGetValue(original.Parent!.Value, out var parentCopy) ? parentCopy.Id : original.Parent;

            int copiedConstraints = 0;
            foreach (var c in _scene.Constraints.ToList())
            {
                bool a = copyOf.TryGetValue(c.A, out var copyA), b = copyOf.TryGetValue(c.B, out var copyB);
                SceneVerlet? copyJoint = null;
                bool joint = c.Joint is int j && copyOf.TryGetValue(j, out copyJoint);
                if (!a && !b && !joint) continue;
                _scene.Constraints.Add(new SceneConstraint
                {
                    Type = c.Type,
                    A = a ? copyA!.Id : c.A,
                    B = b ? copyB!.Id : c.B,
                    Distance = c.Distance,
                    Joint = joint ? copyJoint!.Id : c.Joint,
                    MinAngle = c.MinAngle,
                    MaxAngle = c.MaxAngle
                });
                copiedConstraints++;
            }
            // Bara de markerade får en constraint för utanför mot sitt original; de inre ligger i var sin ring.
            foreach (var original in _selectedVerlets)
            {
                var copy = copyOf[original.Id];
                if (_scene.Constraints.Any(c => c.Type == SceneConstraintType.Outside && c.Involves(original.Id) && !c.Involves(copy.Id)))
                {
                    _scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Outside, A = original.Id, B = copy.Id });
                    copiedConstraints++;
                }
            }

            var copies = _selectedVerlets.Select(v => copyOf[v.Id]).ToList();
            ResetCompositePositions();
            SetSelection(copies, [], copies[^1]);
            StatusMessage = copies.Count == 1
                ? $"Verlet {copies[0].Id} är en kopia, med {copiedConstraints} constraints."
                : $"{copies.Count} Verlets kopierades, med {copiedConstraints} constraints.";
            GrowToFit();
            SceneChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }


        /// <summary>Färgen på ringen runt en importerad sammansatt Verlet.</summary>
        public static readonly Color CompositeColor = Color.FromArgb(190, 200, 225);

        /// <summary>
        /// Verlet > Import: lägger till allt i <paramref name="imported"/> i den öppna scenen som en enda
        /// sammansatt Verlet, utan att ta bort något som redan finns. Den sammansatta är en ring som omsluter
        /// de importerade Verlets, med deras sammanlagda massa, och varje importerad Verlet på översta nivån
        /// får en constraint för inuti mot ringen. De importerade Verlets och constraints får nya id efter
        /// scenens största, så att de inte krockar, och positionerna behålls. Den sammansatta blir markerad.
        /// </summary>
        /// <summary>
        /// File > Import Motion: lägger till ett skelett som Verlets och constraints. Varje led blir en
        /// Verlet, och varje ben mellan två leder en constraint för fast avstånd med benets längd. De nya
        /// Verlets markeras. Returnerar vilken Verlet varje led blev, med ledens namn.
        /// </summary>
        public Dictionary<string, int> AddSkeleton(IReadOnlyList<(string name, Vector3 position, Color color)> joints,
                                                   IReadOnlyList<(string a, string b)> bones,
                                                   IReadOnlyList<(string a, string joint, string b, float min, float max)> angles,
                                                   float radius, float mass, string sourceName)
        {
            if (_scene == null) return [];
            CancelPending();
            var ids = AddSkeletonTo(_scene, joints, bones, angles, radius, mass);
            var added = ids.Values.Select(id => _scene.Find(id)!).ToList();
            ResetCompositePositions();
            SetSelection(added, [], added.LastOrDefault());
            StatusMessage = $"Skelettet från {sourceName}: {added.Count} leder blev Verlets, {bones.Count} ben constraints för fast avstånd och {angles.Count} vinklar vid lederna.";
            GrowToFit();
            SceneChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
            return ids;
        }

        /// <summary>
        /// Lägger till ett skelett i <paramref name="scene"/>, som <see cref="AddSkeleton"/> men utan att röra
        /// vyn. Returnerar vilken Verlet varje led blev, med ledens namn.
        /// </summary>
        public static Dictionary<string, int> AddSkeletonTo(Scene scene,
                                                            IReadOnlyList<(string name, Vector3 position, Color color)> joints,
                                                            IReadOnlyList<(string a, string b)> bones,
                                                            IReadOnlyList<(string a, string joint, string b, float min, float max)> angles,
                                                            float radius, float mass)
        {
            var ids = new Dictionary<string, int>();
            foreach (var (name, position, color) in joints)
            {
                var verlet = new SceneVerlet { Id = scene.NextId(), Position = position, Radius = radius, Mass = mass, Color = color };
                scene.Verlets.Add(verlet);
                ids[name] = verlet.Id;
            }
            foreach (var (a, b) in bones)
            {
                var va = scene.Find(ids[a])!;
                var vb = scene.Find(ids[b])!;
                scene.Constraints.Add(new SceneConstraint
                {
                    Type = SceneConstraintType.Distance,
                    A = va.Id,
                    B = vb.Id,
                    Distance = MathF.Max(0.001f, Vector3.Distance(va.Position, vb.Position))
                });
            }
            // En vinkel vid varje led som har två ben, med ledpunkten i mitten.
            foreach (var (a, joint, b, min, max) in angles)
                scene.Constraints.Add(new SceneConstraint
                {
                    Type = SceneConstraintType.Angle,
                    A = ids[a],
                    B = ids[b],
                    Joint = ids[joint],
                    MinAngle = Math.Clamp(min, 0f, 180f),
                    MaxAngle = Math.Clamp(max, 0f, 180f)
                });
            return ids;
        }

        public void ImportScene(Scene imported, string sourceName)
        {
            if (_scene == null) return;
            CancelPending();
            if (imported.Verlets.Count == 0)
            {
                StatusMessage = $"{sourceName} innehåller inga Verlets, så inget importerades.";
                return;
            }

            // Den sammansatta Verleten är den importerade scenens egen Verlet: den minsta ringen som helt
            // omsluter scenens Verlets på översta nivån. En fil från en äldre version, utan den, får en
            // likadan ring uträknad här.
            var root = SceneRoot.Detach(imported);
            var top = imported.Verlets.Where(v => v.Parent == null).ToList();
            var (center, radius) = SceneRoot.Enclosing(top);

            int nextId = _scene.NextId();
            var composite = new SceneVerlet
            {
                Id = nextId++,
                Position = center,
                Radius = radius,
                Mass = root?.Mass ?? top.Sum(v => v.Mass),
                Color = root?.Color ?? CompositeColor,
                Heavy = root?.Heavy ?? false,
                Transparent = root?.Transparent ?? false
            };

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
            // De på översta nivån ingår i ringen; sammansatta Verlets i filen behåller sina inre.
            foreach (var (v, copy) in imported.Verlets.Zip(copies))
                copy.Parent = v.Parent is int parent ? idMap[parent] : composite.Id;

            var constraints = imported.Constraints
                .Select(c => new SceneConstraint
                {
                    Type = c.Type, A = idMap[c.A], B = idMap[c.B], Distance = c.Distance,
                    Joint = c.Joint is int j ? idMap[j] : null, MinAngle = c.MinAngle, MaxAngle = c.MaxAngle
                })
                .ToList();
            // Varje Verlet på översta nivån hålls inuti ringen, så att den sammansatta hänger ihop i simuleringen.
            constraints.AddRange(top.Select(v => new SceneConstraint { Type = SceneConstraintType.Inside, A = idMap[v.Id], B = composite.Id }));

            _scene.Verlets.Add(composite);
            _scene.Verlets.AddRange(copies);
            _scene.Constraints.AddRange(constraints);
            ResetCompositePositions();

            SetSelection([composite], [], composite);
            StatusMessage = $"Verlet {composite.Id} är sammansatt av {copies.Count} Verlets och {constraints.Count} constraints från {sourceName}.";
            GrowToFit();
            SceneChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        /// <summary>Standardvärdet för största antal varv i Iterate.</summary>
        public const int DefaultMaxIterations = 1000;

        /// <summary>Standardvärdet för toleransen i Iterate: 0,1 mm.</summary>
        public const float DefaultIterateTolerance = 0.0001f;

        /// <summary>Största antal varv för Iterate. Ändras under Constraint > Iterate Settings.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int MaxIterations { get; set; } = DefaultMaxIterations;

        /// <summary>
        /// Hur nära, i meter, varje constraint måste vara uppfylld för att Iterate ska räkna den som
        /// uppfylld. Ändras under Constraint > Iterate Settings.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float IterateTolerance { get; set; } = DefaultIterateTolerance;

        /// <summary>Iterate hittade ingen lösning där alla constraints är uppfyllda; texten förklarar varför.</summary>
        public event EventHandler<string>? IterationFailed;

        /// <summary>
        /// Constraint > Iterate: flyttar Verlets upprepade gånger tills alla constraints är uppfyllda inom
        /// <see cref="IterateTolerance"/>. Varje varv löser alla constraints en gång, med samma constraint-klasser
        /// som simuleringen, men utan gravitation och utan rörelse mellan varven. Tunga Verlets flyttas inte,
        /// eftersom deras inversa massa är 0. Lyckas det skrivs de nya positionerna tillbaka till scenen och vyn
        /// ritas om. Är inte alla constraints uppfyllda när <see cref="MaxIterations"/> varv är nådda avbryts
        /// iterationen: scenen lämnas som den var, och ett felmeddelande med det största felet visas.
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

            if (worst > IterateTolerance)
            {
                WorstError(built.Constraints, out var worstConstraint);
                int index = worstConstraint != null ? built.Constraints.IndexOf(worstConstraint) : -1;
                var c = index >= 0 ? _scene.Constraints[index] : null;
                string which = c == null ? "" : c.Type == SceneConstraintType.Angle
                    ? $", i vinkeln vid Verlet {c.Joint} mellan Verlet {c.A} och {c.B}"
                    : $", i constraint {NameOf(c.Type)} mellan Verlet {c.A} och {c.B}";
                StatusMessage = $"Iterate avbröts: ingen lösning efter {MaxIterations} varv; största fel {FormatError(worst)}.";
                IterationFailed?.Invoke(this,
                    $"Ingen lösning hittades där alla constraints är uppfyllda.\n\n" +
                    $"Efter {MaxIterations:N0} varv är det största felet {FormatError(worst)}{which}. " +
                    $"Toleransen är {FormatError(IterateTolerance)}.\n\n" +
                    "Iterationen avbröts, och scenen har inte ändrats. Antalet varv och toleransen kan ändras under Constraint > Iterate Settings.");
                Invalidate();
                return;
            }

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

            StatusMessage = rounds == 0
                ? "Iterate: alla constraints var redan uppfyllda."
                : $"Iterate: alla constraints uppfyllda efter {rounds} varv. {moved} Verlets flyttades.";

            ResetCompositePositions(); // de inre har flyttats av sina constraints, inte med ringen
            GrowToFit();
            if (moved > 0) SceneChanged?.Invoke(this, EventArgs.Empty);
            SelectionChanged?.Invoke(this, EventArgs.Empty); // så att positionerna i egenskapsfönstret följer med
            Invalidate();
            Update(); // rita om direkt
        }

        /// <summary>Ett fel i meter som text: i millimeter, eller i meter när det är stort.</summary>
        private static string FormatError(float meters) =>
            meters >= 1f ? $"{meters:0.###} m" : $"{meters * 1000f:0.###} mm";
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
                    // Vinkel: felet i grader som båglängd i meter vid den närmaste ändpunkten.
                    AngleConstraint ac => ac.AngleError * MathF.PI / 180f *
                        MathF.Min(Vector3.Distance(ac.A.Position, ac.Joint.Position), Vector3.Distance(ac.B.Position, ac.Joint.Position)),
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
            SyncComposites(); // en sammansatt Verlet som fått ny position tar med sig sina inre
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
            bool ctrl = (ModifierKeys & Keys.Control) != 0;

            // Ett klick på en punkt som ligger inuti flera Verlets gäller den minsta, och ett nytt klick
            // på samma punkt nästa större. Ctrl-klick följer samma regler.
            SceneVerlet? previous = null;
            if (hit is SceneVerlet clickedVerlet) hit = CycleClick(e.Location, clickedVerlet, ctrl, out previous);
            else _clickCycle = null;

            if (ctrl)
            {
                // Ctrl-klick lägger till en Verlet eller en constraint i markeringen, eller tar bort den om
                // den redan är markerad, även en sammansatt Verlet. En tom plats ändrar inte markeringen.
                // Går klicket vidare till nästa större Verlet ångras först förra Ctrl-klicket på punkten,
                // så att det växlar mellan dem och resten av markeringen behålls.
                if (previous != null && !ReferenceEquals(previous, hit)) ToggleSelected(previous);
                if (hit is SceneVerlet or SceneConstraint) ToggleSelected(hit);
                return;
            }

            // Ett klick som växlar till en större Verlet markerar bara den, men först när musknappen släpps
            // utan att musen flyttats: trycker man på samma punkt för att dra det markerade dras det i stället.
            _mouseDownAt = e.Location;
            _pendingCycle = null;
            if (previous != null && !ReferenceEquals(previous, hit) && hit is SceneVerlet next)
            {
                if (_selectedVerlets.Contains(previous))
                {
                    _pendingCycle = next;
                    var startPlane = ToPlane(e.Location);
                    _drag = _selectedVerlets.Select(v => (v, PlaneOf(v.Position) - startPlane)).ToList();
                    return;
                }
                Selected = next;
            }
            // Ett klick på en Verlet som redan är markerad behåller hela markeringen, så att alla kan dras.
            else if (!(hit is SceneVerlet clicked && _selectedVerlets.Contains(clicked)))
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
            SyncComposites(); // de inre i en sammansatt Verlet följer med
            _dragMoved = true;
            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty); // så att koordinaterna i panelen följer med
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;

            // Släpptes knappen på samma punkt var det ett klick, och då växlar det till nästa större Verlet.
            bool click = Distance(new PointF(_mouseDownAt.X, _mouseDownAt.Y), e.Location) <= SamePointPixels;
            if (_pendingCycle is { } next)
            {
                _pendingCycle = null;
                if (click)
                {
                    Selected = next;
                    _drag = null;
                    if (_dragMoved) SceneChanged?.Invoke(this, EventArgs.Empty);
                    return;
                }
            }

            if (_drag != null && _dragMoved)
            {
                if (!click) _clickCycle = null; // efter ett drag är det inte längre samma punkt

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
            else if (e.KeyCode == Keys.Escape)
            {
                // Avslutar ett pågående tillägg och avmarkerar alla Verlets och constraints. Inget raderas.
                CancelPending();
                SetSelection([], [], null);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Enter && _pendingConstraint != null)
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

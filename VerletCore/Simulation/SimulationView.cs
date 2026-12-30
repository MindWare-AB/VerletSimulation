using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Kontroll som ritar en Simulation i 3D, eller i 2D med ringar och streck som i VerletEditor (<see cref="Show3D"/>), på grafikkortet med <see cref="Scene3DGpuRenderer"/>, sedd från en Camera.
    /// Går grafikkortet inte att använda ritas samma bild på processorn, med <see cref="Scene3DRenderer"/> som i VerletEditor.
    /// Texturer och vad som är skål, omslutande och fast avstånd kommer från <see cref="Scene"/>, och
    /// positionerna från simuleringen.
    /// Musdrag med vänster knapp vrider kameran, scrollhjulet zoomar och ett klick
    /// utan drag skickar strålen genom muspekaren med RayClicked. Med Shift nedtryckt vrids i stället den yttersta Verleten med
    /// allt inuti, se <see cref="SceneTurn"/>, och kameran står still. Fysiken ligger i Simulation.
    /// </summary>
    public class SimulationView : UserControl, IScene3DView
    {
        /// <summary>Simuleringen som ritas. Kan vara null, t.ex. i designern.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Simulation? Simulation { get; set; }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Camera Camera { get; } = new();

        /// <summary>Scenen som <see cref="Simulation"/> har byggts ur, med sina Verlets i samma ordning, eller null.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Scene? Scene { get; set; }

        /// <summary>Skålen, som visas som en skål också när den är tom, eller null.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SceneVerlet? Bowl { get; set; }

        /// <summary>Åt vilket håll varje kropp rör sig, så att huvudets textur pekar dit.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SceneFacing Facing { get; } = new();

        private readonly Scene3DRenderer _renderer; // på processorn, när _gpu är null
        private Scene3DGpuRenderer? _gpu;

        /// <summary>Grafikkortet som ritar vyn, eller null när processorn gör det.</summary>
        [Browsable(false)]
        public string? GraphicsCard => _gpu?.Card;

        /// <summary>Klick utan drag: strålens startpunkt och normerade riktning i världen.</summary>
        public event Action<Vector3, Vector3>? RayClicked;

        /// <summary>Hur den yttersta Verleten har vridits med Shift och musen.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SceneTurn Turn { get; } = new();

        /// <summary>Shift och musen börjar vrida den yttersta Verleten med allt inuti. Skickas innan något har flyttats.</summary>
        public event Action<SceneVerlet>? Turning;

        // Det som draget vrider med Shift, eller null när det vrider kameran, och om Turning har skickats för det.
        private SceneTurn.Target? _turning;
        private bool _turned;

        // Hur långt musen får röra sig, i pixlar, innan ett klick räknas som drag. Följer skärmens skalning, som i VerletEditor:
        // med 300 % är 4 pixlar så lite att nästan varje klick blev ett drag.
        private int DragThreshold => 4 * DeviceDpi / 96;
        private const float RotateSpeed = 0.008f; // radianer per pixel
        private Point _mouseDownAt;
        private Point _lastMouse;
        private bool _dragging;

        // Om vänster knapp trycktes ner i vyn. Öppnas fönstret av ett dubbelklick i en fildialog är knappen
        // redan nere, och rörelsen och släppet som då kommer hit är varken en dragning eller ett klick.
        private bool _pressed;

        public SimulationView()
        {
            _hold = new ModifierMove(this, BeginHold, DragTo, () => _turning = null, () => _suppressAltUp = true);
            // Dubbelbuffring och egen målning ger flimmerfri ritning.
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = ColorScheme.Background;
            _renderer = new Scene3DRenderer(this);
            Camera.Changed += Invalidate;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ClassStyle |= 0x20; // CS_OWNDC, som OpenGL behöver
                return parameters;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (DesignMode || IsAncestorSiteInDesignMode) return;
            try { _gpu = new Scene3DGpuRenderer(this, Handle); }
            catch (Exception ex) when (ex is NotSupportedException or DllNotFoundException or EntryPointNotFoundException)
            {
                System.Diagnostics.Debug.WriteLine($"3D-vyn ritas på processorn: {ex.Message}");
            }
            UseWindowsBuffer(_gpu == null);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            _gpu?.Dispose();
            _gpu = null;
            base.OnHandleDestroyed(e);
        }

        /// <summary>Grafikkortet har en egen buffert, och Windows buffert skulle läggas ovanpå bilden.</summary>
        private void UseWindowsBuffer(bool use)
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer, use);
            SetStyle(ControlStyles.Opaque, !use);
        }

        /// <summary>Om scenen ritas i 3D och inte i 2D, se <see cref="FlatScene"/>. Kameran och musen fungerar likadant i båda.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Show3D
        {
            get => _show3D;
            set
            {
                if (_show3D == value) return;
                _show3D = value;
                Invalidate();
            }
        }
        private bool _show3D = true;

        /// <summary>Om constraints för fast avstånd ritas, som cylindrar i 3D och streck i 2D. Av från början.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool ShowConstraints { get; set; }

        /// <summary>Om vinklar ritas som lila bågar vid lederna. Av från början.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool ShowAngles { get; set; }

        /// <summary>View > Show Grid 2D: xy-planet med z = 0 som ett rutnät bakom allt i scenen, i 3D, se <see cref="PlaneGrid"/>. Av från början.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowPlaneGrid { get; set { field = value; Invalidate(); } }

        /// <summary>View > Show Grid 3D: ett klotrutnät på varje Verlet som har andra Verlets inuti sig, som i editorn. Av från början.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowSphereGrids { get; set { field = value; Invalidate(); } }

        private HashSet<int> _withContents = []; // tom utan ShowSphereGrids; samlas en gång per bild

        /// <summary>Hur lång tid den senaste ritningen av scenen tog, i millisekunder.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public double LastPaintMs { get; private set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            try { PaintScene(e); }
            finally
            {
                LastPaintMs = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
        }

        private void PaintScene(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Simulation == null) return;

            _withContents = ShowSphereGrids && Scene != null
                ? [.. Scene.ContainerIds(), .. Scene.Verlets.Where(v => v.Parent != null).Select(v => v.Parent!.Value)] : [];
            var flat = _show3D ? [] : FlatScene.ShapesOf(this);
            if (ShowAngles) flat.AddRange(AngleLines());
            if (_gpu != null)
            {
                if (_gpu.Paint(flat, only2D: !_show3D)) return;
                // Grafikkortet går inte längre att använda, till exempel för att drivrutinen har bytts ut.
                _gpu.Dispose();
                _gpu = null;
                UseWindowsBuffer(true);
                Invalidate();
                return;
            }

            if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
            var g = e.Graphics;
            if (_show3D)
            {
                // Så grov som en vanlig skärmpixel får bilden bli medan något rör sig: 3 på en skärm med 288 dpi.
                _renderer.MaxCoarseness = Math.Max(2, DeviceDpi / 96);
                _renderer.Paint(g);
            }
            g.SmoothingMode = _show3D ? SmoothingMode.AntiAlias : SmoothingMode.None;
            FlatScene.Paint(g, flat);
        }

        /// <summary>
        /// Punkten i scenen, i meter, under en punkt i vyn, som SceneView.WorldAt i editorn: den ligger i planet genom origo som är
        /// vänt mot betraktaren, z = 0 från sidan.
        /// </summary>
        public Vector3 WorldAt(Point at)
        {
            var (origin, direction) = Camera.ScreenRay(at, ClientSize);
            return origin - direction * Vector3.Dot(origin, direction);
        }

        // ---- Vyn som Scene3DRenderer ritar ----

        bool IScene3DView.Shows3D => Visible && _show3D;

        float IScene3DView.PixelsPerMeter => Camera.PixelsPerMeter(ClientSize.Height);

        PointF IScene3DView.OriginOnScreen => Camera.Project(Vector3.Zero, ClientSize);

        Matrix4x4 IScene3DView.ScreenAxes => Camera.ScreenAxes;

        Vector3 IScene3DView.PositionOf(SceneVerlet verlet, int index) =>
            Simulation is { } simulation && index < simulation.Verlets.Count ? simulation.Verlets[index].Position : verlet.Position;

        Color IScene3DView.ColorOf(SceneVerlet verlet) => verlet.Color;

        bool IScene3DView.IsBowl(SceneVerlet verlet) => verlet == Bowl;

        bool IScene3DView.IsSelected(SceneVerlet verlet) => false;

        bool IScene3DView.IsSelected(SceneConstraint constraint) => false;

        bool IScene3DView.IsVisible(SceneConstraint constraint) => ShowConstraints && constraint.Type == SceneConstraintType.Distance;

        bool IScene3DView.HasGrid(SceneVerlet verlet) => _withContents.Contains(verlet.Id);

        IReadOnlyList<BackdropLine> IScene3DView.BackdropLines => ShowPlaneGrid ? PlaneGrid.LinesOf(this, Vector3.UnitY, Turn.Plane) : [];

        Quaternion IScene3DView.TurnOf(SceneVerlet verlet) => Turn.Of(verlet.Id);

        Quaternion? IScene3DView.RotationOf(SceneVerlet verlet)
        {
            if (Simulation is not { RollingBalls.Count: > 0 } simulation || Scene == null) return null;
            int index = Scene.Verlets.IndexOf(verlet);
            return index < 0 || index >= simulation.Verlets.Count ? null
                : simulation.RollingBalls.Find(b => b.Ball == simulation.Verlets[index])?.Rotation * Turn.Of(verlet.Id); // vriden före starten
        }

        float IScene3DView.YawOf(SceneVerlet verlet, IReadOnlyDictionary<int, SceneVerlet> byId) => Facing.YawOf(verlet, byId);

        /// <summary>Varje vinkel som en båge kring leden, i pixlar, från riktningen mot A till riktningen mot B, i det plan de ligger i.</summary>
        private IEnumerable<FlatShape> AngleLines()
        {
            var color = ConstraintStyle.ColorOf(SceneConstraintType.Angle);
            float width = 1.5f * DeviceDpi / 96f;
            const int segments = 10;
            var view = new SizeF(ClientSize.Width, ClientSize.Height);
            foreach (var angle in Simulation!.Constraints.OfType<AngleConstraint>())
            {
                Vector3 joint = angle.Joint.Position, u = angle.A.Position - joint, v = angle.B.Position - joint;
                float lu = u.Length(), lv = v.Length();
                if (lu < 1e-6f || lv < 1e-6f) continue;
                u /= lu;
                v /= lv;
                Vector3 side = v - u * Vector3.Dot(u, v);
                if (side.Length() < 1e-3f) // rak eller hopfälld led: bågen kan ligga åt vilket håll som helst
                    side = Vector3.Cross(u, MathF.Abs(u.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX);
                side = Vector3.Normalize(side);
                float sweep = MathF.Acos(Math.Clamp(Vector3.Dot(u, v), -1f, 1f));
                float radius = MathF.Max(angle.Joint.Radius * 1.3f, 0.3f * MathF.Min(lu, lv));
                PointF previous = default;
                for (int i = 0; i <= segments; i++)
                {
                    float t = sweep * i / segments;
                    var next = Camera.Project(joint + radius * (u * MathF.Cos(t) + side * MathF.Sin(t)), view);
                    if (i > 0) yield return FlatShape.Line(previous, next, width, color);
                    previous = next;
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _renderer.Dispose();
            base.Dispose(disposing);
        }

        // Shift, Ctrl och Alt utan musknapp: att flytta musen gör samma sak som ett drag med dem.
        private readonly ModifierMove _hold;

        private bool BeginHold(Keys keys, Point at)
        {
            BeginDrag(keys, at);
            return true;
        }

        /// <summary>Shift vrider den yttersta Verleten. Med andra tangenter, eller om scenen inte har någon, vrids kameran.</summary>
        private void BeginDrag(Keys keys, Point at)
        {
            _turning = keys == Keys.Shift ? SceneTurn.At(this, at) : null;
            _turned = false;
            _lastMouse = at;
        }

        private void TurnBy(SceneTurn.Target target, float dx, float dy)
        {
            if (Scene == null || Simulation == null) return;
            int outer = Scene.Verlets.IndexOf(target.Outer);
            if (outer < 0 || outer >= Simulation.Verlets.Count) return; // scenen har bytts ut
            if (!_turned) Turning?.Invoke(target.Outer);
            _turned = true;
            var center = Simulation.Verlets[outer].Position;
            var turn = SceneTurn.ByMouse(this, dx, dy);
            Simulation.Turn([.. Simulation.Verlets.Where((_, i) => i < Scene.Verlets.Count && target.Contents.Contains(Scene.Verlets[i].Id))], center, turn);
            // En boll som rullar minns själv hur den är vriden.
            var rolling = Simulation.RollingBalls.Select(b => Scene.Verlets[Simulation.Verlets.IndexOf(b.Ball)].Id).ToHashSet();
            Turn.Add(target.Turned.Except(rolling), center, turn);
        }

        /// <summary>Ett drag har nått <paramref name="at"/>: vrider kameran eller den yttersta Verleten.</summary>
        private void DragTo(Point at)
        {
            if (_turning is { } target) TurnBy(target, at.X - _lastMouse.X, at.Y - _lastMouse.Y);
            else
            {
                Camera.Yaw -= (at.X - _lastMouse.X) * RotateSpeed;
                Camera.Pitch += (at.Y - _lastMouse.Y) * RotateSpeed;
            }
            _lastMouse = at;
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode is not (Keys.ShiftKey or Keys.ControlKey or Keys.Menu)) _hold.Stop();
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            _hold.KeyUp();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hold.Stop();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hold.Stop();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            _suppressAltUp = false; // släpps Alt i ett annat fönster, som efter Alt+Tab, märks det inte här
            _hold.Stop();
        }

        // Sant när Alt har använts med musen, tills den släpps: då ska menyraden inte aktiveras.
        private bool _suppressAltUp;

        public override bool PreProcessMessage(ref Message msg)
        {
            const int WM_KEYUP = 0x0101, WM_SYSKEYUP = 0x0105;
            if (_suppressAltUp && msg.Msg is WM_SYSKEYUP or WM_KEYUP && ((Keys)(int)(long)msg.WParam & Keys.KeyCode) == Keys.Menu)
            {
                _suppressAltUp = false;
                _hold.Stop();
                return true;
            }
            return base.PreProcessMessage(ref msg);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            _hold.Stop();
            base.OnMouseDown(e);
            Focus(); // så att scrollhjulet når kontrollen
            if (e.Button != MouseButtons.Left) return;
            _pressed = true;
            _mouseDownAt = e.Location;
            _dragging = false;
            BeginDrag(ModifierKeys & (Keys.Shift | Keys.Control | Keys.Alt), e.Location);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_hold.MouseMove(e)) return;
            if (!_pressed || (e.Button & MouseButtons.Left) == 0) return;

            if (!_dragging &&
                (Math.Abs(e.X - _mouseDownAt.X) > DragThreshold || Math.Abs(e.Y - _mouseDownAt.Y) > DragThreshold))
                _dragging = true;

            if (_dragging) DragTo(e.Location);
            else _lastMouse = e.Location;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !_pressed) return;
            _pressed = false;

            if (!_dragging)
            {
                var (origin, direction) = Camera.ScreenRay(e.Location, new SizeF(ClientSize.Width, ClientSize.Height));
                RayClicked?.Invoke(origin, direction);
            }
            _dragging = false;
            _turning = null;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Camera.Distance *= MathF.Pow(0.9f, e.Delta / 120f);
            Invalidate();
        }
    }
}

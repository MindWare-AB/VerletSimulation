using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Dubbelbuffrad kontroll som alltid ritar en Simulation i 3D, med <see cref="Scene3DRenderer"/> som i VerletEditor, sedd
    /// från en Camera. Texturer och vad som är skål, omslutande och fast avstånd kommer från <see cref="Scene"/>, och
    /// positionerna från simuleringen.
    /// Musdrag med vänster knapp vrider kameran, scrollhjulet zoomar och ett klick
    /// utan drag skickar strålen genom muspekaren med RayClicked. Med Shift nedtryckt skickar ett drag i stället
    /// strålarna genom muspekarens förra och nya läge med ShiftDragged, och kameran står still. Fysiken ligger i Simulation.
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

        private readonly Scene3DRenderer _renderer;

        /// <summary>Klick utan drag: strålens startpunkt och normerade riktning i världen.</summary>
        public event Action<Vector3, Vector3>? RayClicked;

        /// <summary>
        /// Drag med vänster knapp medan Shift hölls nere när knappen trycktes: strålarna genom muspekarens förra och
        /// nya läge, var och en som startpunkt och normerad riktning i världen. Kameran vrids inte under ett sådant drag.
        /// </summary>
        public event Action<(Vector3 Origin, Vector3 Direction), (Vector3 Origin, Vector3 Direction)>? ShiftDragged;

        // Om Shift hölls nere när vänster knapp trycktes och någon lyssnar på ShiftDragged.
        private bool _shiftDrag;

        private const int DragThreshold = 4;     // pixlar innan ett klick räknas som drag
        private const float RotateSpeed = 0.008f; // radianer per pixel
        private Point _mouseDownAt;
        private Point _lastMouse;
        private bool _dragging;

        // Om vänster knapp trycktes ner i vyn. Öppnas fönstret av ett dubbelklick i en fildialog är knappen
        // redan nere, och rörelsen och släppet som då kommer hit är varken en dragning eller ett klick.
        private bool _pressed;

        public SimulationView()
        {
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

        /// <summary>Om constraints för fast avstånd ritas, som cylindrar. Av från början.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool ShowConstraints { get; set; }

        /// <summary>Om vinklar ritas som lila bågar vid lederna. Av från början.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool ShowAngles { get; set; }

        /// <summary>Hur lång tid den senaste ritningen av scenen tog, i millisekunder.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public double LastPaintMs { get; private set; }

        /// <summary>
        /// Körs efter att scenen har ritats, så att den som vill kan rita något ovanpå, till exempel text vid en kropp.
        /// </summary>
        public event PaintEventHandler? Painted;

        protected override void OnPaint(PaintEventArgs e)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                PaintScene(e);
                if (Simulation != null) Painted?.Invoke(this, e);
            }
            finally
            {
                LastPaintMs = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
        }

        private void PaintScene(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Simulation == null) return;

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var view = new SizeF(ClientSize.Width, ClientSize.Height);
            if (view.Width <= 0 || view.Height <= 0) return;
            // Så grov som en vanlig skärmpixel får bilden bli medan något rör sig: 3 på en skärm med 288 dpi.
            _renderer.MaxCoarseness = Math.Max(2, DeviceDpi / 96);
            _renderer.Paint(g);
            if (ShowAngles) DrawAngles(g, view);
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

        bool IScene3DView.Shows3D => Visible;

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

        bool IScene3DView.HasGrid(SceneVerlet verlet) => verlet.ShowGrid;

        float IScene3DView.YawOf(SceneVerlet verlet, IReadOnlyDictionary<int, SceneVerlet> byId) => Facing.YawOf(verlet, byId);

        /// <summary>Ritar varje vinkel som en båge kring leden, från riktningen mot A till riktningen mot B, i det plan de ligger i.</summary>
        private void DrawAngles(Graphics g, SizeF view)
        {
            const int segments = 10;
            using var pen = new Pen(ConstraintStyle.ColorOf(SceneConstraintType.Angle), 1.5f * DeviceDpi / 96f);
            var points = new PointF[segments + 1];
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
                for (int i = 0; i <= segments; i++)
                {
                    float t = sweep * i / segments;
                    points[i] = Camera.Project(joint + radius * (u * MathF.Cos(t) + side * MathF.Sin(t)), view);
                }
                g.DrawLines(pen, points);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _renderer.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus(); // så att scrollhjulet når kontrollen
            if (e.Button != MouseButtons.Left) return;
            _pressed = true;
            _mouseDownAt = e.Location;
            _lastMouse = e.Location;
            _dragging = false;
            _shiftDrag = (ModifierKeys & Keys.Shift) != 0 && ShiftDragged != null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_pressed || (e.Button & MouseButtons.Left) == 0) return;

            if (!_dragging &&
                (Math.Abs(e.X - _mouseDownAt.X) > DragThreshold || Math.Abs(e.Y - _mouseDownAt.Y) > DragThreshold))
                _dragging = true;

            if (_dragging && _shiftDrag)
            {
                var size = new SizeF(ClientSize.Width, ClientSize.Height);
                ShiftDragged?.Invoke(Camera.ScreenRay(_lastMouse, size), Camera.ScreenRay(e.Location, size));
                Invalidate();
            }
            else if (_dragging)
            {
                Camera.Yaw -= (e.X - _lastMouse.X) * RotateSpeed;
                Camera.Pitch += (e.Y - _lastMouse.Y) * RotateSpeed;
                Invalidate();
            }
            _lastMouse = e.Location;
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
            _shiftDrag = false;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Camera.Distance *= MathF.Pow(0.9f, e.Delta / 120f);
            Invalidate();
        }
    }
}

using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletSimulation
{
    /// <summary>
    /// Dubbelbuffrad kontroll som ritar en Simulation i 3D med perspektiv från en Camera.
    /// Verlets som andra Verlets ska vara inuti (t.ex. skålen) ritas som genomskinliga trådnät
    /// och alla andra som skuggade klot, sorterade bakifrån och fram.
    /// Musdrag med vänster knapp vrider kameran, scrollhjulet zoomar och ett klick
    /// utan drag skickar strålen genom muspekaren med RayClicked. Med Shift nedtryckt skickar ett drag i stället
    /// strålarna genom muspekarens förra och nya läge med ShiftDragged, och kameran står still. Fysiken ligger i Simulation.
    /// </summary>
    public class SimulationView : UserControl
    {
        /// <summary>Simuleringen som ritas. Kan vara null, t.ex. i designern.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Simulation? Simulation { get; set; }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Camera Camera { get; } = new();

        /// <summary>
        /// Verlets som andra Verlets ska vara inuti. De ritas som genomskinliga trådnät,
        /// så att det som finns inuti syns; alla andra Verlets ritas som skuggade klot.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IReadOnlySet<Verlet> Containers { get; set; } = new HashSet<Verlet>();

        /// <summary>
        /// Verlets som ritas som en ring: klotets kontur, en cirkel i Verletens färg, utan fyllning och utan trådnät,
        /// t.ex. den omslutande Verleten runt en kropp, så att den syns utan att dra streck tvärs över kroppen.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IReadOnlySet<Verlet> Rings { get; set; } = new HashSet<Verlet>();

        /// <summary>
        /// Ringar bland <see cref="Rings"/> som ritas röda i stället för i sin färg, t.ex. omslutande Verlets som
        /// överlappar en annan. Läses varje gång vyn ritas, så mängden kan ändras medan simuleringen går.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IReadOnlySet<Verlet> RedRings { get; set; } = new HashSet<Verlet>();

        /// <summary>Verlets som inte ritas alls. De är fortfarande med i simuleringen.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IReadOnlySet<Verlet> Hidden { get; set; } = new HashSet<Verlet>();

        /// <summary>
        /// Golvet: en punkt på det, t.ex. skålens botten, och hur långt det når åt var sida i meter, eller null. Det
        /// ritas inte; det är till för den som behöver veta var golvet är, t.ex. för att kontrollera startvyn.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public (Vector3 Center, float HalfLength)? Floor { get; set; }

        /// <summary>Riktning mot ljuskällan i världen: snett uppifrån, från vänster och framifrån.</summary>
        private static readonly Vector3 LightDirection = Vector3.Normalize(new Vector3(-0.4f, 0.8f, 0.45f));

        /// <summary>Klick utan drag: strålens startpunkt och normerade riktning i världen.</summary>
        public event Action<Vector3, Vector3>? RayClicked;

        /// <summary>
        /// Drag med vänster knapp medan Shift hölls nere när knappen trycktes: strålarna genom muspekarens förra och
        /// nya läge, var och en som startpunkt och normerad riktning i världen. Kameran vrids inte under ett sådant drag.
        /// </summary>
        public event Action<(Vector3 Origin, Vector3 Direction), (Vector3 Origin, Vector3 Direction)>? ShiftDragged;

        /// <summary>När vänster knapp släpps efter ett drag med Shift, se <see cref="ShiftDragged"/>.</summary>
        public event Action? ShiftDragEnded;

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
            BackColor = Color.FromArgb(20, 20, 28);
        }

        /// <summary>Om constraints för fast avstånd ritas som röda linjer. Av från början.</summary>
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

            var all = Simulation.Verlets.SelectMany(v => v.SelfAndDescendants()).Where(v => !Hidden.Contains(v)).ToList();
            var rings = all.Where(Rings.Contains).ToList();
            all.RemoveAll(Rings.Contains);
            // Behållare och genomskinliga Verlets ritas som trådnät, så att det som ligger inuti syns.
            var containers = all.Where(v => Containers.Contains(v) || v.IsTransparent).ToList();

            // Trådnätens bakre halvor ritas först, så att det som är inuti hamnar framför dem.
            foreach (var container in containers)
                DrawWireSphere(g, container, view, backHalf: true);

            // Övriga Verlets sorteras bakifrån och fram, så att närmare klot ritas ovanpå.
            var solids = all
                .Where(v => !Containers.Contains(v) && !v.IsTransparent)
                .Select(v => (verlet: v, depth: Camera.Depth(v.Position)))
                .OrderByDescending(x => x.depth);
            foreach (var (verlet, _) in solids)
                DrawShadedSphere(g, verlet, view);

            // Trådnätens främre halvor ritas ovanpå.
            foreach (var container in containers)
                DrawWireSphere(g, container, view, backHalf: false);

            // Ringarna ovanpå allt, så att de syns runt det de omsluter.
            foreach (var ring in rings)
                DrawRing(g, ring, view);

            // Constraints för fast avstånd ritas sist, som röda linjer, så att de syns genom kloten.
            // Inuti syns redan som trådnät, och utanför är bara kollisioner, så de ritas inte.
            // De är många och tar mycket av ritningstiden, så de ritas bara när de slagits på (tangenten C).
            if (ShowAngles) DrawAngles(g, view);
            if (!ShowConstraints) return;
            float width = 2f * DeviceDpi / 96f;
            using var pen = new Pen(ConstraintStyle.ColorOf(SceneConstraintType.Distance), width);
            foreach (var constraint in Simulation.Constraints.OfType<DistanceConstraint>())
            {
                if (Camera.Project(constraint.A.Position, view, out var a, out _) &&
                    Camera.Project(constraint.B.Position, view, out var b, out _))
                    g.DrawLine(pen, a, b);
            }
        }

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
                bool visible = true;
                for (int i = 0; i <= segments && visible; i++)
                {
                    float t = sweep * i / segments;
                    visible = Camera.Project(joint + radius * (u * MathF.Cos(t) + side * MathF.Sin(t)), view, out points[i], out _);
                }
                if (visible) g.DrawLines(pen, points);
            }
        }

        /// <summary>Ritar ett klot som en ring: dess kontur sett från kameran, en cirkel i Verletens färg.</summary>
        private void DrawRing(Graphics g, Verlet verlet, SizeF view)
        {
            if (!Camera.Project(verlet.Position, view, out var center, out float scale)) return;
            float r = verlet.Radius * scale;
            if (r < 1f) return;
            var color = RedRings.Contains(verlet) ? Color.Red : verlet.Color;
            if (verlet is TestBody)
            {
                // TestBody, behållaren i VerletEditors test, ska synas tydligt men inte dölja något: en bred,
                // halvgenomskinlig blå ring med en svag fyllning.
                using var fill = new SolidBrush(Color.FromArgb(28, color));
                g.FillEllipse(fill, center.X - r, center.Y - r, 2 * r, 2 * r);
                using var wide = new Pen(Color.FromArgb(140, color), 4f * DeviceDpi / 96f);
                g.DrawEllipse(wide, center.X - r, center.Y - r, 2 * r, 2 * r);
                return;
            }
            using var pen = new Pen(Color.FromArgb(200, color), 1.5f * DeviceDpi / 96f);
            g.DrawEllipse(pen, center.X - r, center.Y - r, 2 * r, 2 * r);
        }

        /// <summary>Ritar ett klot som en förritad bild av ett skuggat klot i bollens färg och storlek.</summary>
        private void DrawShadedSphere(Graphics g, Verlet verlet, SizeF view)
        {
            if (!Camera.Project(verlet.Position, view, out var center, out float scale)) return;
            int diameter = (int)MathF.Round(2f * verlet.Radius * scale);
            if (diameter < 1) return;

            var sprite = GetSphereSprite(verlet.Color, diameter, g.DpiX, g.DpiY);
            g.DrawImageUnscaled(sprite, (int)MathF.Round(center.X - diameter / 2f), (int)MathF.Round(center.Y - diameter / 2f));
        }

        // Förritade skuggade klot per färg och diameter i pixlar. Att bygga en gradientpensel för
        // varje boll i varje bildruta är för långsamt, och att skala en bild är också långsamt i
        // GDI+, så varje storlek ritas en gång och ritas sedan oskalad. Bollarna är lika stora i
        // världen och skiljer sig bara några pixlar på skärmen, så det blir få bilder.
        // Bilderna ritas om när kameran vridits så mycket att ljuspunkten flyttat sig.
        private const int MaxSprites = 300;
        private readonly Dictionary<(Color color, int diameter), Bitmap> _sprites = new();
        private PointF _spriteLight = new(float.NaN, float.NaN);

        private Bitmap GetSphereSprite(Color baseColor, int diameter, float dpiX, float dpiY)
        {
            // Ljuspunkten flyttas mot ljuskällan sett från kameran.
            var light = new PointF(Vector3.Dot(LightDirection, Camera.Right), Vector3.Dot(LightDirection, Camera.Up));
            if (MathF.Abs(light.X - _spriteLight.X) > 0.01f || MathF.Abs(light.Y - _spriteLight.Y) > 0.01f
                || _sprites.Count > MaxSprites)
            {
                ClearSprites();
                _spriteLight = light;
            }

            if (_sprites.TryGetValue((baseColor, diameter), out var sprite)) return sprite;

            sprite = new Bitmap(diameter, diameter, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            sprite.SetResolution(dpiX, dpiY); // samma upplösning som ritytan, annars skalar GDI+ ändå
            using (var g = Graphics.FromImage(sprite))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                float r = diameter / 2f;
                var rect = new RectangleF(0f, 0f, diameter, diameter);
                using var path = new GraphicsPath();
                path.AddEllipse(rect);
                using var brush = new PathGradientBrush(path)
                {
                    CenterPoint = new PointF(r + light.X * r * 0.45f, r - light.Y * r * 0.45f),
                    InterpolationColors = new ColorBlend
                    {
                        Colors = [Scale(baseColor, 0.22f), baseColor, Lighten(baseColor, 0.75f)],
                        Positions = [0f, 0.55f, 1f]
                    }
                };
                g.FillPath(brush, path);
            }

            _sprites[(baseColor, diameter)] = sprite;
            return sprite;
        }

        private void ClearSprites()
        {
            foreach (var sprite in _sprites.Values) sprite.Dispose();
            _sprites.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ClearSprites();
            base.Dispose(disposing);
        }

        /// <summary>
        /// Ritar ett klot som trådnät med breddgrader och längdgrader. Bara segment på den
        /// begärda halvan (bortom eller framför klotets mitt, sett från kameran) ritas.
        /// </summary>
        private void DrawWireSphere(Graphics g, Verlet sphere, SizeF view, bool backHalf)
        {
            const int segments = 48;
            const int step = 15; // grader mellan linjerna
            float centerDepth = Camera.Depth(sphere.Position);

            // En genomskinlig Verlet ritas i sin egen färg, en behållare i blått.
            using var pen = sphere.IsTransparent
                ? new Pen(Color.FromArgb(backHalf ? 70 : 150, sphere.Color), 1f)
                : new Pen(backHalf ? Color.FromArgb(45, 110, 150, 220)
                                   : Color.FromArgb(80, 140, 180, 255), 1f);

            // Sammanhängande segment på rätt halva samlas till polylinjer, som ritas i ett anrop var.
            var run = new List<PointF>(segments + 1);
            void FlushRun()
            {
                if (run.Count >= 2) g.DrawLines(pen, run.ToArray());
                run.Clear();
            }

            void DrawCircle(Func<float, Vector3> pointAt)
            {
                Vector3 previous = pointAt(0f);
                for (int i = 1; i <= segments; i++)
                {
                    Vector3 current = pointAt(i * 2f * MathF.PI / segments);
                    bool isBack = Camera.Depth((previous + current) / 2f) > centerDepth;
                    if (isBack == backHalf
                        && Camera.Project(previous, view, out var a, out _)
                        && Camera.Project(current, view, out var b, out _))
                    {
                        if (run.Count == 0) run.Add(a);
                        run.Add(b);
                    }
                    else
                    {
                        FlushRun();
                    }
                    previous = current;
                }
                FlushRun();
            }

            Vector3 c = sphere.Position;
            float R = sphere.Radius;

            // Breddgrader: horisontella cirklar.
            for (int lat = -90 + step; lat < 90; lat += step)
            {
                float phi = lat * MathF.PI / 180f;
                float y = R * MathF.Sin(phi);
                float rr = R * MathF.Cos(phi);
                DrawCircle(t => c + new Vector3(rr * MathF.Cos(t), y, rr * MathF.Sin(t)));
            }

            // Längdgrader: vertikala storcirklar genom polerna.
            for (int lon = 0; lon < 180; lon += step)
            {
                float theta = lon * MathF.PI / 180f;
                var dir = new Vector3(MathF.Cos(theta), 0f, MathF.Sin(theta));
                DrawCircle(t => c + R * (dir * MathF.Cos(t) + Vector3.UnitY * MathF.Sin(t)));
            }
        }

        private static Color Scale(Color c, float f) =>
            Color.FromArgb(c.A, (int)(c.R * f), (int)(c.G * f), (int)(c.B * f));

        private static Color Lighten(Color c, float f) =>
            Color.FromArgb(c.A, (int)(c.R + (255 - c.R) * f), (int)(c.G + (255 - c.G) * f), (int)(c.B + (255 - c.B) * f));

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
            else if (_shiftDrag)
            {
                ShiftDragEnded?.Invoke();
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

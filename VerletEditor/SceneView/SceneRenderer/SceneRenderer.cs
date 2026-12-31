using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Ritningen i SceneView: rutnätet, Verlets, constraints och markeringen.</summary>
    internal sealed partial class SceneRenderer : IDisposable
    {
        private readonly SceneView _owner;

        internal SceneRenderer(SceneView owner) => _owner = owner;

        private Scene3DRenderer? _scene3D; // View > Show 3D, skapas första gången det behövs

        public void Dispose() => _scene3D?.Dispose();

        // ---- Ritning ----

        internal void Paint(PaintEventArgs e)
        {
            var g = e.Graphics;
            // Utan kantutjämning: varje pixel får en av schemats rena färger, utan blandning med bakgrunden.
            g.SmoothingMode = SmoothingMode.None;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
            if (_owner.ClientSize.Width <= 0 || _owner.ClientSize.Height <= 0) return;

            // Med View > Show 3D ritas Verlets och constraints som solida former; det som är text och tecken ritas ovanpå.
            bool solid = _owner.Show3D && _owner.Scene != null;
            _withContents = _owner.ShowSphereGrids && _owner.Scene != null ? [.. _owner.Composites.CompositeIds(), .. _owner.Scene.ContainerIds()] : [];
            if (solid) (_scene3D ??= new Scene3DRenderer(new EditorScene3D(_owner))).Paint(g);
            else if (_owner.ShowPlaneGrid) DrawPlaneGrid(g);

            DrawAxes(g);
            if (_owner.Scene == null) return;

            var composites = _owner.Composites.CompositeIds();
            var inner = _owner.Composites.InnerIds();
            var containers = _owner.Scene.ContainerIds();
            containers.ExceptWith(composites); // en sammansatt Verlet ritas som en ring, inte som en behållare
            float width = LineWidth;

            // Först det som inte ingår i en sammansatt Verlet, sedan de sammansattas fyllning, och ovanpå den de inre, så
            // att det en sammansatt Verlet innehåller syns. Sist ringarna runt de sammansatta.
            if (!solid)
            {
                DrawVerlets(g, _owner.Scene.Verlets.Where(v => !inner.Contains(v.Id) && !composites.Contains(v.Id)), containers, width);
                var outer = _owner.Scene.Verlets.Where(v => composites.Contains(v.Id)).OrderByDescending(v => v.Radius).ToList();
                foreach (var v in outer.Where(v => !v.Pinned))
                    Fill(g, v, ColorScheme.VerletFill);
                DrawVerlets(g, _owner.Scene.Verlets.Where(v => inner.Contains(v.Id) && !composites.Contains(v.Id)), containers, width);
                foreach (var v in outer)
                    DrawRing(g, v, width * 1.5f, overContents: true);
            }

            // Scenens egen Verlet, Root (SceneRoot.Of), runt alla Verlets på översta nivån, ritas inte. Ritad såg den ut som
            // en Verlet som omslöt Verlets som inte hör ihop, t.ex. en fristående Verlet och en importerad kropp.

            // Constraints ritas ovanpå, alla som ett heldraget streck mellan mittpunkterna i typens färg, även inuti, som
            // går från den inre Verletens mitt till den yttres mitt i grönt. Att en Verlet är markerad påverkar inte dess
            // constraints: en constraint ritas gul bara när den själv är markerad, och de markerade ritas sist, överst.
            var byId = _owner.Scene.Verlets.ToDictionary(v => v.Id);
            var hidden = _owner.HiddenVerlets();
            // Ytor och volymer är i 2D halvgenomskinliga med kanter, så att det som är bakom och inuti syns. Ytorna ritas ovanpå volymerna.
            if (!solid)
            {
                var figures = FigureShape.Of(_owner.Scene, (v, _) => v.Position).Where(f => _owner.IsVisible(f.Figure)).OrderBy(f => _owner.Selection.IsSelectedFigure(f.Figure)).ThenBy(f => !f.Figure.IsVolume).ToList();
                Vector3 Seen(Vector3 p) => _owner.Viewport.ToScreen(p) is var at ? new(at.X, at.Y, _owner.Viewport.NearDepth(p)) : default;
                foreach (var (figure, corners) in figures)
                {
                    using var brush = new SolidBrush(ColorScheme.FillOf(figure, _owner.Selection.IsSelectedFigure(figure)));
                    foreach (var triangle in FigureShape.FacingTriangles([.. corners.Select(Seen)]))
                        g.FillPolygon(brush, triangle.Select(p => new PointF(p.X, p.Y)).ToArray());
                }
                foreach (var (figure, corners) in figures)
                {
                    bool selected = _owner.Selection.IsSelectedFigure(figure);
                    using var pen = new Pen(ColorScheme.ColorOf(figure, selected), selected ? width * 1.6f : width);
                    foreach (var (from, to) in FigureShape.Edges(corners)) g.DrawLine(pen, _owner.Viewport.ToScreen(from), _owner.Viewport.ToScreen(to));
                }
            }
            foreach (var constraint in _owner.Scene.Constraints.OrderBy(c => _owner.Selection.IsSelectedConstraint(c)))
            {
                bool selected = _owner.Selection.IsSelectedConstraint(constraint);
                if (!selected && !IsVisible(constraint)) continue;
                if (solid && constraint.Type != SceneConstraintType.Angle) continue; // ritad i 3D
                if (constraint.Joint is int at && hidden.ContainsKey(at)) continue; // vinkelns led syns inte
                if (!byId.TryGetValue(constraint.A, out var va) || !byId.TryGetValue(constraint.B, out var vb)) continue;
                using var pen = new Pen(selected ? ColorScheme.Selected : ColorOf(constraint.Type), selected ? width * 1.6f : width);
                // Vinkel: en liten båge vid ledpunkten, mellan riktningarna mot ändpunkterna.
                if (constraint.Type == SceneConstraintType.Angle)
                {
                    if (ArcOf(constraint, byId) is { } arc)
                        g.DrawArc(pen, arc.Center.X - arc.Radius, arc.Center.Y - arc.Radius, 2 * arc.Radius, 2 * arc.Radius, arc.Start, arc.Sweep);
                    continue;
                }
                g.DrawLine(pen, _owner.Viewport.ToScreen(va), _owner.Viewport.ToScreen(constraint.LineEnd(va.Position, vb.Position, id => byId.GetValueOrDefault(id)?.Position)));
            }

            // Kanterna på det markerade ritas om ovanpå constraints, som ofta går längs dem.
            if (!solid && _owner.Selection._selectedFigures.Count > 0)
            {
                using var pen = new Pen(ColorScheme.Selected, width * 1.6f);
                foreach (var (_, corners) in FigureShape.Of(_owner.Scene, (v, _) => v.Position).Where(f => _owner.Selection.IsSelectedFigure(f.Figure)))
                    foreach (var (from, to) in FigureShape.Edges(corners)) g.DrawLine(pen, _owner.Viewport.ToScreen(from), _owner.Viewport.ToScreen(to));
            }

            // Hastighetspilarna sist, ovanpå allt annat: Verlets, constraints och markeringen.
            DrawVelocities(g, composites, width);

            // Medan vyn vrids: ett svart streck från punkten som den vrids kring till muspekaren.
            if (_owner.Input.RotationLine is { } line)
            {
                var pivot = _owner.Viewport.ToScreen(line.Pivot);
                float dot = 2f * width;
                using var pen = new Pen(Color.Black, width);
                g.DrawLine(pen, pivot, line.Mouse);
                g.FillEllipse(Brushes.Black, pivot.X - dot, pivot.Y - dot, 2 * dot, 2 * dot);
            }
        }

        /// <summary>
        /// Bågen för en vinkel: kring ledpunkten, från riktningen mot den ena grannen, A, till riktningen mot den andra,
        /// B, den kortaste vägen, så att den går mellan de två grannarna. Radien är en tredjedel av avståndet till den
        /// närmaste grannen, men alltid utanför ledens ring, så att bågen syns mellan strecken mot grannarna och inte ser
        /// ut som en ring till runt leden; förut var den högst 16 pixlar. Null om en Verlet saknas, eller om en ändpunkt
        /// ligger på ledpunkten i vyn.
        /// </summary>
        internal Arc? ArcOf(SceneConstraint c, Dictionary<int, SceneVerlet> byId)
        {
            if (c.Joint is not int jointId || !byId.TryGetValue(jointId, out var joint) ||
                !byId.TryGetValue(c.A, out var va) || !byId.TryGetValue(c.B, out var vb)) return null;
            PointF j = _owner.Viewport.ToScreen(joint), a = _owner.Viewport.ToScreen(va), b = _owner.Viewport.ToScreen(vb);
            float la = MathF.Sqrt((a.X - j.X) * (a.X - j.X) + (a.Y - j.Y) * (a.Y - j.Y)), lb = MathF.Sqrt((b.X - j.X) * (b.X - j.X) + (b.Y - j.Y) * (b.Y - j.Y));
            if (la < 1f || lb < 1f) return null;
            float scale = _owner.DeviceDpi / 96f;
            float radius = MathF.Max(_owner.Viewport.ScreenRadius(joint) + 4f * scale, MathF.Min(la, lb) / 3f);
            float start = MathF.Atan2(a.Y - j.Y, a.X - j.X) * 180f / MathF.PI;
            float end = MathF.Atan2(b.Y - j.Y, b.X - j.X) * 180f / MathF.PI;
            float sweep = end - start;
            while (sweep > 180f) sweep -= 360f;
            while (sweep <= -180f) sweep += 360f;
            if (MathF.Abs(sweep) < 1f) sweep = sweep < 0f ? -1f : 1f; // syns även när strecken ligger på varandra i vyn
            return new Arc(j, radius, start, sweep);
        }

        /// <summary>Om punkten ligger på bågen, inom <paramref name="tolerance"/> pixlar.</summary>
        internal static bool OnArc(Arc arc, Point p, float tolerance)
        {
            if (MathF.Abs(SceneHitTester.Distance(arc.Center, p) - arc.Radius) > tolerance) return false;
            float angle = MathF.Atan2(p.Y - arc.Center.Y, p.X - arc.Center.X) * 180f / MathF.PI;
            float from = arc.Sweep >= 0f ? arc.Start : arc.Start + arc.Sweep;
            float offset = angle - from;
            while (offset < 0f) offset += 360f;
            while (offset >= 360f) offset -= 360f;
            float slack = arc.Radius > 0f ? tolerance / arc.Radius * 180f / MathF.PI : 0f;
            return offset <= MathF.Abs(arc.Sweep) + slack || offset >= 360f - slack;
        }

        /// <summary>
        /// Ritar Verlets: behållare först, de största längst bak, och sedan övriga, sorterade efter den dolda koordinaten.
        /// De övriga har inget i sig, är tomma, och fylls alltid, se <see cref="DrawRing"/>.
        /// </summary>
        private void DrawVerlets(Graphics g, IEnumerable<SceneVerlet> verlets, HashSet<int> containers, float width)
        {
            var list = verlets.ToList();
            foreach (var v in list.Where(v => containers.Contains(v.Id)).OrderByDescending(v => v.Radius))
                DrawRing(g, v, width);
            foreach (var v in list.Where(v => !containers.Contains(v.Id)).OrderBy(v => _owner.Viewport.NearDepth(v.Position)))
                DrawRing(g, v, 1.5f * _owner.DeviceDpi / 96f, empty: true);
        }

        /// <summary>Så långt från origo på djupet, i meter, som ringen har kommit halvvägs till den mörkaste eller ljusaste blå.</summary>
        private const float HalfShadeDepth = 1f;

        /// <summary>
        /// Ringens färg efter Verletens djup i den nuvarande vyn, räknat från scenens origo: vanligt blå där, mörkare närmare
        /// betraktaren och ljusare längre bort (<see cref="ColorScheme.VerletAt"/>). Skalan är fast, så att färgen bara ändras
        /// när Verleten själv rör sig på djupet eller vyn vrids. Förut gick den från den bortersta till den närmaste Verleten,
        /// och då bytte även det som stod still färg när något annat rörde sig. Skillnaden syns mest nära origo och tar
        /// aldrig slut längre bort.
        /// </summary>
        private Color RingColor(SceneVerlet v)
        {
            float depth = _owner.Viewport.NearDepth(v.Position) - _owner.Viewport.NearDepth(Vector3.Zero);
            return ColorScheme.VerletAt(depth / (MathF.Abs(depth) + HalfShadeDepth));
        }

        /// <summary>
        /// En Verlet med en blå ring, mörkare ju närmare betraktaren den är och ljusare ju längre bort, även när den är markerad, och klotrutnätet om det visas. En Verlet som inte är fäst
        /// (Pinned false) fylls med en ljusare blå, ColorScheme.VerletFill, och det gör också alltid en tom, utan något inuti
        /// (<paramref name="empty"/>). En fäst (Pinned true) med något inuti, som skålen, ritas bara som en ring utan fyllning. En markerad Verlet fylls gul, fäst eller inte, och behåller sin blå ring. En sammansatt Verlet
        /// ritas ovanpå det den innehåller (<paramref name="overContents"/>) och fylls därför inte här, så att innehållet
        /// syns; en som inte är fäst har redan fått sin fyllning, innan innehållet ritades. Är den markerad får den i stället en gul ring innanför den blå.
        /// </summary>
        private void DrawRing(Graphics g, SceneVerlet v, float width, bool overContents = false, bool empty = false)
        {
            var c = _owner.Viewport.ToScreen(v);
            float r = _owner.Viewport.ScreenRadius(v);
            bool selected = _owner.Selection.IsSelectedVerlet(v.Id);
            if (!overContents)
            {
                if (selected) Fill(g, v, ColorScheme.Selected);
                else if (!v.Pinned || empty) Fill(g, v, ColorScheme.VerletFill);
            }
            else if (selected)
            {
                using var inner = new Pen(ColorScheme.Selected, width);
                float ri = MathF.Max(1f, r - width);
                g.DrawEllipse(inner, c.X - ri, c.Y - ri, 2 * ri, 2 * ri);
            }
            var color = RingColor(v);
            using var pen = new Pen(color, width);
            g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
            if (HasGrid(v)) DrawSphereGrid(g, v, color, back: true);
        }

        /// <summary>Fyller en Verlet, utan ring.</summary>
        private void Fill(Graphics g, SceneVerlet v, Color color)
        {
            var c = _owner.Viewport.ToScreen(v);
            float r = _owner.Viewport.ScreenRadius(v);
            using var fill = new SolidBrush(color);
            g.FillEllipse(fill, c.X - r, c.Y - r, 2 * r, 2 * r);
        }

        /// <summary>
        /// En constraint ritas om dess typ ska visas. Att en Verlet är markerad gör inte dess constraints synliga.
        /// </summary>
        internal bool IsVisible(SceneConstraint constraint) =>
            _owner.VisibleConstraintTypes.Contains(constraint.Type);

        /// <summary>
        /// Om Verleten ritas med klotrutnät: när View > Show Grid 3D är på och den har andra Verlets inuti sig, som
        /// dess inre (Parent) eller genom en constraint för inuti. En tom Verlet är bara en boll. Gäller både 2D och 3D.
        /// </summary>
        internal bool HasGrid(SceneVerlet v) => _withContents.Contains(v.Id);

        private HashSet<int> _withContents = []; // tom när menyvalet är av; samlas en gång per bild

        /// <summary>Grader mellan breddgraderna och mellan längdgraderna i klotrutnätet.</summary>
        private const int SphereGridDegrees = 15;

        /// <summary>Punkter per helt varv på en linje i klotrutnätet.</summary>
        private const int SphereGridSegments = 72;

        /// <summary>
        /// Klotrutnätet på en Verlet, se <see cref="HasGrid"/>: breddgrader var 15:e grad och längdgrader var
        /// 15:e grad, med polerna på y-axeln, på klotets yta i scenen och vridna med kameran. Den del som vetter mot
        /// betraktaren ritas heldragen; baksidan, som syns genom en genomskinlig Verlet eller behållare, ritas svagare när
        /// <paramref name="back"/> är satt och annars inte alls, eftersom en fylld Verlet döljer den. Ritas inte när
        /// klotet är mindre än några pixlar.
        /// </summary>
        private void DrawSphereGrid(Graphics g, SceneVerlet verlet, Color color, bool back)
        {
            var viewport = _owner.Viewport;
            if (viewport.ScreenRadius(verlet) < 6f * _owner.DeviceDpi / 96f) return;
            // Ren färg utan genomskinlighet; baksidan skiljs ut genom att vara streckad.
            using var frontPen = new Pen(color, 1f * _owner.DeviceDpi / 96f);
            using var backPen = new Pen(color, 1f * _owner.DeviceDpi / 96f) { DashStyle = DashStyle.Dot };
            Vector3 center = verlet.Position;
            float radius = verlet.Radius;
            var turn = _owner.Turn.Of(verlet.Id);

            // En linje på klotet, punkt för punkt; varje bit ritas fram eller bak efter om dess mitt vetter mot betraktaren.
            void Line(Func<float, Vector3> pointAt, float from, float to)
            {
                int count = Math.Max(8, (int)MathF.Ceiling(SphereGridSegments * MathF.Abs(to - from) / (2f * MathF.PI)));
                Vector3 previous = Vector3.Transform(pointAt(from), turn);
                for (int i = 1; i <= count; i++)
                {
                    Vector3 next = Vector3.Transform(pointAt(from + (to - from) * i / count), turn);
                    bool front = viewport.ScreenAxes(previous + next).Z >= 0f; // riktningen från mitten, mot betraktaren
                    if (front || back)
                        g.DrawLine(front ? frontPen : backPen, viewport.ToScreen(center + previous * radius), viewport.ToScreen(center + next * radius));
                    previous = next;
                }
            }

            // Breddgrader: cirklar kring y-axeln, utan polerna.
            for (int latitude = -90 + SphereGridDegrees; latitude < 90; latitude += SphereGridDegrees)
            {
                float phi = latitude * MathF.PI / 180f, y = MathF.Sin(phi), ring = MathF.Cos(phi);
                Line(t => new Vector3(ring * MathF.Cos(t), y, ring * MathF.Sin(t)), 0f, 2f * MathF.PI);
            }
            // Längdgrader: halvcirklar från pol till pol.
            for (int longitude = 0; longitude < 360; longitude += SphereGridDegrees)
            {
                float lambda = longitude * MathF.PI / 180f, cos = MathF.Cos(lambda), sin = MathF.Sin(lambda);
                Line(t => new Vector3(MathF.Cos(t) * cos, MathF.Sin(t), MathF.Cos(t) * sin), -MathF.PI / 2f, MathF.PI / 2f);
            }
        }

        // ---- Färgschemat ----
        // Alla färger står i VerletCore.ColorScheme, på ett ställe: exakta, rena färger utan genomskinlighet. Verlets är
        // blå ringar, de som inte är fästa fyllda med ljusare blått, fast avstånd rött, utanför magenta, inuti grönt, vinkeln en cyan båge och rörelsen vit. Det som är
        // markerat ritas gult så länge det är markerat; en markerad Verlet fylls gul och behåller sin blå ring. Verletens egen färg (SceneVerlet.Color) används inte i editorn.

        /// <summary>Typens färg, ur <see cref="ColorScheme"/>.</summary>
        private static Color ColorOf(SceneConstraintType type) => ColorScheme.ColorOf(type);

        /// <summary>Linjebredd: 2 pixlar vid 100 % skalning, och mer vid högre DPI.</summary>
        internal float LineWidth => 2f * _owner.DeviceDpi / 96f;

        /// <summary>
        /// Hur många sekunders rörelse en hastighetspil visar: pilen är så lång i scenen som Verleten hinner på den tiden
        /// med sin fart, så att längden är i proportion till farten och följer zoomen. 1 m/s ger en pil på 0,5 m.
        /// </summary>
        internal const float VelocityArrowSeconds = 0.5f;

        /// <summary>
        /// Den lägsta fart, i m/s, som räknas som en hastighet. Bara avrundningsbrus är långsammare; en Verlet som står
        /// helt still får ingen pil.
        /// </summary>
        internal const float MinArrowSpeed = 1e-5f;

        /// <summary>Den kortaste pil som ritas, i pixlar vid 100 % skalning, så att en liten fart ändå syns.</summary>
        internal const float MinArrowPixels = 14f;

        /// <summary>
        /// En svart pil från mittpunkten av varje Verlet som innehåller inre Verlets, i riktningen den rör sig, med
        /// längden i proportion till farten, se <see cref="VelocityArrowSeconds"/>, men minst <see cref="MinArrowPixels"/>,
        /// och hastighetens x, y och z i m/s vid spetsen. Hastigheterna kommer från <see cref="SceneView.Velocities"/>;
        /// en Verlet utan hastighet, eller med en fart under <see cref="MinArrowSpeed"/>, får ingen pil. Pilen följer
        /// kamerans vridning; går hastigheten rakt mot eller från betraktaren ritas en liten ring i stället, och texten
        /// visar hela hastigheten. Ritas sist, ovanpå allt annat, och bara med View > Show Direction.
        /// </summary>
        private void DrawVelocities(Graphics g, HashSet<int> composites, float width)
        {
            if (!_owner.ShowDirection || _owner.Velocities is not { Count: > 0 } velocities || _owner.Scene == null) return;
            float scale = _owner.DeviceDpi / 96f;
            using var pen = new Pen(ColorScheme.Velocity, width) { CustomEndCap = new AdjustableArrowCap(3f, 4f, true) };
            using var brush = new SolidBrush(ColorScheme.Velocity);
            using var font = new Font(_owner.Font.FontFamily, 8f);
            foreach (var verlet in _owner.Scene.Verlets.Where(v => composites.Contains(v.Id)))
            {
                if (!velocities.TryGetValue(verlet.Id, out var velocity) || !(velocity.Length() >= MinArrowSpeed)) continue;
                var start = _owner.Viewport.ToScreen(verlet.Position);
                var tip = _owner.Viewport.ToScreen(verlet.Position + velocity * VelocityArrowSeconds);
                float dx = tip.X - start.X, dy = tip.Y - start.Y, length = MathF.Sqrt(dx * dx + dy * dy);
                // Riktningen i vyn; nästan ingen när hastigheten går rakt mot eller från betraktaren.
                bool hasDirection = length > 0.01f && length > velocity.Length() * VelocityArrowSeconds * _owner.Viewport.PixelsPerMeter * 1e-3f;
                float minLength = MinArrowPixels * scale;
                if (hasDirection && length < minLength)
                {
                    dx *= minLength / length;
                    dy *= minLength / length;
                    length = minLength;
                }
                var end = hasDirection ? new PointF(start.X + dx, start.Y + dy) : start;
                if (hasDirection)
                    g.DrawLine(pen, start, end);
                else
                {
                    // Rakt mot eller från betraktaren: en liten ring kring mittpunkten.
                    float r = 4f * scale;
                    using var ring = new Pen(ColorScheme.Velocity, width);
                    g.DrawEllipse(ring, start.X - r, start.Y - r, 2 * r, 2 * r);
                    length = 0f;
                }

                // Texten strax bortom spetsen, i pilens riktning, så att den inte ligger på pilen.
                string text = $"x {velocity.X:0.00}  y {velocity.Y:0.00}  z {velocity.Z:0.00} m/s";
                var size = g.MeasureString(text, font);
                float ux = length > 0f ? dx / length : 0f, uy = length > 0f ? dy / length : -1f;
                float gap = 6f * scale;
                // Längs varje skärmaxel: centrerad när pilen nästan är vinkelrät mot den, annars på pilens sida om spetsen.
                static float Place(float tip, float u, float extent) =>
                    MathF.Abs(u) < 0.3f ? tip - extent / 2f : u > 0f ? tip : tip - extent;
                float x = Place(end.X + ux * gap, ux, size.Width);
                float y = Place(end.Y + uy * gap, uy, size.Height);
                g.DrawString(text, font, brush, x, y);
            }
        }

        /// <summary>
        /// Axlarna x, y och z i nedre vänstra hörnet, i rött, grönt och blått, vridna som kameran, så att det syns från
        /// vilket håll scenen visas. De som pekar mot betraktaren ritas sist.
        /// </summary>
        private void DrawAxes(Graphics g)
        {
            float scale = _owner.DeviceDpi / 96f, length = 28f * scale;
            var origin = new PointF(16f * scale + length, _owner.ClientSize.Height - 16f * scale - length);
            var axes = new (Vector3 direction, string name, Color color)[]
            {
                (Vector3.UnitX, "X", ColorScheme.AxisX),
                (Vector3.UnitY, "Y", ColorScheme.AxisY),
                (Vector3.UnitZ, "Z", ColorScheme.AxisZ),
            };
            using var font = new Font(_owner.Font.FontFamily, 8f);
            foreach (var (direction, name, color) in axes.OrderBy(a => _owner.Viewport.ScreenAxes(a.direction).Z))
            {
                var s = _owner.Viewport.ScreenAxes(direction);
                var end = new PointF(origin.X + s.X * length, origin.Y - s.Y * length);
                using var pen = new Pen(color, 2f * scale);
                g.DrawLine(pen, origin, end);
                using var brush = new SolidBrush(color);
                g.DrawString(name, font, brush, origin.X + s.X * (length + 8f * scale) - 4f * scale, origin.Y - s.Y * (length + 8f * scale) - 6f * scale);
            }
        }

        /// <summary>Ett avstånd som text, t.ex. "2 m", "50 cm" eller "5 mm".</summary>
        public static string FormatMeters(float meters) =>
            meters >= 1f ? $"{meters:0.###} m" : meters >= 0.01f ? $"{meters * 100f:0.###} cm" : $"{meters * 1000f:0.###} mm";

        /// <inheritdoc cref="SceneRoot.CompositeColor"/>
        public static readonly Color CompositeColor = SceneRoot.CompositeColor;
    }
}

using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Ritningen i SceneView: rutnätet, Verlets, constraints och markeringen.</summary>
    internal sealed partial class SceneRenderer
    {
        private readonly SceneView _owner;

        internal SceneRenderer(SceneView owner) => _owner = owner;

        // ---- Ritning ----

        internal void Paint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_owner.ClientSize.Width <= 0 || _owner.ClientSize.Height <= 0) return;

            DrawAxes(g);
            if (_owner.Scene == null) return;

            var composites = _owner.Composites.CompositeIds();
            var inner = _owner.Composites.InnerIds();
            var containers = _owner.Scene.ContainerIds();
            containers.ExceptWith(composites); // en sammansatt Verlet ritas som en ring, inte som en behållare
            float width = LineWidth;

            // Först det som inte ingår i en sammansatt Verlet, sedan de inre, så att det en sammansatt
            // Verlet innehåller syns ovanpå det som ligger bakom den. Sist ringarna runt de sammansatta.
            DrawVerlets(g, _owner.Scene.Verlets.Where(v => !inner.Contains(v.Id) && !composites.Contains(v.Id)), containers, width);
            DrawVerlets(g, _owner.Scene.Verlets.Where(v => inner.Contains(v.Id) && !composites.Contains(v.Id)), containers, width);
            foreach (var v in _owner.Scene.Verlets.Where(v => composites.Contains(v.Id)).OrderByDescending(v => v.Radius))
            {
                var c = _owner.Viewport.ToScreen(v);
                float r = _owner.Viewport.ScreenRadius(v);
                var color = ColorOf(v);
                using var fill = new SolidBrush(Color.FromArgb(22, color));
                using var pen = new Pen(color, width * 1.5f);
                if (!v.Transparent) g.FillEllipse(fill, c.X - r, c.Y - r, 2 * r, 2 * r);
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
                if (v.ShowGrid) DrawSphereGrid(g, v, color, back: true);
                if (v.Heavy) DrawPin(g, c, color);
            }

            // Scenens egen ring, runt alla Verlets på översta nivån, ritas inte: den är ingen Verlet i den öppna
            // scenen, utan läggs bara till i filen när scenen sparas (SceneRoot.SaveWithRoot). Ritad såg den ut som
            // en Verlet som omslöt Verlets som inte hör ihop, t.ex. en fristående Verlet och en importerad kropp.

            // Constraints ritas ovanpå, alla som ett heldraget streck mellan mittpunkterna i typens färg.
            // Inuti går från den inre Verletens mitt till den yttres mitt, utan ring. De constraints som
            // hör till en markerad Verlet framhävs, oavsett typ: för en sammansatt Verlet även de som
            // gäller dess inre Verlets.
            var byId = _owner.Scene.Verlets.ToDictionary(v => v.Id);
            var related = RelatedIds();
            // De framhävda ritas efter de andra, och de markerade sist, så att de gula ligger överst.
            bool Related(SceneConstraint c) => related.Contains(c.A) || related.Contains(c.B) || (c.Joint is int j && related.Contains(j));
            foreach (var constraint in _owner.Scene.Constraints.OrderBy(c => _owner.Selection.IsSelectedConstraint(c) ? 2 : Related(c) ? 1 : 0))
            {
                bool selected = _owner.Selection.IsSelectedConstraint(constraint);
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
                    using var arcPen = new Pen(selected ? SelectedColor : ColorOf(constraint.Type), highlighted || selected ? width * 1.6f : width);
                    DrawArc(arcPen);
                    continue;
                }
                // Att de inre ligger inuti sin egen sammansatta Verlet syns redan på dess ring, utom när
                // den sammansatta är markerad och alla dess constraints framhävs.
                if (constraint.Type == SceneConstraintType.Inside && va.Parent == vb.Id && !highlighted) continue;
                var a = _owner.Viewport.ToScreen(va);
                var b = _owner.Viewport.ToScreen(vb);
                if (highlighted)
                {
                    using var glow = new Pen(Color.FromArgb(150, 255, 255, 255), width * 3.5f);
                    g.DrawLine(glow, a, b);
                }
                // En markerad constraint ritas gul i stället för i typens färg, så länge den är markerad.
                using var pen = new Pen(selected ? SelectedColor : ColorOf(constraint.Type), highlighted || selected ? width * 1.6f : width);
                g.DrawLine(pen, a, b);
            }

            // Första Verleten för en constraint som håller på att läggas till.
            if (_owner.Adding.Picking._pendingFirst != null && _owner.Adding.Picking._pendingConstraint is { } type)
            {
                var c = _owner.Viewport.ToScreen(_owner.Adding.Picking._pendingFirst);
                float r = _owner.Viewport.ScreenRadius(_owner.Adding.Picking._pendingFirst) + 2f * width;
                using var pen = new Pen(ColorOf(type), width * 1.5f);
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
            }
            // Ledpunkten för en vinkel som håller på att läggas till får en dubbel ring.
            if (_owner.Adding.Picking._pendingJoint != null && _owner.Adding.Picking._pendingConstraint is { } angleType)
            {
                var c = _owner.Viewport.ToScreen(_owner.Adding.Picking._pendingJoint);
                using var pen = new Pen(ColorOf(angleType), width * 1.5f);
                foreach (float extra in new[] { 2f, 4f })
                {
                    float r = _owner.Viewport.ScreenRadius(_owner.Adding.Picking._pendingJoint) + extra * width;
                    g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
                }
            }
        }

        /// <summary>
        /// Bågen för en vinkel: kring ledpunkten, från riktningen mot A till riktningen mot B den kortaste
        /// vägen, med en radie strax utanför ledpunkten och högst en bit in på de kortaste av strecken. Null
        /// om en Verlet saknas, eller om en ändpunkt ligger på ledpunkten i vyn.
        /// </summary>
        internal Arc? ArcOf(SceneConstraint c, Dictionary<int, SceneVerlet> byId)
        {
            if (c.Joint is not int jointId || !byId.TryGetValue(jointId, out var joint) ||
                !byId.TryGetValue(c.A, out var va) || !byId.TryGetValue(c.B, out var vb)) return null;
            PointF j = _owner.Viewport.ToScreen(joint), a = _owner.Viewport.ToScreen(va), b = _owner.Viewport.ToScreen(vb);
            float la = MathF.Sqrt((a.X - j.X) * (a.X - j.X) + (a.Y - j.Y) * (a.Y - j.Y)), lb = MathF.Sqrt((b.X - j.X) * (b.X - j.X) + (b.Y - j.Y) * (b.Y - j.Y));
            if (la < 1f || lb < 1f) return null;
            float scale = _owner.DeviceDpi / 96f;
            float radius = MathF.Max(_owner.Viewport.ScreenRadius(joint) + 4f * scale, MathF.Min(16f * scale, 0.45f * MathF.Min(la, lb)));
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
        /// Id för de markerade Verlets och, för en markerad sammansatt Verlet, alla dess inre. Constraints
        /// som gäller någon av dem hör till det markerade och framhävs.
        /// </summary>
        private HashSet<int> RelatedIds()
        {
            var ids = new HashSet<int>(_owner.Selection._selectedVerletIds);
            foreach (var inner in _owner.Composites.DescendantsOf(_owner.Selection._selectedVerlets)) ids.Add(inner.Id);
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
                var c = _owner.Viewport.ToScreen(v);
                float r = _owner.Viewport.ScreenRadius(v);
                var color = ColorOf(v);
                using var fill = new SolidBrush(Color.FromArgb(45, color));
                using var pen = new Pen(color, width);
                if (!v.Transparent) g.FillEllipse(fill, c.X - r, c.Y - r, 2 * r, 2 * r);
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
                if (v.ShowGrid) DrawSphereGrid(g, v, color, back: true);
                if (v.Heavy) DrawPin(g, c, color);
            }
            foreach (var v in list.Where(v => !containers.Contains(v.Id)).OrderBy(v => _owner.Viewport.NearDepth(v.Position)))
            {
                var c = _owner.Viewport.ToScreen(v);
                float r = _owner.Viewport.ScreenRadius(v);
                var color = ColorOf(v);
                if (v.Transparent)
                {
                    // Genomskinlig: bara kantlinjen, så att det som ligger inuti syns.
                    using var outline = new Pen(color, 1.5f);
                    g.DrawEllipse(outline, c.X - r, c.Y - r, 2 * r, 2 * r);
                    if (v.ShowGrid) DrawSphereGrid(g, v, color, back: true);
                    if (v.Heavy) DrawPin(g, c, color);
                    continue;
                }
                using var fill = new SolidBrush(color);
                using var pen = new Pen(Darken(color), 1.5f);
                g.FillEllipse(fill, c.X - r, c.Y - r, 2 * r, 2 * r);
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
                if (v.ShowGrid) DrawSphereGrid(g, v, IsLight(color) ? Darken(color) : Lighten(color, 0.5f), back: false);
                if (v.Heavy) DrawPin(g, c, IsLight(color) ? Color.Black : Color.White);
            }
        }

        /// <summary>
        /// En constraint ritas om dess typ ska visas, om den gäller den markerade Verleten, eller om
        /// den gäller den yttre Verleten medan constraints läggs till mot den, så att man ser vilka
        /// Verlets som redan är klickade.
        /// </summary>
        internal bool IsVisible(SceneConstraint constraint) =>
            _owner.VisibleConstraintTypes.Contains(constraint.Type) ||
            _owner.Selection.IsSelectedVerlet(constraint.A) || _owner.Selection.IsSelectedVerlet(constraint.B) ||
            (constraint.Joint is int joint && _owner.Selection.IsSelectedVerlet(joint)) ||
            (_owner.Adding.Picking._pendingFirst != null && constraint.Type == _owner.Adding.Picking._pendingConstraint && constraint.Involves(_owner.Adding.Picking._pendingFirst.Id));

        /// <summary>Grader mellan breddgraderna och mellan längdgraderna i klotrutnätet.</summary>
        private const int SphereGridDegrees = 15;

        /// <summary>Punkter per helt varv på en linje i klotrutnätet.</summary>
        private const int SphereGridSegments = 72;

        /// <summary>
        /// Klotrutnätet på en Verlet med Visa rutnät (SceneVerlet.ShowGrid): breddgrader var 15:e grad och längdgrader var
        /// 15:e grad, med polerna på y-axeln, på klotets yta i scenen och vridna med kameran. Den del som vetter mot
        /// betraktaren ritas heldragen; baksidan, som syns genom en genomskinlig Verlet eller behållare, ritas svagare när
        /// <paramref name="back"/> är satt och annars inte alls, eftersom en fylld Verlet döljer den. Ritas inte när
        /// klotet är mindre än några pixlar.
        /// </summary>
        private void DrawSphereGrid(Graphics g, SceneVerlet verlet, Color color, bool back)
        {
            var viewport = _owner.Viewport;
            if (viewport.ScreenRadius(verlet) < 6f * _owner.DeviceDpi / 96f) return;
            using var frontPen = new Pen(Color.FromArgb(170, color), 1f * _owner.DeviceDpi / 96f);
            using var backPen = new Pen(Color.FromArgb(55, color), 1f * _owner.DeviceDpi / 96f);
            Vector3 center = verlet.Position;
            float radius = verlet.Radius;

            // En linje på klotet, punkt för punkt; varje bit ritas fram eller bak efter om dess mitt vetter mot betraktaren.
            void Line(Func<float, Vector3> pointAt, float from, float to)
            {
                int count = Math.Max(8, (int)MathF.Ceiling(SphereGridSegments * MathF.Abs(to - from) / (2f * MathF.PI)));
                Vector3 previous = pointAt(from);
                for (int i = 1; i <= count; i++)
                {
                    Vector3 next = pointAt(from + (to - from) * i / count);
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

        /// <summary>Ett kors i mitten visar att Verleten är tung (Heavy) och aldrig rör sig.</summary>
        private void DrawPin(Graphics g, PointF c, Color color)
        {
            float s = 2.5f * LineWidth;
            using var pen = new Pen(color, LineWidth);
            g.DrawLine(pen, c.X - s, c.Y - s, c.X + s, c.Y + s);
            g.DrawLine(pen, c.X - s, c.Y + s, c.X + s, c.Y - s);
        }

        // ---- Färgschemat ----
        // Fast i editorn: alla Verlets blå, fast avstånd rött, utanför grönt och inuti cyan. Det som är markerat ritas gult
        // så länge det är markerat och får sin vanliga färg igen när markeringen tas bort. Verletens egen färg
        // (SceneVerlet.Color) används inte i editorn.

        /// <summary>Färgen för alla Verlets i editorn: blå.</summary>
        public static readonly Color VerletColor = Color.FromArgb(70, 150, 230);

        /// <summary>Färgen för en markerad Verlet eller constraint: gul.</summary>
        public static readonly Color SelectedColor = Color.FromArgb(255, 220, 0);

        /// <summary>Färgen för fast avstånd (fixed) i editorn: röd.</summary>
        public static readonly Color DistanceColor = Color.FromArgb(235, 70, 70);

        /// <summary>Färgen för inuti i editorn: cyan. Simuleringen ritar inte inuti som streck.</summary>
        public static readonly Color InsideColor = Color.FromArgb(0, 220, 230);

        /// <summary>Färgen för utanför i editorn: grön. Simuleringen ritar inte utanför som streck.</summary>
        public static readonly Color OutsideColor = Color.FromArgb(80, 220, 120);

        /// <summary>
        /// Färgen för en rörelse (MotionConstraint) i editorn: rosa, så att den inte förväxlas med inuti, som är cyan, eller med markeringen, som är gul;
        /// förut var den turkos.
        /// </summary>
        public static readonly Color MotionColor = Color.FromArgb(255, 110, 200);

        /// <summary>
        /// Typens färg i editorn, där alla constraints ritas heldragna: fast avstånd röd, inuti cyan, utanför grön,
        /// rörelsen rosa och vinkeln lila som i ConstraintStyle.
        /// </summary>
        private static Color ColorOf(SceneConstraintType type) => type switch
        {
            SceneConstraintType.Distance => DistanceColor,
            SceneConstraintType.Inside => InsideColor,
            SceneConstraintType.Outside => OutsideColor,
            SceneConstraintType.Motion => MotionColor,
            _ => ConstraintStyle.ColorOf(type)
        };

        /// <summary>En Verlets färg i editorn: gul när den är markerad, annars blå, oavsett dess egen färg.</summary>
        private Color ColorOf(SceneVerlet verlet) => _owner.Selection.IsSelectedVerlet(verlet.Id) ? SelectedColor : VerletColor;

        /// <summary>Linjebredd: 2 pixlar vid 100 % skalning, och mer vid högre DPI.</summary>
        internal float LineWidth => 2f * _owner.DeviceDpi / 96f;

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
                (Vector3.UnitX, "X", Color.FromArgb(230, 90, 90)),
                (Vector3.UnitY, "Y", Color.FromArgb(100, 200, 110)),
                (Vector3.UnitZ, "Z", Color.FromArgb(100, 150, 240)),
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

        private static Color Darken(Color c) => Color.FromArgb(c.A, c.R / 2, c.G / 2, c.B / 2);

        private static Color Lighten(Color c, float f) =>
            Color.FromArgb(255, (int)(c.R + (255 - c.R) * f), (int)(c.G + (255 - c.G) * f), (int)(c.B + (255 - c.B) * f));

        private static bool IsLight(Color c) => c.R * 0.3f + c.G * 0.59f + c.B * 0.11f > 150f;

        /// <inheritdoc cref="SceneRoot.CompositeColor"/>
        public static readonly Color CompositeColor = SceneRoot.CompositeColor;
    }
}

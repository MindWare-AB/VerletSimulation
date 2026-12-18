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

            DrawGrid(g);
            if (_owner.Scene == null) return;

            // TestBody under ett test i huvudfönstret, se SceneView.TestRing: en blå genomskinlig ring bakom allt annat.
            if (_owner.TestRing is { } test)
            {
                var c = _owner.Viewport.ToScreen(_owner.Viewport.PlaneOf(test.Center));
                float r = MathF.Max(2f, test.Radius * _owner.Viewport.PixelsPerMeter);
                var blue = InnerBody.InnerBodyColor;
                using var fill = new SolidBrush(Color.FromArgb(28, blue));
                using var pen = new Pen(Color.FromArgb(140, blue), LineWidth * 2f);
                g.FillEllipse(fill, c.X - r, c.Y - r, 2 * r, 2 * r);
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
            }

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
                DrawBody(g, v, _owner.Viewport.ToScreen(v), _owner.Viewport.ScreenRadius(v), width * 1.5f);

            // Scenens yttersta Body, som Verlets på översta nivån ingår i. Den ritas med den radie och position som
            // räknades ut vid senaste Iterate, och kan inte markeras här.
            if (_owner.Scene.RootBody is { } root)
            {
                var c = _owner.Viewport.ToScreen(_owner.Viewport.PlaneOf(root.Position));
                float r = MathF.Max(2f, root.Radius * _owner.Viewport.PixelsPerMeter);
                DrawBody(g, root, c, r, width);
            }

            // Constraints ritas ovanpå, alla som ett heldraget streck mellan mittpunkterna i typens färg.
            // Inuti går från den inre Verletens mitt till den yttres mitt, utan ring. De constraints som
            // hör till en markerad Verlet framhävs, oavsett typ: för en sammansatt Verlet även de som
            // gäller dess inre Verlets.
            var byId = SceneHitTester.ById(_owner.Scene);
            var related = RelatedIds();
            // De framhävda ritas sist, så att de ligger ovanpå de andra.
            bool Related(SceneConstraint c) => related.Contains(c.A) || related.Contains(c.B) || (c.Joint is int j && related.Contains(j));
            foreach (var constraint in _owner.Scene.Constraints.OrderBy(Related))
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
                    if (selected)
                    {
                        using var halo = new Pen(Color.Gold, width * (ReferenceEquals(constraint, _owner.Selection._selected) ? 3f : 2.5f));
                        DrawArc(halo);
                    }
                    using var arcPen = new Pen(ColorOf(constraint.Type), highlighted ? width * 1.6f : width);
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
                if (selected)
                {
                    // Den constraint som egenskapsfönstret visar får en bredare guldkant än övriga markerade.
                    using var halo = new Pen(Color.Gold, width * (ReferenceEquals(constraint, _owner.Selection._selected) ? 3f : 2.5f));
                    g.DrawLine(halo, a, b);
                }
                using var pen = new Pen(ColorOf(constraint.Type), highlighted ? width * 1.6f : width);
                g.DrawLine(pen, a, b);
            }

            // Varje markerad Verlet får en streckad guldring; den som panelen visar får en tjockare.
            foreach (var sel in _owner.Selection._selectedVerlets)
            {
                var c = _owner.Viewport.ToScreen(sel);
                float r = _owner.Viewport.ScreenRadius(sel) + 3f;
                using var pen = new Pen(Color.Gold, ReferenceEquals(sel, _owner.Selection._selected) ? width * 1.5f : width) { DashStyle = DashStyle.Dash };
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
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
        /// <summary>
        /// Ritar en Body som en ring. En InnerBody ritas alltid genomskinlig och blå, som <see cref="InnerBody"/>;
        /// en OuterBody, eller en sammansatt Verlet, i sin egen färg, fylld om den inte är genomskinlig.
        /// </summary>
        private void DrawBody(Graphics g, SceneVerlet v, PointF c, float r, float penWidth)
        {
            var kind = v == _owner.Scene?.RootBody || _owner.Scene == null ? v.Body : SceneBodies.KindOf(_owner.Scene, v);
            bool isInner = kind == SceneBodyKind.Inner;
            var color = isInner ? InnerBody.InnerBodyColor : v.Color;
            using var fill = new SolidBrush(Color.FromArgb(22, color));
            using var pen = new Pen(color, penWidth);
            if (!isInner && !v.Transparent) g.FillEllipse(fill, c.X - r, c.Y - r, 2 * r, 2 * r);
            g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
            if (v.Heavy) DrawPin(g, c, color);
        }

        private void DrawVerlets(Graphics g, IEnumerable<SceneVerlet> verlets, HashSet<int> containers, float width)
        {
            var list = verlets.ToList();
            foreach (var v in list.Where(v => containers.Contains(v.Id)).OrderByDescending(v => v.Radius))
            {
                var c = _owner.Viewport.ToScreen(v);
                float r = _owner.Viewport.ScreenRadius(v);
                using var fill = new SolidBrush(Color.FromArgb(45, Lighten(v.Color, 0.35f)));
                using var pen = new Pen(Lighten(v.Color, 0.6f), width);
                if (!v.Transparent) g.FillEllipse(fill, c.X - r, c.Y - r, 2 * r, 2 * r);
                g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r);
                if (v.Heavy) DrawPin(g, c, Lighten(v.Color, 0.6f));
            }
            foreach (var v in list.Where(v => !containers.Contains(v.Id)).OrderBy(v => _owner.Viewport.NearDepth(v.Position)))
            {
                var c = _owner.Viewport.ToScreen(v);
                float r = _owner.Viewport.ScreenRadius(v);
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
        internal bool IsVisible(SceneConstraint constraint) =>
            _owner.VisibleConstraintTypes.Contains(constraint.Type) ||
            _owner.Selection.IsSelectedVerlet(constraint.A) || _owner.Selection.IsSelectedVerlet(constraint.B) ||
            (constraint.Joint is int joint && _owner.Selection.IsSelectedVerlet(joint)) ||
            (_owner.Adding.Picking._pendingFirst != null && constraint.Type == _owner.Adding.Picking._pendingConstraint && constraint.Involves(_owner.Adding.Picking._pendingFirst.Id));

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
        internal float LineWidth => 2f * _owner.DeviceDpi / 96f;

        private void DrawGrid(Graphics g)
        {
            float step = _owner.Viewport.GridStep;
            var corner1 = _owner.Viewport.ToPlane(new PointF(0, 0));
            var corner2 = _owner.Viewport.ToPlane(new PointF(_owner.ClientSize.Width, _owner.ClientSize.Height));
            float minX = MathF.Min(corner1.X, corner2.X), maxX = MathF.Max(corner1.X, corner2.X);
            float minY = MathF.Min(corner1.Y, corner2.Y), maxY = MathF.Max(corner1.Y, corner2.Y);
            using var gridPen = new Pen(Color.FromArgb(38, 38, 52), 1f);
            using var majorPen = new Pen(Color.FromArgb(54, 54, 72), 1f);
            using var axisPen = new Pen(Color.FromArgb(75, 75, 100), 1.5f);

            // Var femte linje är lite ljusare, och axlarna genom origo ljusast.
            Pen PenFor(long i) => i == 0 ? axisPen : i % 5 == 0 ? majorPen : gridPen;
            for (long i = (long)MathF.Floor(minX / step); i * step <= maxX; i++)
                g.DrawLine(PenFor(i), _owner.Viewport.ToScreen(new Vector2(i * step, minY)), _owner.Viewport.ToScreen(new Vector2(i * step, maxY)));
            for (long i = (long)MathF.Floor(minY / step); i * step <= maxY; i++)
                g.DrawLine(PenFor(i), _owner.Viewport.ToScreen(new Vector2(minX, i * step)), _owner.Viewport.ToScreen(new Vector2(maxX, i * step)));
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

using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// En fylld cirkel, en ring, ett streck eller en fylld triangel, i pixlar i vyn. En cirkel har sin mitt i <paramref name="From"/>, och en triangel
    /// sitt tredje hörn i <paramref name="Third"/>. Bara en triangel kan vara genomskinlig.
    /// </summary>
    internal readonly record struct FlatShape(FlatKind Kind, PointF From, PointF To, float Radius, float Width, Color Color, PointF Third = default)
    {
        public static FlatShape Disc(PointF center, float radius, Color color) => new(FlatKind.Disc, center, center, radius, 0f, color);
        public static FlatShape Ring(PointF center, float radius, float width, Color color) => new(FlatKind.Ring, center, center, radius, width, color);
        public static FlatShape Line(PointF from, PointF to, float width, Color color) => new(FlatKind.Line, from, to, 0f, width, color);
        public static FlatShape Triangle(PointF a, PointF b, PointF c, Color color) => new(FlatKind.Triangle, a, b, 0f, 0f, color, c);
    }

    internal enum FlatKind { Disc, Ring, Line, Triangle }

    /// <summary>
    /// 2D-vyn i VerletSimulation, View > 2D: scenen som ringar och streck, med samma färger och i samma ordning som SceneRenderer i
    /// VerletEditor. Här räknas bara vad som ska ritas; det ritas av grafikkortet eller, när det inte går, av GDI+.
    /// </summary>
    internal static class FlatScene
    {
        /// <summary>Formerna i vyn, i den ordning de ska ritas.</summary>
        public static List<FlatShape> ShapesOf(IScene3DView view)
        {
            var shapes = new List<FlatShape>();
            if (view.Scene is not { } scene) return shapes;
            float dpi = view.DeviceDpi / 96f, width = 2f * dpi, scale = view.PixelsPerMeter;
            var axes = view.ScreenAxes;
            var origin = view.OriginOnScreen;

            Vector3 Turned(Vector3 p) => Vector3.Transform(p, axes);
            PointF ToScreen(Vector3 turned) => new(origin.X + turned.X * scale, origin.Y - turned.Y * scale);

            // Varje Verlets plats i skärmens axlar; z är mot betraktaren.
            var at = new Dictionary<int, Vector3>();
            var byId = new Dictionary<int, SceneVerlet>();
            for (int i = 0; i < scene.Verlets.Count; i++)
            {
                byId[scene.Verlets[i].Id] = scene.Verlets[i];
                at[scene.Verlets[i].Id] = Turned(view.PositionOf(scene.Verlets[i], i));
            }

            var composites = scene.Verlets.Where(v => v.Parent != null).Select(v => v.Parent!.Value).ToHashSet();
            var containers = scene.ContainerIds();
            containers.UnionWith(scene.Verlets.Where(view.IsBowl).Select(v => v.Id));
            containers.ExceptWith(composites);

            // Först det som inte ingår i en sammansatt Verlet, sedan de sammansattas fyllning och ovanpå den det som är i dem.
            // Sist ringarna runt de sammansatta.
            Verlets(scene.Verlets.Where(v => v.Parent == null && !composites.Contains(v.Id)));
            var outer = scene.Verlets.Where(v => composites.Contains(v.Id)).OrderByDescending(v => v.Radius).ToList();
            foreach (var v in outer.Where(v => !v.Pinned)) Fill(v);
            Verlets(scene.Verlets.Where(v => v.Parent != null && !composites.Contains(v.Id)));
            foreach (var v in outer) Ring(v, width * 1.5f);

            var figures = FigureShape.Of(scene, view.PositionOf).Where(f => view.IsVisible(f.Figure)).OrderBy(f => !f.Figure.IsVolume).ToList(); // ytorna ovanpå volymerna
            foreach (var (figure, corners) in figures)
                foreach (var t in FigureShape.FacingTriangles([.. corners.Select(Turned)]))
                    shapes.Add(FlatShape.Triangle(ToScreen(t[0]), ToScreen(t[1]), ToScreen(t[2]), ColorScheme.FillOf(figure)));
            foreach (var (figure, corners) in figures)
                foreach (var (from, to) in FigureShape.Edges(corners))
                    shapes.Add(FlatShape.Line(ToScreen(Turned(from)), ToScreen(Turned(to)), width, ColorScheme.ColorOf(figure)));

            foreach (var c in scene.Constraints)
                if (c.Type != SceneConstraintType.Angle && view.IsVisible(c) && at.TryGetValue(c.A, out var a) && at.TryGetValue(c.B, out var b))
                    shapes.Add(FlatShape.Line(ToScreen(a), ToScreen(c.LineEnd(a, b, id => at.TryGetValue(id, out var p) ? p : null)), width, ColorScheme.ColorOf(c.Type)));
            return shapes;

            // Behållare först, de största längst bak, och sedan de andra, de närmaste sist.
            void Verlets(IEnumerable<SceneVerlet> verlets)
            {
                var list = verlets.ToList();
                foreach (var v in list.Where(v => containers.Contains(v.Id)).OrderByDescending(v => v.Radius))
                {
                    if (!v.Pinned) Fill(v);
                    Ring(v, width);
                }
                foreach (var v in list.Where(v => !containers.Contains(v.Id)).OrderBy(v => at[v.Id].Z))
                {
                    Fill(v);
                    Ring(v, 1.5f * dpi);
                }
            }

            void Fill(SceneVerlet v) => shapes.Add(FlatShape.Disc(ToScreen(at[v.Id]), v.Radius * scale, ColorScheme.VerletFill));

            void Ring(SceneVerlet v, float ringWidth)
            {
                // Mörkare närmare betraktaren än origo och ljusare längre bort; halvvägs på 1 meter.
                float depth = at[v.Id].Z;
                var color = ColorScheme.VerletAt(depth / (MathF.Abs(depth) + 1f));
                shapes.Add(FlatShape.Ring(ToScreen(at[v.Id]), v.Radius * scale, ringWidth, color));
                if (view.HasGrid(v) && v.Radius * scale >= 6f * dpi) Grid(v, color, dpi);
            }

            // Klotrutnätet: bredd- och längdgrader var 15:e grad, med polerna på y-axeln. Baksidan är streckad.
            void Grid(SceneVerlet v, Color color, float lineWidth)
            {
                const int steps = 24, around = 72;
                var turn = view.TurnOf(v);
                for (int i = 1; i < steps / 2; i++)
                {
                    float phi = MathF.PI * (i / (steps / 2f) - 0.5f);
                    Curve(t => new Vector3(MathF.Cos(phi) * MathF.Cos(t), MathF.Sin(phi), MathF.Cos(phi) * MathF.Sin(t)), 0f, MathF.Tau, around);
                }
                for (int i = 0; i < steps; i++)
                {
                    float lambda = MathF.Tau * i / steps;
                    Curve(t => new Vector3(MathF.Cos(t) * MathF.Cos(lambda), MathF.Sin(t), MathF.Cos(t) * MathF.Sin(lambda)), -MathF.PI / 2f, MathF.PI / 2f, around / 2);
                }

                void Curve(Func<float, Vector3> pointAt, float from, float to, int count)
                {
                    var previous = Turned(Vector3.Transform(pointAt(from), turn));
                    for (int i = 1; i <= count; i++)
                    {
                        var next = Turned(Vector3.Transform(pointAt(from + (to - from) * i / count), turn));
                        if (previous.Z + next.Z >= 0f || i % 2 == 0)
                            shapes.Add(FlatShape.Line(ToScreen(at[v.Id] + previous * v.Radius), ToScreen(at[v.Id] + next * v.Radius), lineWidth, color));
                        previous = next;
                    }
                }
            }
        }

        /// <summary>Ritar formerna med GDI+, när grafikkortet inte går att använda.</summary>
        public static void Paint(Graphics g, IEnumerable<FlatShape> shapes)
        {
            foreach (var s in shapes)
            {
                var box = new RectangleF(s.From.X - s.Radius, s.From.Y - s.Radius, 2f * s.Radius, 2f * s.Radius);
                if (s.Kind == FlatKind.Disc)
                {
                    using var brush = new SolidBrush(s.Color);
                    g.FillEllipse(brush, box);
                    continue;
                }
                if (s.Kind == FlatKind.Triangle)
                {
                    using var brush = new SolidBrush(s.Color);
                    g.FillPolygon(brush, [s.From, s.To, s.Third]);
                    continue;
                }
                using var pen = new Pen(s.Color, s.Width) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                if (s.Kind == FlatKind.Ring) g.DrawEllipse(pen, box);
                else g.DrawLine(pen, s.From, s.To);
            }
        }
    }
}

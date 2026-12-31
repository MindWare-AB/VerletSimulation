using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Vad som finns under en punkt på skärmen i SceneView: en Verlet, en constraint, en yta eller inget.</summary>
    internal sealed class SceneHitTester
    {
        private readonly SceneView _owner;

        internal SceneHitTester(SceneView owner) => _owner = owner;

        private const float HandlePixels = 8f; // hur nära en behållares kant eller mitt, eller en linje, ett klick måste vara

        // ---- Träff ----

        /// <summary>
        /// Verleten under muspekaren för att välja en Verlet till en constraint, eller för att ta den
        /// dolda koordinaten: en fylld Verlet som pekaren är på, annars den minsta behållaren pekaren är inuti.
        /// </summary>
        internal SceneVerlet? VerletAt(Point screen)
        {
            if (_owner.Scene == null) return null;
            var containers = PickableContainers();
            return SolidAt(screen, containers)
                ?? _owner.Scene.Verlets
                    .Where(v => containers.Contains(v.Id) && Distance(_owner.Viewport.ToScreen(v), screen) <= _owner.Viewport.ScreenRadius(v))
                    .OrderBy(v => v.Radius)
                    .FirstOrDefault();
        }

        /// <summary>
        /// Behållare som kan klickas på: inte de inre i en sammansatt Verlet, och inte de sammansatta,
        /// som i stället klickas på som fyllda Verlets var som helst innanför ringen.
        /// </summary>
        private HashSet<int> PickableContainers()
        {
            var containers = _owner.Scene!.ContainerIds();
            containers.ExceptWith(_owner.Composites.CompositeIds());
            containers.ExceptWith(_owner.Composites.InnerIds());
            return containers;
        }

        /// <summary>
        /// Den fyllda Verlet som pekaren är på, den närmaste först. Ligger en träffad Verlet helt inuti en
        /// annan träffad i vyn, till exempel en sammansatt Verlet i en stor Verlet, går den inre före, så
        /// att den går att klicka på. De inre i en sammansatta Verlet kan inte träffas.
        /// </summary>
        private SceneVerlet? SolidAt(Point screen, HashSet<int> containers)
        {
            var inner = _owner.Composites.InnerIds();
            var hits = _owner.Scene!.Verlets
                .Where(v => !containers.Contains(v.Id) && !inner.Contains(v.Id) && Distance(_owner.Viewport.ToScreen(v), screen) <= _owner.Viewport.ScreenRadius(v))
                .OrderByDescending(v => _owner.Viewport.NearDepth(v.Position))
                .ToList();
            bool Encloses(SceneVerlet outer, SceneVerlet v) => !ReferenceEquals(outer, v) && outer.Radius > v.Radius &&
                Vector2.Distance(_owner.Viewport.PlaneOf(outer.Position), _owner.Viewport.PlaneOf(v.Position)) + v.Radius <= outer.Radius;
            return hits.FirstOrDefault(h => !hits.Any(other => Encloses(h, other))) ?? hits.FirstOrDefault();
        }

        /// <summary>Det som ett klick markerar: det första i <see cref="ObjectsAt"/>, eller null på en tom plats.</summary>
        internal object? HitTest(Point screen) => ObjectsAt(screen).FirstOrDefault();

        /// <summary>
        /// Det som klick på punkten kan markera, i den ordning som nya klick på samma ställe går igenom det, se CycleClick:
        /// constraints vars streck eller vinkelbåge punkten ligger på eller nära, det närmaste först, och bara dem. Finns ingen
        /// constraint där är det Verletarna som innehåller punkten: de tomma först, och sedan de med något inuti sig, som skålen, den
        /// innersta och minsta först och sedan utåt. En yta eller volym kommer efter Verletarna, men före dem som den ligger i, som annars
        /// skulle täcka den. Tomt om det inte finns något. Bara det som syns räknas.
        /// </summary>
        internal List<object> ObjectsAt(Point screen)
        {
            if (_owner.Scene == null) return [];
            var byId = _owner.Scene.Verlets.ToDictionary(v => v.Id);
            float tolerance = MathF.Max(HandlePixels * 0.75f, _owner.Renderer.LineWidth * 2f);
            var hidden = _owner.HiddenVerlets();
            var visible = _owner.Scene.Constraints
                .Where(c => (_owner.Selection.IsSelectedConstraint(c) || _owner.Renderer.IsVisible(c)) &&
                    (c.Joint is int at ? !hidden.ContainsKey(at) : hidden.GetValueOrDefault(c.A, c.A) != hidden.GetValueOrDefault(c.B, c.B) || c.A == c.B));

            var constraints = new List<(SceneConstraint c, float distance)>();
            foreach (var c in visible)
            {
                // Vinkel: på bågen vid ledpunkten.
                if (c.Type == SceneConstraintType.Angle)
                {
                    if (_owner.Renderer.ArcOf(c, byId) is { } arc && SceneRenderer.OnArc(arc, screen, tolerance)) constraints.Add((c, 0f));
                    continue;
                }
                // Övriga: på strecket mellan mittpunkterna.
                if (!byId.TryGetValue(c.A, out var va) || !byId.TryGetValue(c.B, out var vb)) continue;
                PointF a = _owner.Viewport.ToScreen(va), b = _owner.Viewport.ToScreen(c.LineEnd(va.Position, vb.Position, id => byId.GetValueOrDefault(id)?.Position));
                float distance = DistanceToSegment(screen, a, b);
                if (distance <= tolerance) constraints.Add((c, distance));
            }

            if (constraints.Count > 0) return [.. constraints.OrderBy(h => h.distance).Select(h => h.c)];

            // Tomma Verlets går före dem som har något inuti sig.
            var hollow = _owner.Scene.ContainerIds();
            hollow.UnionWith(_owner.Composites.CompositeIds());
            hollow.UnionWith(_owner.Scene.Verlets.Where(v => v.Enclosing).Select(v => v.Id));
            hollow.ExceptWith(hidden.Values); // det som är i dem syns inte, så de är som tomma
            List<object> objects = [.. VerletsContaining(screen).OrderBy(v => hollow.Contains(v.Id))];
            foreach (var figure in FiguresAt(screen, tolerance, hidden))
            {
                int around = objects.FindIndex(o => o is SceneVerlet v && hollow.Contains(v.Id) && SceneComposites.ContentsOf(_owner.Scene, [v.Id]).IsSupersetOf(figure.Corners));
                objects.Insert(around < 0 ? objects.Count : around, figure);
            }
            return objects;
        }

        /// <summary>
        /// Ytorna (Surface) och volymerna (Volume) under en punkt, den närmast betraktaren först. En volym är där den närmaste av dess fyra
        /// trianglar är. Kanten räknas också, så att en yta som ses rakt från sidan går att klicka på.
        /// </summary>
        private List<SceneFigure> FiguresAt(Point screen, float tolerance, IReadOnlyDictionary<int, int> hidden)
        {
            const float SameDepth = 1e-3f; // en yta som är en sida på en volym går före den, som i 3D
            var hits = new List<(SceneFigure figure, float depth)>();
            foreach (var (figure, corners) in FigureShape.Of(_owner.Scene!, (v, _) => v.Position, hidden))
            {
                float? nearest = null;
                foreach (var t in FigureShape.Triangles(corners))
                {
                    // Triangeln i bilden: hörnen i pixlar, utan djup. Djupet räknas med hörnens andelar i punkten.
                    Vector3 Flat(Vector3 corner) => _owner.Viewport.ToScreen(corner) is var p ? new(p.X, p.Y, 0f) : default;
                    var (point, shares) = SurfaceConstraint.Closest(new Vector3(screen.X, screen.Y, 0f), Flat(t[0]), Flat(t[1]), Flat(t[2]));
                    if (Distance(new PointF(point.X, point.Y), screen) > tolerance) continue;
                    float depth = Vector3.Dot(shares, new Vector3(_owner.Viewport.NearDepth(t[0]), _owner.Viewport.NearDepth(t[1]), _owner.Viewport.NearDepth(t[2])));
                    nearest = MathF.Max(nearest ?? float.NegativeInfinity, depth);
                }
                if (nearest is { } at) hits.Add((figure, figure.IsVolume ? at - SameDepth : at));
            }
            return [.. hits.OrderByDescending(h => h.depth).Select(h => h.figure)];
        }

        /// <summary>
        /// Rörelsen (en constraint av typen Motion) för kroppen under punkten, för Alt-klick: den innersta Verlet som
        /// innehåller punkten och är en av kroppens leder, dess omslutande Verlet eller en Verlet inuti den, eller null om
        /// punkten inte är på någon kropp med en rörelse.
        /// </summary>
        internal SceneConstraint? MotionAt(Point screen)
        {
            if (_owner.Scene is not { } scene) return null;
            var motions = scene.Constraints.Where(c => c.Type == SceneConstraintType.Motion).ToList();
            if (motions.Count == 0) return null;
            foreach (var verlet in VerletsContaining(screen))
            {
                // Verleten själv och dess föräldrar utåt; en ring av föräldrar bryts.
                var seen = new HashSet<int>();
                for (var at = verlet; at != null && seen.Add(at.Id); at = at.Parent is int p ? scene.Find(p) : null)
                {
                    int id = at.Id;
                    if (motions.FirstOrDefault(m => m.A == id || (m.Joints?.ContainsValue(id) ?? false)) is { } motion) return motion;
                }
            }
            return null;
        }

        /// <summary>
        /// Alla Verlets som innehåller punkten i vyn, den innersta och minsta först, och vid samma storlek den
        /// vars yta är närmast betraktaren just där (SurfaceDepth), så att två Verlets som nästan täcker varandra, som
        /// höfterna, båda går att välja: på samma djup är det den vars mitt är närmast punkten. Ett klick
        /// markerar den innersta och nya klick på samma punkt går utåt, en nivå i taget,
        /// tills även den omslutande Verleten och de Verlets den ligger i nås. De inre i en sammansatt Verlet, till
        /// exempel lederna i en importerad kropp, räknas också.
        /// </summary>
        internal List<SceneVerlet> VerletsContaining(Point screen)
        {
            if (_owner.Scene == null) return [];
            var hidden = _owner.HiddenVerlets();
            return _owner.Scene.Verlets
                .Where(v => !hidden.ContainsKey(v.Id) && Distance(_owner.Viewport.ToScreen(v), screen) <= _owner.Viewport.ScreenRadius(v))
                .OrderBy(v => v.Radius)
                .ThenByDescending(v => SurfaceDepth(v, screen))
                .ToList();
        }

        /// <summary>Djupet, mot betraktaren, för Verletens yta under en punkt innanför dess ring.</summary>
        private float SurfaceDepth(SceneVerlet v, Point screen)
        {
            float d = Distance(_owner.Viewport.ToScreen(v), screen) / _owner.Viewport.PixelsPerMeter;
            return _owner.Viewport.NearDepth(v.Position) + MathF.Sqrt(MathF.Max(0f, v.Radius * v.Radius - d * d));
        }

        internal static float Distance(PointF a, Point b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        private static float DistanceToSegment(Point p, PointF a, PointF b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float lengthSquared = dx * dx + dy * dy;
            float t = lengthSquared > 0f ? Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lengthSquared, 0f, 1f) : 0f;
            return Distance(new PointF(a.X + t * dx, a.Y + t * dy), p);
        }
    }
}

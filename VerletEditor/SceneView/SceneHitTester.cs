using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Vad som finns under en punkt på skärmen i SceneView: en Verlet, en constraint eller inget.</summary>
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
        /// Allt som ligger under punkten, i den ordning som klick på samma ställe markerar det, se CycleClick:
        /// <list type="number">
        /// <item>Tomma Verlets som innehåller punkten, alltså de som inte har något inuti sig, till exempel en led. En sådan
        /// Verlet går alltid före en constraint, även där ett streck går över den.</item>
        /// <item>Constraints vars streck eller vinkelbåge punkten ligger på eller nära, det närmaste först. Alla synliga
        /// constraints räknas, även inside-streck inuti en omslutande eller sammansatt Verlet och constraints mellan
        /// lederna i en kropp.</item>
        /// <item>Verlets med något inuti sig, som skålen och en omslutande Verlet, den innersta och minsta först och sedan
        /// utåt. De kommer efter strecken, som annars aldrig gick att klicka på, eftersom nästan allt ligger i dem.</item>
        /// </list>
        /// Undantaget är alldeles vid mitten av en Verlet med något inuti sig: finns ingen tom Verlet under punkten går den
        /// före strecken, och streck som slutar där kommer sist, så att även den kan dras.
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

            var onLine = new List<(SceneConstraint c, float distance)>();
            var atEnd = new List<(SceneConstraint c, float distance)>();
            foreach (var c in visible)
            {
                // Vinkel: på bågen vid ledpunkten. Är bågen liten i vyn ligger den nära ledens mitt, och där går leden före.
                if (c.Type == SceneConstraintType.Angle)
                {
                    if (_owner.Renderer.ArcOf(c, byId) is { } arc && SceneRenderer.OnArc(arc, screen, tolerance))
                    {
                        bool nearJoint = c.Joint is int jointId && byId.TryGetValue(jointId, out var joint) &&
                            Distance(_owner.Viewport.ToScreen(joint), screen) <= EndZone(joint, tolerance);
                        (nearJoint ? atEnd : onLine).Add((c, 0f));
                    }
                    continue;
                }
                // Övriga: på strecket mellan mittpunkterna.
                if (!byId.TryGetValue(c.A, out var va) || !byId.TryGetValue(c.B, out var vb)) continue;
                PointF a = _owner.Viewport.ToScreen(va), b = _owner.Viewport.ToScreen(vb);
                float distance = DistanceToSegment(screen, a, b);
                if (distance > tolerance) continue;
                bool nearEnd = Distance(a, screen) <= EndZone(va, tolerance) || Distance(b, screen) <= EndZone(vb, tolerance);
                (nearEnd ? atEnd : onLine).Add((c, distance));
            }

            var verlets = VerletsContaining(screen);
            var result = new List<object>();
            // Tomma Verlets går före alla streck.
            var hollow = _owner.Scene.ContainerIds();
            hollow.UnionWith(_owner.Composites.CompositeIds());
            hollow.UnionWith(_owner.Scene.Verlets.Where(v => v.Enclosing).Select(v => v.Id));
            hollow.ExceptWith(hidden.Values); // det som är i dem syns inte, så de är som tomma
            result.AddRange(verlets.Where(v => !hollow.Contains(v.Id)));
            if (result.Count > 0)
            {
                result.AddRange(onLine.Concat(atEnd).OrderBy(h => h.distance).Select(h => h.c));
                result.AddRange(verlets.Where(v => hollow.Contains(v.Id)));
                return result;
            }
            // Alldeles vid mitten av den innersta Verleten går den före alla streck, även ett streck mellan andra Verlets
            // som råkar gå där, så att en led alltid kan tas tag i och dras.
            if (verlets.Count > 0 && Distance(_owner.Viewport.ToScreen(verlets[0]), screen) <= EndZone(verlets[0], tolerance))
            {
                result.Add(verlets[0]);
                verlets.RemoveAt(0);
            }
            result.AddRange(onLine.OrderBy(h => h.distance).Select(h => h.c));
            result.AddRange(verlets);
            result.AddRange(atEnd.OrderBy(h => h.distance).Select(h => h.c));
            return result;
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

        /// <summary>
        /// Området runt en Verlets mitt där ett klick på ett constraint-streck tar Verleten före strecket. Det är litet,
        /// högst tre gånger träffavståndet, även för en stor Verlet, så att ett inside-streck som går till en stor
        /// omslutande Verlets mitt går att klicka på nästan hela vägen.
        /// </summary>
        private float EndZone(SceneVerlet verlet, float tolerance) =>
            MathF.Max(2f * tolerance, MathF.Min(_owner.Viewport.ScreenRadius(verlet) * 0.4f, 3f * tolerance));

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

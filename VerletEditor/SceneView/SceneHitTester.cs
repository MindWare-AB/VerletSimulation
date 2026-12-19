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

        /// <summary>
        /// Det som ett klick markerar. Först synliga constraint-streck, även där de går över Verlets, så att
        /// en constraint mellan två Verlets som nuddar varandra går att markera. Nära ändarna, alltså nära
        /// Verletens mitt, går Verleten före, så att den fortfarande går att markera och dra. Sedan den
        /// innersta och minsta Verlet som innehåller punkten, även en inre Verlet i en sammansatt Verlet, så att ett
        /// klick på en behållares yta utanför de inre markerar behållaren; ett nytt klick på samma punkt går vidare
        /// till nästa nivå utåt, se CycleClick.
        /// </summary>
        internal object? HitTest(Point screen)
        {
            if (_owner.Scene == null) return null;
            var inner = _owner.Composites.InnerIds();
            var byId = _owner.Scene.Verlets.ToDictionary(v => v.Id);
            float tolerance = MathF.Max(HandlePixels * 0.75f, _owner.Renderer.LineWidth * 2f);
            // Constraints inuti en sammansatt Verlet kan inte markeras, bara den sammansatta själv.
            var visible = _owner.Scene.Constraints
                .Where(c => !SceneComposites.IsInternal(c, inner) && (_owner.Selection.IsSelectedConstraint(c) || _owner.Renderer.IsVisible(c)))
                .Reverse().ToList();

            var composites = _owner.Composites.CompositeIds();
            // Innanför ringen på en sammansatt Verlet är det den som träffas, så att den alltid går att dra,
            // även där dess egna constraints ritas.
            bool InsideComposite(SceneVerlet v) => composites.Contains(v.Id) && Distance(_owner.Viewport.ToScreen(v), screen) <= _owner.Viewport.ScreenRadius(v);

            // Alla constraints, även inuti, träffas på strecket mellan mittpunkterna.
            foreach (var c in visible)
            {
                // Vinkel: på bågen vid ledpunkten.
                if (c.Type == SceneConstraintType.Angle)
                {
                    if (_owner.Renderer.ArcOf(c, byId) is { } arc && SceneRenderer.OnArc(arc, screen, tolerance) &&
                        !(byId.TryGetValue(c.Joint!.Value, out var joint) && InsideComposite(joint)))
                        return c;
                    continue;
                }
                if (!byId.TryGetValue(c.A, out var va) || !byId.TryGetValue(c.B, out var vb)) continue;
                PointF a = _owner.Viewport.ToScreen(va), b = _owner.Viewport.ToScreen(vb);
                if (DistanceToSegment(screen, a, b) > tolerance) continue;
                if (Distance(a, screen) <= EndZone(va, tolerance) || Distance(b, screen) <= EndZone(vb, tolerance)) continue;
                if (InsideComposite(va) || InsideComposite(vb)) continue;
                return c;
            }

            // Sedan den innersta och minsta Verlet som innehåller punkten, även en inre Verlet, en behållare eller en sammansatt.
            return VerletsContaining(screen).FirstOrDefault();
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
        /// närmaste, så att ett klick markerar den innersta och nya klick på samma punkt går utåt, en nivå i taget,
        /// tills även den omslutande Verleten och de Verlets den ligger i nås. De inre i en sammansatt Verlet, till
        /// exempel lederna i en importerad kropp, räknas också.
        /// </summary>
        internal List<SceneVerlet> VerletsContaining(Point screen)
        {
            if (_owner.Scene == null) return [];
            return _owner.Scene.Verlets
                .Where(v => Distance(_owner.Viewport.ToScreen(v), screen) <= _owner.Viewport.ScreenRadius(v))
                .OrderBy(v => v.Radius)
                .ThenByDescending(v => _owner.Viewport.NearDepth(v.Position))
                .ToList();
        }

        /// <summary>Området runt en Verlets mitt där ett klick på ett constraint-streck tar Verleten i stället.</summary>
        private float EndZone(SceneVerlet verlet, float tolerance) => MathF.Max(2f * tolerance, _owner.Viewport.ScreenRadius(verlet) * 0.4f);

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

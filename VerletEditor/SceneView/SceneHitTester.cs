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
        /// dolda koordinaten: en fylld Verlet som pekaren är på, annars den minsta behållaren pekaren är inuti, och
        /// sist scenens yttersta Body, om pekaren är inom dess radie.
        /// </summary>
        internal SceneVerlet? VerletAt(Point screen)
        {
            if (_owner.Scene == null) return null;
            var containers = PickableContainers();
            return SolidAt(screen, containers)
                ?? _owner.Scene.Verlets
                    .Where(v => containers.Contains(v.Id) && Distance(_owner.Viewport.ToScreen(v), screen) <= _owner.Viewport.ScreenRadius(v))
                    .OrderBy(v => v.Radius)
                    .FirstOrDefault()
                ?? (_owner.Scene.RootBody is { } root && Distance(_owner.Viewport.ToScreen(root), screen) <= _owner.Viewport.ScreenRadius(root) ? root : null);
        }

        /// <summary>
        /// Scenens Verlets efter id, med scenens yttersta Body, som constraints också kan peka på, se
        /// <see cref="VerletCore.Scene.Find"/>.
        /// </summary>
        internal static Dictionary<int, SceneVerlet> ById(VerletCore.Scene scene)
        {
            var byId = scene.Verlets.ToDictionary(v => v.Id);
            if (scene.RootBody is { } root) byId.TryAdd(root.Id, root);
            return byId;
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
        /// minsta Verlet som innehåller punkten, så att ett klick på en behållares yta utanför de inre
        /// markerar behållaren; ett nytt klick på samma punkt går vidare till nästa större, se CycleClick.
        /// </summary>
        internal object? HitTest(Point screen)
        {
            if (_owner.Scene == null) return null;
            var inner = _owner.Composites.InnerIds();
            var byId = SceneHitTester.ById(_owner.Scene);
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

            // Sedan den minsta Verlet som innehåller punkten, även en behållare eller en sammansatt Verlet.
            return VerletsContaining(screen).FirstOrDefault();
        }

        /// <summary>
        /// Alla Verlets som innehåller punkten i vyn, den minsta först, och vid samma storlek den närmaste.
        /// De inre i en sammansatt Verlet räknas inte; där är det den sammansatta som innehåller punkten.
        /// Scenens yttersta Body kommer sist, om punkten är inom dess radie, eftersom alla andra ligger i den:
        /// ett klick som inte träffar någon Verlet i den markerar den.
        /// </summary>
        internal List<SceneVerlet> VerletsContaining(Point screen)
        {
            if (_owner.Scene == null) return [];
            var inner = _owner.Composites.InnerIds();
            var result = _owner.Scene.Verlets
                .Where(v => !inner.Contains(v.Id) && Contains(v))
                .OrderBy(v => v.Radius)
                .ThenByDescending(v => _owner.Viewport.NearDepth(v.Position))
                .ToList();
            if (_owner.Scene.RootBody is { } root && Contains(root)) result.Add(root);
            return result;

            bool Contains(SceneVerlet v) => Distance(_owner.Viewport.ToScreen(v), screen) <= _owner.Viewport.ScreenRadius(v);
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

using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Den minsta eller största storlek som en Verlet kan ha enligt sina constraints, för Verlet > Resize i editorn. Har den något
    /// inuti sig är det den minsta som rymmer allt; annars den största som inte går in i de Verlets den ska vara utanför,
    /// och som ryms i dem den ligger inuti. Bara Verletens egen mitt och radie ändras.
    /// </summary>
    public static class SceneResize
    {
        /// <summary>
        /// Mitten och radien, om det är den minsta (annars den största), och om mitten hölls kvar, därför att Verleten har ett
        /// fast avstånd eller en vinkel, eller därför att en flytt skulle ge den obegränsat med plats.
        /// </summary>
        public sealed record Size(Vector3 Center, float Radius, bool Smallest, bool CenterKept);

        /// <summary>
        /// Räknar ut storleken, utan att ändra scenen. Radien är 0 eller mindre om det inte finns någon plats. Null om inget
        /// begränsar Verletens storlek.
        /// </summary>
        public static Size? Find(Scene scene, SceneVerlet verlet)
        {
            var byId = scene.Verlets.ToDictionary(v => v.Id);
            List<SceneVerlet> Others(IEnumerable<int> ids) =>
                [.. ids.Distinct().Where(id => id != verlet.Id && byId.ContainsKey(id)).Select(id => byId[id])];
            var inside = scene.Constraints.Where(c => c.Type == SceneConstraintType.Inside).ToList();

            // Ett fast avstånd eller en vinkel gäller mittpunkten, som därför inte får flyttas.
            bool keep = scene.Constraints.Any(c => c.Type is SceneConstraintType.Distance or SceneConstraintType.Angle && c.Involves(verlet.Id));

            var contents = Others(inside.Where(c => c.B == verlet.Id).Select(c => c.A)
                                        .Concat(scene.Verlets.Where(v => v.Parent == verlet.Id).Select(v => v.Id)));
            if (contents.Count > 0)
            {
                if (!keep)
                {
                    var (center, radius) = SceneRoot.Enclosing(contents);
                    return new Size(center, radius, true, false);
                }
                return new Size(verlet.Position, contents.Max(v => Vector3.Distance(verlet.Position, v.Position) + v.Radius), true, true);
            }

            var obstacles = Others(scene.Constraints.Where(c => c.Type == SceneConstraintType.Outside && c.Involves(verlet.Id))
                                                    .Select(c => c.A == verlet.Id ? c.B : c.A));
            var containers = Others(inside.Where(c => c.A == verlet.Id).Select(c => c.B).Concat(verlet.Parent is int p ? [p] : []));
            if (obstacles.Count == 0 && containers.Count == 0) return null;
            return Largest(verlet.Position, obstacles, containers, keep);
        }

        private static Size Largest(Vector3 at, List<SceneVerlet> obstacles, List<SceneVerlet> containers, bool keep)
        {
            var solid = obstacles.Select(v => (v.Position, v.Radius)).ToArray();
            var around = containers.Select(v => (v.Position, v.Radius)).ToArray();
            // Den största radien med mitten i c: avståndet till närmaste yta, negativt om c ligger i ett hinder eller utanför.
            float Room(Vector3 c)
            {
                float room = float.PositiveInfinity;
                foreach (var (position, radius) in solid) room = MathF.Min(room, Vector3.Distance(c, position) - radius);
                foreach (var (position, radius) in around) room = MathF.Min(room, radius - Vector3.Distance(c, position));
                return room;
            }
            // Lite under det uträknade, så att en avrundning inte får ytorna att gå in i varandra.
            Size Result(Vector3 c, bool kept) => new(c, Room(c) * (1f - 1e-6f), false, kept);
            if (keep) return Result(at, true);

            // Ligger allt i ett plan, som i editorns vyer, stannar mitten i det.
            var points = solid.Concat(around).Select(s => s.Position).Append(at).ToList();
            var free = new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ }
                .Where(axis => points.Max(q => Vector3.Dot(q, axis)) - points.Min(q => Vector3.Dot(q, axis)) > 1e-4f).ToArray();
            if (free.Length == 0) return Result(at, false);

            if (around.Length == 0)
            {
                // Utan något runt om finns en största bara om hindren omger platsen. Hamnar mitten utanför dem är det
                // obegränsat, och då växer Verleten där den är.
                var middle = solid.Aggregate(Vector3.Zero, (sum, s) => sum + s.Position) / solid.Length;
                float extent = solid.Max(s => Vector3.Distance(middle, s.Position));
                var found = Climb(at, 0.05f * MathF.Max(extent, 1e-3f), free, Room, c => Vector3.Distance(c, middle) > extent);
                return found is { } c ? Result(c, false) : Result(at, true);
            }

            // Överallt i den minsta som Verleten ligger i: ett rutnät av platser, och de bästa av dem förfinas.
            var (origin, reach) = around.MinBy(s => s.Radius);
            const int half = 6;
            var starts = new List<Vector3> { origin };
            foreach (var axis in free)
                starts = [.. starts.SelectMany(s => Enumerable.Range(-half, 2 * half + 1).Select(i => s + axis * (reach * i / half)))];
            // En låst axel har samma värde som Verleten.
            foreach (var axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ }.Except(free))
                starts = [.. starts.Select(s => s + axis * Vector3.Dot(at - s, axis))];
            float step = reach / half;
            Vector3 best = Climb(at, 0.1f * step, free, Room, _ => false)!.Value;
            foreach (var start in starts.OrderByDescending(Room).Take(16))
            {
                var c = Climb(start, step, free, Room, _ => false)!.Value;
                // Platsen där Verleten redan är behålls om den är lika bra.
                if (Room(c) > Room(best) + 1e-4f * reach) best = c;
            }
            return Result(best, false);
        }

        /// <summary>
        /// Går från <paramref name="from"/> till en punkt där det inte blir mer plats åt något håll: provar slumpvisa riktningar, i
        /// en fast följd så att svaret alltid blir detsamma, med allt kortare steg. Null om vägen lämnar området.
        /// </summary>
        private static Vector3? Climb(Vector3 from, float step, Vector3[] axes, Func<Vector3, float> room, Func<Vector3, bool> outside)
        {
            var random = new Random(12345);
            var at = from;
            float best = room(at), smallest = step * 1e-6f;
            for (int failed = 0; step > smallest;)
            {
                var direction = Vector3.Zero;
                foreach (var axis in axes) direction += axis * (float)(random.NextDouble() * 2 - 1);
                var next = at + direction * step;
                float value = room(next);
                if (value > best)
                {
                    (at, best, failed) = (next, value, 0);
                    if (outside(at)) return null;
                }
                else if (++failed >= 60)
                {
                    step *= 0.6f;
                    failed = 0;
                }
            }
            return at;
        }
    }
}

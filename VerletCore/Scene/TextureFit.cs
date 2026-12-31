using System.Numerics;

namespace VerletCore
{
    /// <summary>Räknar ut den <see cref="SceneVerlet.TextureScale"/> som passar en Verlet med något inuti.</summary>
    public static class TextureFit
    {
        private const float Smallest = 0.1f;

        /// <summary>
        /// Den största skalan, avrundad nedåt till hundradelar, som gör att klotet med texturen aldrig sticker ut utanför Verletarna inuti. Det är
        /// de som stöter i skålen, så klotet får bara nå så långt som de gör i den riktning där de når kortast: för tre i en triangel rakt ut från
        /// den. Det är 1 utan något inuti, för en pinnad Verlet, som skålen, och för en omslutande runt en gubbe, som ändrar form när han går.
        /// </summary>
        public static float ScaleFor(Scene scene, SceneVerlet verlet)
        {
            if (verlet.Pinned || verlet.Enclosing || !(verlet.Radius > 0f)) return 1f;
            var childrenOf = scene.Verlets.Where(v => v.Parent != null).ToLookup(v => v.Parent!.Value);
            var empty = new List<(Vector3 Offset, float Radius)>();
            var seen = new HashSet<int> { verlet.Id };
            void Add(SceneVerlet outer)
            {
                foreach (var v in childrenOf[outer.Id])
                {
                    if (!seen.Add(v.Id)) continue;
                    if (childrenOf[v.Id].Any()) Add(v);
                    else empty.Add((v.Position - verlet.Position, v.Radius));
                }
            }
            Add(verlet);
            if (empty.Count == 0) return 1f;

            // Hur långt Verletarna når från mitten i en riktning. Den minsta söks först bland jämnt spridda riktningar, sedan allt närmare den bästa.
            float Reach(Vector3 direction) => empty.Max(e => Vector3.Dot(e.Offset, direction) + e.Radius);
            const int Directions = 1000;
            var best = Vector3.UnitY;
            float reach = Reach(best);
            for (int i = 0; i < Directions; i++)
            {
                float y = 1f - (2f * i + 1f) / Directions, ring = MathF.Sqrt(1f - y * y), angle = i * MathF.PI * (3f - MathF.Sqrt(5f));
                Try(new Vector3(ring * MathF.Cos(angle), y, ring * MathF.Sin(angle)));
            }
            for (float step = 0.1f; step > 1e-5f;)
            {
                var side = Vector3.Normalize(Vector3.Cross(best, MathF.Abs(best.X) < 0.7f ? Vector3.UnitX : Vector3.UnitY));
                var up = Vector3.Cross(best, side);
                var from = best;
                bool closer = false;
                for (int k = 0; k < 12; k++)
                {
                    var (sin, cos) = MathF.SinCos(k * MathF.PI / 6f);
                    closer |= Try(Vector3.Normalize(from + step * (cos * side + sin * up)));
                }
                if (!closer) step /= 2f;
            }
            return Math.Clamp(MathF.Floor(100f * reach / verlet.Radius + 1e-3f) / 100f, Smallest, 1f);

            bool Try(Vector3 direction)
            {
                float r = Reach(direction);
                if (r >= reach) return false;
                (best, reach) = (direction, r);
                return true;
            }
        }
    }
}

using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Var scenens sidor ligger. En sida går mellan mitten på fyra Verlets, men ytan ligger utanför dem, så långt ut som de når, så att den
    /// täcker dem i stället för att skära igenom dem. Där flera sidor möts i en Verlet får de samma hörn, så att en kub blir hel.
    /// </summary>
    public static class SideShape
    {
        /// <summary>Ytan ligger lite längre ut än klotens radie, så att de inte sticker fram som prickar där de rör vid den.</summary>
        private const float Margin = 1.01f;

        /// <summary>
        /// De sidor som syns, med sina fyra hörn i scenens axlar och i samma ordning som <see cref="SceneSide.Corners"/>. En sida vars alla hörn är med i
        /// <paramref name="hidden"/>, se <see cref="Scene.HiddenInside"/>, är inte med.
        /// </summary>
        public static List<(SceneSide Side, Vector3[] Corners)> Of(Scene scene, Func<SceneVerlet, int, Vector3> positionOf, IReadOnlyDictionary<int, int>? hidden = null)
        {
            var shapes = new List<(SceneSide, Vector3[])>();
            if (scene.Sides.Count == 0) return shapes;
            var used = scene.Sides.SelectMany(s => s.Corners).ToHashSet();
            var at = new Dictionary<int, (Vector3 Position, float Radius)>();
            for (int i = 0; i < scene.Verlets.Count; i++)
                if (scene.Verlets[i] is var v && used.Contains(v.Id)) at[v.Id] = (positionOf(v, i), v.Radius);

            // Riktningarna ut från sidorna som möts i varje Verlet.
            var normals = new Dictionary<int, List<Vector3>>();
            var sides = scene.Sides.Where(s => s.Corners.Count == SceneSide.CornerCount && s.Corners.All(at.ContainsKey)).ToList();
            foreach (var side in sides)
            {
                var c = side.Corners;
                var normal = NormalOf(at[c[0]].Position, at[c[1]].Position, at[c[2]].Position, at[c[3]].Position);
                foreach (int id in c)
                {
                    if (!normals.TryGetValue(id, out var list)) normals[id] = list = [];
                    list.Add(normal);
                }
            }
            var corners = normals.ToDictionary(n => n.Key, n => at[n.Key].Position + Outward(n.Value, at[n.Key].Radius * Margin));
            foreach (var side in sides)
                if (hidden == null || !side.Corners.All(hidden.ContainsKey)) shapes.Add((side, [.. side.Corners.Select(id => corners[id])]));
            return shapes;
        }

        /// <summary>Riktningen ut från sidan med hörnen i ordning medurs, sedda från utsidan, eller noll om den inte har någon yta.</summary>
        public static Vector3 NormalOf(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var normal = Vector3.Cross(d - b, c - a);
            float length = normal.Length();
            return length > 1e-12f ? normal / length : Vector3.Zero;
        }

        /// <summary>
        /// Hur långt hörnet flyttas ut från Verletens mitt för att ligga <paramref name="radius"/> ut längs varje normal: i en kub en radie i x, en i y
        /// och en i z. Det är den kortaste flytten som stämmer bäst, med minsta kvadratmetoden, eftersom det kan vara fler sidor än tre.
        /// </summary>
        private static Vector3 Outward(List<Vector3> normals, float radius)
        {
            const float Tiny = 1e-3f; // så att det finns en lösning även för en ensam sida
            Vector3 sum = Vector3.Zero, x = new(Tiny, 0f, 0f), y = new(0f, Tiny, 0f), z = new(0f, 0f, Tiny);
            foreach (var n in normals)
            {
                sum += n;
                x += n * n.X;
                y += n * n.Y;
                z += n * n.Z;
            }
            float determinant = Vector3.Dot(x, Vector3.Cross(y, z));
            if (!(determinant > 0f)) return Vector3.Zero;
            var move = new Vector3(Vector3.Dot(sum, Vector3.Cross(y, z)), Vector3.Dot(sum, Vector3.Cross(z, x)), Vector3.Dot(sum, Vector3.Cross(x, y))) / determinant;
            float length = move.Length();
            const float Longest = 3f; // en mycket spetsig kant ska inte sticka ut hur långt som helst
            return move * radius * (length > Longest ? Longest / length : 1f);
        }

        /// <summary>De två trianglarna som sidan ritas med: hörn 0, 1, 2 och 0, 2, 3.</summary>
        public static (FlatTriangle First, FlatTriangle Second) Triangles(IReadOnlyList<Vector3> corners) =>
            (new FlatTriangle(corners[0], corners[1], corners[2]), new FlatTriangle(corners[0], corners[2], corners[3]));

        /// <summary>Djupet, z, för sidan i punkten (x, y), eller null om den inte är där.</summary>
        public static float? DepthAt(IReadOnlyList<Vector3> corners, float x, float y)
        {
            var (first, second) = Triangles(corners);
            float? depth = first.Contains(x, y, out _, out _, out float z) ? z : null;
            return second.Contains(x, y, out _, out _, out z) && !(depth > z) ? z : depth;
        }
    }
}

using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Var scenens sidor ligger: varje hörn är i mitten av sin Verlet, som i <see cref="PlaneConstraint"/>. Verletarna i hörnen sticker därför
    /// ut på båda sidor om ytan. Sidor som möts i en Verlet får samma hörn, så att en kub blir hel.
    /// </summary>
    public static class SideShape
    {
        /// <summary>
        /// De sidor som syns, med sina fyra hörn i scenens axlar och i samma ordning som <see cref="SceneSide.Corners"/>. En sida vars alla hörn är med i
        /// <paramref name="hidden"/>, se <see cref="Scene.HiddenInside"/>, är inte med.
        /// </summary>
        public static List<(SceneSide Side, Vector3[] Corners)> Of(Scene scene, Func<SceneVerlet, int, Vector3> positionOf, IReadOnlyDictionary<int, int>? hidden = null)
        {
            var shapes = new List<(SceneSide, Vector3[])>();
            if (scene.Sides.Count == 0) return shapes;
            var at = new Dictionary<int, Vector3>();
            var used = scene.Sides.SelectMany(s => s.Corners).ToHashSet();
            for (int i = 0; i < scene.Verlets.Count; i++)
                if (scene.Verlets[i] is var v && used.Contains(v.Id)) at[v.Id] = positionOf(v, i);
            foreach (var side in scene.Sides)
                if (side.Corners.Count == SceneSide.CornerCount && side.Corners.All(at.ContainsKey) && (hidden == null || !side.Corners.All(hidden.ContainsKey)))
                    shapes.Add((side, [.. side.Corners.Select(id => at[id])]));
            return shapes;
        }

        /// <summary>Riktningen ut från sidan med hörnen i ordning medurs, sedda från utsidan, eller noll om den inte har någon yta.</summary>
        public static Vector3 NormalOf(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var normal = Vector3.Cross(d - b, c - a);
            float length = normal.Length();
            return length > 1e-12f ? normal / length : Vector3.Zero;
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

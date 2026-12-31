using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Var scenens ytor och volymer ligger: varje hörn är i mitten av sin Verlet, som i <see cref="SurfaceConstraint"/>. Verletarna i hörnen sticker
    /// därför ut på båda sidor om ytan. Ytor som möts i två Verlets får samma kant.
    /// </summary>
    public static class FigureShape
    {
        /// <summary>
        /// De ytor och volymer som syns, med sina hörn i scenens axlar och i samma ordning som <see cref="SceneFigure.Corners"/>. En vars alla hörn är
        /// med i <paramref name="hidden"/>, se <see cref="Scene.HiddenInside"/>, är inte med.
        /// </summary>
        public static List<(SceneFigure Figure, Vector3[] Corners)> Of(Scene scene, Func<SceneVerlet, int, Vector3> positionOf, IReadOnlyDictionary<int, int>? hidden = null)
        {
            var shapes = new List<(SceneFigure, Vector3[])>();
            if (scene.Figures.Count == 0) return shapes;
            var at = new Dictionary<int, Vector3>();
            var used = scene.Figures.SelectMany(f => f.Corners).ToHashSet();
            for (int i = 0; i < scene.Verlets.Count; i++)
                if (scene.Verlets[i] is var v && used.Contains(v.Id)) at[v.Id] = positionOf(v, i);
            foreach (var figure in scene.Figures)
                if (figure.Corners.All(at.ContainsKey) && (hidden == null || !figure.Corners.All(hidden.ContainsKey)))
                    shapes.Add((figure, [.. figure.Corners.Select(id => at[id])]));
            return shapes;
        }

        /// <summary>Riktningen ut från triangeln med hörnen i ordning medurs, sedda från utsidan, eller noll om den inte har någon yta.</summary>
        public static Vector3 NormalOf(Vector3 a, Vector3 b, Vector3 c)
        {
            var normal = Vector3.Cross(c - a, b - a);
            float length = normal.Length();
            return length > 1e-12f ? normal / length : Vector3.Zero;
        }

        /// <summary>
        /// Trianglarna som ytan eller volymen ritas med, var och en med hörnen medurs sedda från utsidan: ytan själv, eller volymens fyra. Hörnen är
        /// platser eller id, i samma ordning som <see cref="SceneFigure.Corners"/>.
        /// </summary>
        public static IEnumerable<T[]> Triangles<T>(IReadOnlyList<T> c) =>
            c.Count == SceneFigure.VolumeCorners ? [[c[0], c[1], c[2]], [c[0], c[2], c[3]], [c[0], c[3], c[1]], [c[1], c[3], c[2]]] : [[.. c]];

        /// <summary>
        /// De trianglar som täcker ytan eller volymen i 2D, var och en en gång, så att en halvgenomskinlig fyllning blir lika tät överallt: ytan
        /// själv, eller de av volymens som är vända mot betraktaren. Hörnen är på skärmen, med z mot betraktaren i valfri skala.
        /// </summary>
        public static IEnumerable<Vector3[]> FacingTriangles(Vector3[] corners) => corners.Length != SceneFigure.VolumeCorners ? [corners]
            : Triangles(corners).Where(t =>
            {
                var normal = Vector3.Cross(t[1] - t[0], t[2] - t[0]);
                // Det fjärde hörnet är på insidan. Vilket det är behövs inte: de tre andra ligger i planet och ger noll.
                float inwards = corners.Sum(c => Vector3.Dot(normal, c - t[0]));
                return normal.Z * inwards < 0f;
            });

        /// <summary>Kanterna: ett streck mellan varje par av hörn, tre för en yta och sex för en volym.</summary>
        public static IEnumerable<(Vector3 From, Vector3 To)> Edges(Vector3[] corners) =>
            corners.SelectMany((from, i) => corners.Skip(i + 1).Select(to => (from, to)));
    }
}

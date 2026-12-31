using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Formerna i en scen, klot, cylindrar, skålar och trianglar, i skärmens axlar, och det som är gemensamt för hur de ser ut. Används av både
    /// <see cref="Scene3DRenderer"/>, som ritar på processorn, och <see cref="Scene3DGpuRenderer"/>, som ritar på grafikkortet.
    /// </summary>
    internal sealed class Scene3DShapes(IScene3DView owner)
    {
        /// <summary>Cylinderns radie i varje ände, som andel av klotets radie där, så att klotet syns som en led.</summary>
        public const float CylinderShare = 0.7f;

        /// <summary>Ett klot (B == A) eller en rak, avsmalnande cylinder från A till B, i skärmens axlar: z mot betraktaren.</summary>
        public readonly record struct Solid(Vector3 A, Vector3 B, float RadiusA, float RadiusB, Vector3 Color, bool IsSphere, bool Shadow, bool Grid = false, Skin? Skin = null, Coat? Coat = null, Axes Turn = default);

        /// <summary>Hur ett klots rutnät är vridet: dess x- och z-axel i scenen. Har klotet en textur är det texturens axlar.</summary>
        public readonly record struct Axes(Vector3 Right, Vector3 Front)
        {
            /// <summary>En riktning i scenen, räknad i klotets egna axlar.</summary>
            public Vector3 Own(Vector3 n) => new(Vector3.Dot(n, Right), Vector3.Dot(n, Vector3.Cross(Front, Right)), Vector3.Dot(n, Front));
        }

        /// <summary>
        /// En textur på en cylinder: bildens mitt ligger i riktningen <paramref name="Front"/> från axeln, åt höger på bilden är mot
        /// <paramref name="Right"/>, och bilden upprepas <paramref name="Repeat"/> gånger från A till B. En markerad är gulaktig.
        /// </summary>
        public sealed record Skin(SceneTexture Texture, Vector3 Front, Vector3 Right, float Repeat, bool Selected);

        /// <summary>En textur på ett klot, som upprepas <paramref name="Repeat"/> gånger runt det och är vriden med kroppen: <paramref name="Right"/> och <paramref name="Front"/> är bildens x- och z-axel i scenen, se <see cref="CoatAt"/> och <see cref="SceneFacing"/>.</summary>
        public sealed record Coat(SceneTexture Texture, float Repeat, bool Selected, Vector3 Right, Vector3 Front);

        /// <summary>Ett genomskinligt klot runt en kropp, eller en skål som visas urskuren, med bara den bortre halvan.</summary>
        public readonly record struct Shell(Vector3 Center, float Radius, Vector3 Color, bool Selected, bool Grid, Coat? Coat, Axes Turn);

        private readonly IScene3DView _owner = owner;
        private Matrix4x4 _toScreenAxes;

        public List<Solid> Solids { get; } = [];
        /// <summary>
        /// En triangel, som är en yta eller en av en volyms fyra, med sina tre hörn i skärmens axlar: det vid bildens överkant, det nedre högra och
        /// det nedre vänstra. Den syns från båda hållen.
        /// </summary>
        public sealed record Face(Vector3[] Corners, Vector3 Color, SceneTexture? Texture, bool Selected);

        public List<Face> Faces { get; } = [];
        public List<Shell> Bowls { get; } = [];
        public List<Shell> Glass { get; } = [];

        private Vector3 ToScreenAxes(Vector3 p) => Vector3.Transform(p, _toScreenAxes);

        /// <summary>
        /// Formerna i scenen. En Verlet är ett klot. En behållare eller en sammansatt Verlet skulle dölja det som är i den:
        /// är den fäst, som skålen, ritas bara dess bortre halva, och annars är den som tunt glas. Är den inte genomskinlig (SceneVerlet.IsTransparent)
        /// är den ett vanligt klot, och det som är i den ritas inte. Fast avstånd och de andra
        /// constraints ritas när deras typ visas, de andra som tunna trådar; vinkelns båge ritas i 2D ovanpå.
        /// </summary>
        public void Collect(Scene scene, Matrix4x4 toScreenAxes, float pixelsPerMeter)
        {
            _toScreenAxes = toScreenAxes;
            Solids.Clear();
            Faces.Clear();
            Bowls.Clear();
            Glass.Clear();
            var hollow = scene.ContainerIds();
            hollow.UnionWith(scene.Verlets.Where(v => v.Parent != null).Select(v => v.Parent!.Value));
            hollow.UnionWith(scene.Verlets.Where(v => v.Enclosing || _owner.IsBowl(v)).Select(v => v.Id));

            hollow.ExceptWith(scene.Verlets.Where(v => !v.IsTransparent).Select(v => v.Id));
            var hidden = scene.HiddenInside();

            var at = new Dictionary<int, Vector3>();
            var byId = new Dictionary<int, SceneVerlet>();
            foreach (var v in scene.Verlets) byId[v.Id] = v;
            for (int i = 0; i < scene.Verlets.Count; i++)
            {
                var v = scene.Verlets[i];
                Vector3 position = at[v.Id] = ToScreenAxes(_owner.PositionOf(v, i));
                if (hidden.ContainsKey(v.Id)) continue;
                bool selected = _owner.IsSelected(v);
                var color = Linear(selected ? ColorScheme.Selected : _owner.ColorOf(v));
                bool grid = _owner.HasGrid(v);
                // Bilden går från pol till pol och ett helt antal gånger runt, så att den behåller sina proportioner vid ekvatorn.
                var coat = v.Texture != null && SceneTexture.Get(v.Texture) is { } texture
                    ? CoatOf(v, texture, selected) : null;
                var own = _owner.TurnOf(v);
                var turn = coat != null ? new Axes(coat.Right, coat.Front) : new Axes(Vector3.Transform(Vector3.UnitX, own), Vector3.Transform(Vector3.UnitZ, own));
                if (!hollow.Contains(v.Id)) Solids.Add(new Solid(position, position, v.DrawnRadius, v.DrawnRadius, color, true, true, grid, Coat: coat, Turn: turn));
                else if (v.Pinned) Bowls.Add(new Shell(position, v.DrawnRadius, selected ? color : Linear(ColorScheme.Bowl3D), selected, grid, coat, turn));
                else Glass.Add(new Shell(position, v.DrawnRadius, color, selected, grid, coat, turn));
            }

            Coat CoatOf(SceneVerlet v, SceneTexture texture, bool selected)
            {
                var turn = _owner.RotationOf(v) ?? _owner.TurnOf(v) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, _owner.YawOf(v, byId));
                return new Coat(texture, MathF.Max(1f, MathF.Round(2f * texture.Height / texture.Width)), selected,
                    Vector3.Transform(Vector3.UnitX, turn), Vector3.Transform(Vector3.UnitZ, turn));
            }

            float thread = 0.75f * _owner.DeviceDpi / 96f / pixelsPerMeter;
            // Ett fast avstånd längs kanten på en yta eller volym är också en tråd, om det inte har en egen bild; cylindern skulle täcka ytan.
            var edges = scene.Figures.Where(_owner.IsVisible).SelectMany(f => f.Corners.SelectMany(a => f.Corners.Where(b => a < b).Select(b => (a, b)))).ToHashSet();
            foreach (var c in scene.Constraints)
            {
                bool selected = _owner.IsSelected(c);
                if (c.Type == SceneConstraintType.Angle || (!selected && !_owner.IsVisible(c))) continue;
                if (!at.TryGetValue(c.A, out var a) || !at.TryGetValue(c.B, out var b)) continue;
                b = c.LineEnd(a, b, id => at.TryGetValue(id, out var p) ? p : null);
                if (Vector3.DistanceSquared(a, b) < 1e-12f) continue;
                if (hidden.GetValueOrDefault(c.A, c.A) == hidden.GetValueOrDefault(c.B, c.B)) continue; // helt inuti samma
                var color = Linear(selected ? ColorScheme.Selected : ColorScheme.ColorOf(c.Type));
                bool cylinder = c.Type == SceneConstraintType.Distance && (c.Texture != null || !edges.Contains((Math.Min(c.A, c.B), Math.Max(c.A, c.B))));
                // En ihålig Verlet, som skålen eller ringen runt en kropp, har inget klot att fästa i; där blir änden en tråd.
                float End(int id) => cylinder && !hollow.Contains(id) ? MathF.Max(thread, byId[id].Radius * CylinderShare) : thread;
                float radiusA = End(c.A), radiusB = End(c.B);
                var skin = cylinder && c.Texture != null && SceneTexture.Get(c.Texture) is { } texture
                    ? SkinOf(texture, Vector3.Normalize(b - a), c.Distance ?? Vector3.Distance(a, b), (radiusA + radiusB) / 2f, selected) : null;
                Solids.Add(new Solid(a, b, radiusA, radiusB, color, false, cylinder, Skin: skin));
            }

            // Där flera har samma tre hörn, som en yta på en volym, ritas bara en: ytan framför volymen, och den markerade framför de andra.
            var drawn = new HashSet<(int, int, int)>();
            foreach (var (figure, corners) in FigureShape.Of(scene, _owner.PositionOf, hidden).Where(f => _owner.IsVisible(f.Figure)).OrderBy(f => !_owner.IsSelected(f.Figure)).ThenBy(f => f.Figure.IsVolume))
            {
                if (!corners.All(c => float.IsFinite(c.X + c.Y + c.Z))) continue;
                bool selected = _owner.IsSelected(figure);
                var color = Linear(ColorScheme.ColorOf(figure, selected));
                var texture = figure.Texture != null ? SceneTexture.Get(figure.Texture) : null;
                foreach (var (triangle, ids) in FigureShape.Triangles(corners).Zip(FigureShape.Triangles(figure.Corners)))
                {
                    Array.Sort(ids);
                    if (drawn.Add((ids[0], ids[1], ids[2]))) Faces.Add(new Face([.. triangle.Select(ToScreenAxes)], color, texture, selected));
                }
            }
        }

        /// <summary>
        /// Hur en textur ligger på en cylinder längs <paramref name="axis"/>. Den går ett varv runt, och upprepas ett helt antal
        /// gånger längs cylindern, så att bilden behåller sina proportioner så gott det går. Mitten är mot z i scenen, alltså
        /// mot den som ser den från sidan, och följer scenen när vyn vrids; längs z är mitten mot x. Längden är constraintens avstånd
        /// och inte det nuvarande, så att antalet inte ändras under ett test.
        /// </summary>
        private Skin SkinOf(SceneTexture texture, Vector3 axis, float length, float radius, bool selected)
        {
            var front = ToScreenAxes(Vector3.UnitZ);
            if (MathF.Abs(Vector3.Dot(front, axis)) > 0.95f) front = ToScreenAxes(Vector3.UnitX);
            front = Vector3.Normalize(front - axis * Vector3.Dot(front, axis));
            float tile = 2f * MathF.PI * radius * texture.Height / texture.Width;
            return new Skin(texture, front, Vector3.Cross(front, axis), MathF.Max(1f, MathF.Round(length / tile)), selected);
        }

        // ---- Ljus och färg ----

        /// <summary>Riktningen till ljuset, i scenens axlar: snett uppifrån.</summary>
        public static readonly Vector3 LightInScene = new(0.35f, 1f, 0.5f);

        /// <summary>Skuggkartans bredd och höjd, i punkter.</summary>
        public const int ShadowSize = 1024;

        /// <summary>Hur skuggkartan ligger: axlarna, vinkelrätt mot ljuset, och var en punkt hamnar i den.</summary>
        public readonly record struct ShadowFrame(bool HasShadows, Vector3 X, Vector3 Y, float Scale, float OriginX, float OriginY, float Bias);

        /// <summary>En skuggkarta som precis rymmer allt som kastar skugga, sedd från ljuset i riktningen <paramref name="light"/>.</summary>
        public ShadowFrame ShadowFrameOf(Vector3 light)
        {
            var shadowX = Vector3.Normalize(Vector3.Cross(MathF.Abs(light.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX, light));
            var shadowY = Vector3.Cross(light, shadowX);
            var min = new Vector2(float.MaxValue);
            var max = new Vector2(float.MinValue);
            foreach (var s in Solids)
            {
                if (!s.Shadow) continue;
                Vector2 a = new(Vector3.Dot(s.A, shadowX), Vector3.Dot(s.A, shadowY)), b = new(Vector3.Dot(s.B, shadowX), Vector3.Dot(s.B, shadowY));
                min = Vector2.Min(min, Vector2.Min(a - new Vector2(s.RadiusA), b - new Vector2(s.RadiusB)));
                max = Vector2.Max(max, Vector2.Max(a + new Vector2(s.RadiusA), b + new Vector2(s.RadiusB)));
            }
            foreach (var corner in Faces.SelectMany(f => f.Corners))
            {
                var p = new Vector2(Vector3.Dot(corner, shadowX), Vector3.Dot(corner, shadowY));
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            float extent = min.X > max.X ? 0f : MathF.Max(max.X - min.X, max.Y - min.Y);
            if (!(extent > 0f && float.IsFinite(extent))) return default;
            float scale = (ShadowSize - 8) / extent;
            return new ShadowFrame(true, shadowX, shadowY, scale, 4f - min.X * scale, 4f + max.Y * scale, 2.5f / scale);
        }

        /// <summary>Hur mycket mörkare linjerna i en skåls rutnät är än ytan.</summary>
        public const float GridDarkness = 0.55f;

        /// <summary>Rutornas storlek i en skål: 1, 2 eller 5 gånger en tiopotens. De växer med roten ur radien: 1 m vid 30 m och 0,2 m vid 2 m.</summary>
        public static float CellOf(float radius)
        {
            float size = MathF.Max(0.18f * MathF.Sqrt(radius), 1e-6f), power = MathF.Pow(10f, MathF.Floor(MathF.Log10(size) + 1e-4f)), rest = size / power;
            return power * (rest < 1.5f ? 1f : rest < 3.5f ? 2f : rest < 7.5f ? 5f : 10f);
        }

        // Ljuset räknas linjärt och görs om till skärmens färger sist; en kvadrat är nära nog sRGB-kurvan och snabb.
        public static Vector3 Linear(Color c) => new Vector3(c.R * c.R, c.G * c.G, c.B * c.B) / (255f * 255f);
    }
}

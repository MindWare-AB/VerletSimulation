using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>
    /// En scen: Verlets och constraints mellan dem, och inget annat. Sparas och öppnas som JSON,
    /// så att den kan byggas i VerletEditor och köras i VerletSimulation.
    /// </summary>
    public class Scene
    {
        /// <summary>
        /// Filformatets version. Höjs om formatet ändras så att äldre program inte kan läsa det.
        /// Version 3 har bara Verlets och constraints. Version 1 och 2, med skål och bollar,
        /// kan fortfarande läsas och görs då om till Verlets och constraints.
        /// </summary>
        public const int CurrentVersion = 3;

        public static readonly Color DefaultVerletColor = Color.FromArgb(70, 150, 230);
        public static readonly Color DefaultContainerColor = Color.FromArgb(45, 55, 80);

        public int Version { get; set; } = CurrentVersion;
        public List<SceneVerlet> Verlets { get; set; } = new();
        public List<SceneConstraint> Constraints { get; set; } = new();

        public static JsonSerializerOptions JsonOptions { get; } = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new ColorJsonConverter(), new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        };

        /// <summary>Ett Id som ingen Verlet i scenen har ännu.</summary>
        public int NextId() => Verlets.Count == 0 ? 1 : Verlets.Max(v => v.Id) + 1;

        public SceneVerlet? Find(int id) => Verlets.FirstOrDefault(v => v.Id == id);

        /// <summary>Tar bort en Verlet och alla constraints den ingår i.</summary>
        public void Remove(SceneVerlet verlet)
        {
            Verlets.Remove(verlet);
            Constraints.RemoveAll(c => c.Involves(verlet.Id));
            DropBrokenTwists();
        }

        /// <summary>Tar bort gränserna för vridning som mäts från en Verlet som inte finns längre. Böjningen behåller sina.</summary>
        public void DropBrokenTwists()
        {
            var ids = Verlets.Select(v => v.Id).ToHashSet();
            foreach (var c in Constraints)
                if (c.Twist is { } t && !(ids.Contains(t.Origin) && ids.Contains(t.Left) && ids.Contains(t.Right))) c.Twist = null;
        }

        /// <summary>Id för Verlets som någon annan Verlet ska vara inuti, dvs. B i en constraint för inuti.</summary>
        public HashSet<int> ContainerIds() =>
            Constraints.Where(c => c.Type == SceneConstraintType.Inside).Select(c => c.B).ToHashSet();

        public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

        /// <summary>Läser en scen från JSON. Kastar InvalidDataException om innehållet inte är en giltig scen.</summary>
        public static Scene FromJson(string json)
        {
            Scene scene;
            int version;
            try
            {
                version = JsonSerializer.Deserialize<VersionOnly>(json, JsonOptions)?.Version ?? 0;
                if (version > CurrentVersion)
                    throw new InvalidDataException($"Scenen har version {version}, men det här programmet kan bara läsa upp till version {CurrentVersion}.");

                scene = version < 3
                    ? (JsonSerializer.Deserialize<LegacyScene>(json, JsonOptions) ?? throw new InvalidDataException("Filen innehåller ingen scen.")).ToScene()
                    : JsonSerializer.Deserialize<Scene>(json, JsonOptions) ?? throw new InvalidDataException("Filen innehåller ingen scen.");
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException($"Filen är inte en giltig scen: {ex.Message}", ex);
            }

            scene.Verlets ??= new();
            scene.Constraints ??= new();
            if (version >= 3) ReadOldFixed(json, scene);
            scene.Version = CurrentVersion;
            scene.Validate();
            return scene;
        }

        /// <summary>
        /// Egenskapen fast finns inte längre; tung ersätter den. En Verlet som i en äldre scenfil är
        /// markerad som fast ("fixed": true) blir därför tung. Verlets läses i samma ordning som i filen.
        /// </summary>
        private static void ReadOldFixed(string json, Scene scene)
        {
            using var document = JsonDocument.Parse(json);
            if (!TryGetProperty(document.RootElement, "verlets", out var verlets) || verlets.ValueKind != JsonValueKind.Array) return;
            int i = 0;
            foreach (var element in verlets.EnumerateArray())
            {
                if (i >= scene.Verlets.Count) break;
                if (element.ValueKind == JsonValueKind.Object && TryGetProperty(element, "fixed", out var isFixed) && isFixed.ValueKind == JsonValueKind.True)
                    scene.Verlets[i].Heavy = true;
                i++;
            }

            static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
            {
                foreach (var property in element.EnumerateObject())
                    if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) { value = property.Value; return true; }
                value = default;
                return false;
            }
        }

        /// <summary>Kastar InvalidDataException om scenen inte går att bygga.</summary>
        public void Validate()
        {
            if (Verlets.Any(v => !(v.Radius > 0f) || !(v.Mass > 0f)))
                throw new InvalidDataException("Varje Verlet måste ha radie och massa större än 0.");
            if (Verlets.Any(v => v.Id <= 0) || Verlets.Select(v => v.Id).Distinct().Count() != Verlets.Count)
                throw new InvalidDataException("Varje Verlet måste ha ett unikt id större än 0.");

            var ids = Verlets.Select(v => v.Id).ToHashSet();
            var parentOf = Verlets.Where(v => v.Parent != null).ToDictionary(v => v.Id, v => v.Parent!.Value);
            foreach (var (id, parent) in parentOf)
            {
                if (!ids.Contains(parent))
                    throw new InvalidDataException($"Verlet {id} ingår i en sammansatt Verlet som inte finns (id {parent}).");
                // Följ kedjan uppåt; kommer den tillbaka till samma Verlet är det en ring av föräldrar.
                for (int p = parent, steps = 0; ; steps++)
                {
                    if (p == id || steps > parentOf.Count)
                        throw new InvalidDataException($"Verlet {id} ingår i sig själv som sammansatt Verlet.");
                    if (!parentOf.TryGetValue(p, out p)) break;
                }
            }
            foreach (var c in Constraints)
            {
                if (!ids.Contains(c.A) || !ids.Contains(c.B))
                    throw new InvalidDataException($"En constraint pekar på en Verlet som inte finns (id {c.A} och {c.B}).");
                if (c.A == c.B)
                    throw new InvalidDataException($"En constraint måste gälla två olika Verlets (id {c.A}).");
                if (c.Type == SceneConstraintType.Distance && !(c.Distance > 0f))
                    throw new InvalidDataException($"Constrainten för fast avstånd mellan Verlet {c.A} och {c.B} saknar ett avstånd större än 0.");
                if (c.Type == SceneConstraintType.Angle)
                {
                    if (c.Joint is not int joint || !ids.Contains(joint))
                        throw new InvalidDataException($"Vinkeln mellan Verlet {c.A} och {c.B} saknar en ledpunkt som finns.");
                    if (joint == c.A || joint == c.B)
                        throw new InvalidDataException($"Vinkelns ledpunkt {joint} måste vara en annan Verlet än ändpunkterna {c.A} och {c.B}.");
                    if (c.MinAngle is not float min || c.MaxAngle is not float max || !(min >= 0f) || !(max <= 180f) || min > max)
                        throw new InvalidDataException($"Vinkeln vid Verlet {joint} måste ha en minsta och en största vinkel mellan 0 och 180 grader, och den minsta får inte vara större än den största.");
                    if (c.Twist is { } t)
                    {
                        if (!ids.Contains(t.Origin) || !ids.Contains(t.Left) || !ids.Contains(t.Right) || t.Origin == t.Left || t.Origin == t.Right || t.Left == t.Right)
                            throw new InvalidDataException($"Vridningen vid Verlet {joint} måste mätas från tre olika Verlets som finns.");
                        if (!(t.Min >= -180f) || !(t.Min <= 180f) || !(t.Max >= t.Min) || !(t.Max <= t.Min + 360f))
                            throw new InvalidDataException($"Vridningen vid Verlet {joint} måste ha en minsta vinkel mellan -180 och 180 grader och en största som är högst 360 grader större.");
                    }
                }
            }
        }

        public void Save(string path) => File.WriteAllText(path, ToJson());

        public static Scene Load(string path) => FromJson(File.ReadAllText(path));

        /// <summary>
        /// Standardscenen, byggd av två scener sparade med VerletEditor: skålen från <paramref name="bowlPath"/>
        /// och bollen från <paramref name="ballPath"/>. Bollen kopieras <paramref name="count"/> gånger, med
        /// sina egna Verlets och constraints, i ett kubiskt rutnät i skålens nedre del, som förut. Varje
        /// kopias Verlets hålls inuti skålen och utanför de andra kopiornas Verlets.
        /// </summary>
        public static Scene CreateDefault(string bowlPath, string ballPath, int count = 100)
        {
            var bowlScene = WithoutSceneRoot(Load(bowlPath));
            var ballScene = WithoutSceneRoot(Load(ballPath));

            // Skålen är den största tunga Verleten i filen, eller annars den största som något ska vara inuti.
            var targets = bowlScene.ContainerIds();
            var bowlSource = bowlScene.Verlets.Where(v => v.Heavy).MaxBy(v => v.Radius)
                ?? bowlScene.Verlets.Where(v => targets.Contains(v.Id)).MaxBy(v => v.Radius)
                ?? throw new InvalidDataException($"{Path.GetFileName(bowlPath)} har ingen skål: ingen tung Verlet och ingen som något ska vara inuti.");
            if (ballScene.Verlets.Count == 0)
                throw new InvalidDataException($"{Path.GetFileName(ballPath)} innehåller inga Verlets.");

            var scene = new Scene();
            var bowl = bowlSource.CopyProperties();
            bowl.Id = 1;
            bowl.Position = bowlSource.Position;
            scene.Verlets.Add(bowl);

            // Bollens mitt och radie: den minsta axelparallella lådan runt dess Verlets, och avståndet ut till den yttersta.
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            foreach (var v in ballScene.Verlets)
            {
                min = Vector3.Min(min, v.Position - new Vector3(v.Radius));
                max = Vector3.Max(max, v.Position + new Vector3(v.Radius));
            }
            var ballCenter = (min + max) / 2f;
            float ballRadius = ballScene.Verlets.Max(v => Vector3.Distance(v.Position, ballCenter) + v.Radius);

            var positions = PlaceInside(bowl.Position, bowl.Radius, ballRadius, count);
            if (positions.Count < count)
                throw new InvalidDataException(
                    $"Bara {positions.Count} av {count} bollar med radien {ballRadius:0.###} m får plats i skålen med radien {bowl.Radius:0.###} m.");

            // Ringarna i en sammansatt boll följer med sina inre Verlets; det är de inre som stöter i skålen och i varandra.
            var ballRings = ballScene.ContainerIds();
            var contents = new List<SceneVerlet>();
            foreach (var position in positions)
            {
                var idMap = new Dictionary<int, int>();
                foreach (var v in ballScene.Verlets)
                {
                    var copy = v.CopyProperties();
                    copy.Id = scene.Verlets.Count + 1;
                    copy.Position = v.Position - ballCenter + position;
                    scene.Verlets.Add(copy);
                    idMap[v.Id] = copy.Id;
                    if (!ballRings.Contains(v.Id)) contents.Add(copy);
                }
                foreach (var v in ballScene.Verlets.Where(v => v.Parent != null))
                    scene.Find(idMap[v.Id])!.Parent = idMap[v.Parent!.Value];
                foreach (var c in ballScene.Constraints)
                    scene.Constraints.Add(c.CopyFor(id => idMap[id]));
            }

            AddContainment(scene, bowl, contents);
            return scene;
        }

        /// <summary>
        /// En scen utan den ring runt hela scenen som VerletEditor sparar: den enda Verleten på översta nivån,
        /// när den har inre Verlets. Ringen och dess constraints tas bort, och dess inre hamnar på översta nivån.
        /// En scen utan en sådan ring lämnas som den är.
        /// </summary>
        private static Scene WithoutSceneRoot(Scene scene)
        {
            var top = scene.Verlets.Where(v => v.Parent == null).ToList();
            if (top.Count != 1 || !scene.Verlets.Any(v => v.Parent == top[0].Id)) return scene;
            var root = top[0];
            scene.Constraints.RemoveAll(c => c.Involves(root.Id));
            foreach (var v in scene.Verlets.Where(v => v.Parent == root.Id)) v.Parent = null;
            scene.Verlets.Remove(root);
            return scene;
        }
        /// <summary>
        /// Lägger till constraints så att <paramref name="contents"/> hålls inuti <paramref name="container"/>
        /// och utanför varandra, utom för par som redan har en constraint.
        /// </summary>
        public static void AddContainment(Scene scene, SceneVerlet container, IReadOnlyList<SceneVerlet> contents)
        {
            foreach (var v in contents)
                scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Inside, A = v.Id, B = container.Id });

            var existing = scene.Constraints.Select(c => (Math.Min(c.A, c.B), Math.Max(c.A, c.B))).ToHashSet();
            for (int i = 0; i < contents.Count; i++)
                for (int j = i + 1; j < contents.Count; j++)
                {
                    int a = contents[i].Id, b = contents[j].Id;
                    if (!existing.Contains((Math.Min(a, b), Math.Max(a, b))))
                        scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Outside, A = a, B = b });
                }
        }

        /// <summary>
        /// Platser för upp till <paramref name="count"/> klot med radien <paramref name="radius"/> inuti ett klot
        /// med radien <paramref name="containerRadius"/>, i ett kubiskt rutnät, de lägsta först.
        /// </summary>
        private static List<Vector3> PlaceInside(Vector3 center, float containerRadius, float radius, int count)
        {
            const float gap = 0.02f; // meter
            float spacing = 2f * radius + gap;
            float maxDistance = containerRadius - radius - gap;
            var candidates = new List<Vector3>();
            if (maxDistance < 0f) return candidates;
            int n = (int)(maxDistance / spacing);
            for (int i = -n; i <= n; i++)
                for (int j = -n; j <= n; j++)
                    for (int k = -n; k <= n; k++)
                    {
                        var offset = new Vector3(i, j, k) * spacing;
                        if (offset.Length() <= maxDistance)
                            candidates.Add(center + offset);
                    }
            return candidates.OrderBy(c => c.Y).ThenBy(c => c.X).ThenBy(c => c.Z).Take(count).ToList();
        }
        private class VersionOnly
        {
            public int Version { get; set; }
        }

        /// <summary>
        /// Formatet i version 1 och 2: en skål och bollar. Skålen blev en tung Verlet som bollarna
        /// automatiskt hölls inuti, och bollarna hölls utanför varandra utom där de hade en egen constraint.
        /// Det görs nu om till Verlets och uttryckliga constraints, så att scenen beter sig som förut.
        /// </summary>
        private class LegacyScene
        {
            public int Version { get; set; }
            public LegacyItem? Bowl { get; set; }
            public List<LegacyItem>? Balls { get; set; }
            public List<SceneConstraint>? Constraints { get; set; }

            public Scene ToScene()
            {
                var balls = Balls ?? new();
                var own = Constraints ?? new();
                // Version 1 hade inga id: numrera bollarna i ordning.
                if (Version < 2)
                {
                    for (int i = 0; i < balls.Count; i++) balls[i].Id = i + 1;
                    own.Clear();
                }

                var scene = new Scene();
                foreach (var b in balls)
                    scene.Verlets.Add(new SceneVerlet { Id = b.Id, X = b.X, Y = b.Y, Z = b.Z, Radius = b.Radius ?? 0.4f, Mass = b.Mass, Color = b.Color ?? DefaultVerletColor });
                scene.Constraints.AddRange(own);

                if (Bowl != null)
                {
                    var container = new SceneVerlet
                    {
                        Id = balls.Count == 0 ? 1 : balls.Max(b => b.Id) + 1,
                        X = Bowl.X, Y = Bowl.Y, Z = Bowl.Z,
                        Radius = Bowl.Radius ?? 4f,
                        Mass = 1f,
                        Color = Bowl.Color ?? DefaultContainerColor,
                        Heavy = true
                    };
                    scene.Verlets.Insert(0, container);
                    AddContainment(scene, container, scene.Verlets.Skip(1).ToList());
                }
                else
                {
                    // Utan skål höll bollarna sig ändå utanför varandra.
                    var existing = own.Select(c => (Math.Min(c.A, c.B), Math.Max(c.A, c.B))).ToHashSet();
                    for (int i = 0; i < balls.Count; i++)
                        for (int j = i + 1; j < balls.Count; j++)
                            if (!existing.Contains((Math.Min(balls[i].Id, balls[j].Id), Math.Max(balls[i].Id, balls[j].Id))))
                                scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Outside, A = balls[i].Id, B = balls[j].Id });
                }
                return scene;
            }
        }

        private class LegacyItem
        {
            public int Id { get; set; }
            public float X { get; set; }
            public float Y { get; set; }
            public float Z { get; set; }
            public float? Radius { get; set; }
            public float Mass { get; set; } = 3f;
            public Color? Color { get; set; }
        }
    }
}

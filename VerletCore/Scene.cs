using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>
    /// En Verlet i en scen: ett klot med position i meter (Y uppåt), radie, massa och färg,
    /// som är tung (Heavy) eller rörlig. Det finns inga andra sorters saker i en scen.
    /// </summary>
    public class SceneVerlet
    {
        /// <summary>
        /// Verletens nummer i scenen, större än 0 och unikt. Constraints pekar ut Verlets med det,
        /// så att de fortsätter peka rätt när andra Verlets tas bort.
        /// </summary>
        public int Id { get; set; }

        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public float Radius { get; set; } = 0.4f;

        /// <summary>Massa i kg. Används inte för en tung Verlet, men måste ändå vara större än 0.</summary>
        public float Mass { get; set; } = 3f;

        public Color Color { get; set; } = Scene.DefaultVerletColor;

        /// <summary>
        /// En tung Verlet påverkas varken av gravitation, kollisioner eller constraints och rör sig därför
        /// aldrig. Saknas fältet i en äldre scenfil är det false; en Verlet som där var markerad som fast
        /// ("fixed": true) läses in som tung.
        /// </summary>
        public bool Heavy { get; set; }

        /// <summary>
        /// Id för den sammansatta Verlet som den här Verleten ingår i, eller null. En sammansatt Verlet
        /// är en vanlig Verlet, en ring, som de Verlets som pekar på den ligger inuti. Simuleringen
        /// bryr sig inte om fältet, utan använder bara Verlets och constraints; editorn behandlar den
        /// sammansatta Verleten som en enda Verlet och låter inte dess inre markeras var för sig.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Parent { get; set; }

        [JsonIgnore]
        public Vector3 Position
        {
            get => new(X, Y, Z);
            set { X = value.X; Y = value.Y; Z = value.Z; }
        }

        /// <summary>En ny Verlet med samma egenskaper men utan Id och position.</summary>
        public SceneVerlet CopyProperties() => new() { Radius = Radius, Mass = Mass, Color = Color, Heavy = Heavy };
    }

    /// <summary>De tre sorternas constraints mellan två Verlets.</summary>
    public enum SceneConstraintType
    {
        /// <summary>Fast avstånd mellan mittpunkterna.</summary>
        Distance,
        /// <summary>A ska ligga helt inuti B.</summary>
        Inside,
        /// <summary>A och B får inte överlappa.</summary>
        Outside
    }

    /// <summary>En constraint mellan två Verlets i scenen, utpekade med deras Id.</summary>
    public class SceneConstraint
    {
        public SceneConstraintType Type { get; set; }
        public int A { get; set; }
        public int B { get; set; }

        /// <summary>Avståndet i meter för fast avstånd; används inte för de andra typerna.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public float? Distance { get; set; }

        public bool Involves(int id) => A == id || B == id;

        public bool Connects(int a, int b) => (A == a && B == b) || (A == b && B == a);
    }

    /// <summary>Färgerna som constraints ritas med, en per typ, i både editorn och simuleringen.</summary>
    public static class ConstraintStyle
    {
        public static Color ColorOf(SceneConstraintType type) => type switch
        {
            SceneConstraintType.Distance => Color.FromArgb(235, 70, 70),   // röd
            SceneConstraintType.Inside => Color.FromArgb(80, 220, 120),    // grön
            _ => Color.FromArgb(255, 170, 40)                              // orange
        };

        public static SceneConstraintType TypeOf(Constraint constraint) => constraint switch
        {
            DistanceConstraint => SceneConstraintType.Distance,
            InsideConstraint => SceneConstraintType.Inside,
            _ => SceneConstraintType.Outside
        };
    }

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
            }
        }

        public void Save(string path) => File.WriteAllText(path, ToJson());

        public static Scene Load(string path) => FromJson(File.ReadAllText(path));

        /// <summary>
        /// Standardscenen: en stor tung Verlet med radien <paramref name="containerRadius"/> meter som skål,
        /// och <paramref name="count"/> lika stora rörliga Verlets i ett kubiskt rutnät i dess nedre del.
        /// Varje liten Verlet har en constraint för att vara inuti den stora och en för att vara utanför
        /// varje annan liten Verlet. Radien börjar på 10 % av skålens och krymps tills alla får plats.
        /// </summary>
        public static Scene CreateDefault(int count = 100, float containerRadius = 4f)
        {
            var scene = new Scene();
            var container = new SceneVerlet
            {
                Id = 1,
                Radius = containerRadius,
                Mass = 1f,
                Color = DefaultContainerColor,
                Heavy = true
            };
            scene.Verlets.Add(container);

            var (radius, positions) = PlaceInside(container.Position, containerRadius, count);
            foreach (var p in positions)
                scene.Verlets.Add(new SceneVerlet { Id = scene.Verlets.Count + 1, Position = p, Radius = radius, Mass = 3f, Color = DefaultVerletColor });

            var small = scene.Verlets.Skip(1).ToList();
            AddContainment(scene, container, small);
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

        private static (float radius, List<Vector3> positions) PlaceInside(Vector3 center, float containerRadius, int count)
        {
            const float gap = 0.02f; // meter
            float radius = containerRadius * 0.10f;

            while (true)
            {
                float spacing = 2f * radius + gap;
                float maxDistance = containerRadius - radius - gap;
                int n = (int)(maxDistance / spacing);
                var candidates = new List<Vector3>();

                for (int i = -n; i <= n; i++)
                    for (int j = -n; j <= n; j++)
                        for (int k = -n; k <= n; k++)
                        {
                            var offset = new Vector3(i, j, k) * spacing;
                            if (offset.Length() <= maxDistance)
                                candidates.Add(center + offset);
                        }

                if (candidates.Count >= count || radius < 0.001f)
                    return (radius, candidates.OrderBy(c => c.Y).ThenBy(c => c.X).ThenBy(c => c.Z).Take(count).ToList());

                radius *= 0.95f;
            }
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

    /// <summary>Färger sparas som "#RRGGBB", eller "#AARRGGBB" om de är genomskinliga.</summary>
    public class ColorJsonConverter : JsonConverter<Color>
    {
        public override Color Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            string? text = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
            if (text == null || !text.StartsWith('#') || (text.Length != 7 && text.Length != 9)
                || !uint.TryParse(text.AsSpan(1), System.Globalization.NumberStyles.AllowHexSpecifier, null, out uint value))
                throw new JsonException($"Ogiltig färg \"{text}\". Använd #RRGGBB eller #AARRGGBB.");

            if (text.Length == 7) value |= 0xFF000000;
            return Color.FromArgb(unchecked((int)value));
        }

        public override void Write(Utf8JsonWriter writer, Color value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.A == 255
                ? $"#{value.R:X2}{value.G:X2}{value.B:X2}"
                : $"#{value.A:X2}{value.R:X2}{value.G:X2}{value.B:X2}");
    }

    /// <summary>Simuleringens Verlets och constraints för en scen.</summary>
    /// <param name="Verlets">Alla Verlets, i samma ordning som i scenen.</param>
    /// <param name="Constraints">Alla constraints, i samma ordning som i scenen.</param>
    /// <param name="Containers">Verlets som någon annan Verlet ska vara inuti; de ritas som genomskinliga behållare.</param>
    public record BuiltScene(List<Verlet> Verlets, List<Constraint> Constraints, HashSet<Verlet> Containers);

    /// <summary>Bygger simuleringens Verlets och constraints ur en scen, utan att lägga till något.</summary>
    public static class SceneBuilder
    {
        public static BuiltScene Build(Scene scene)
        {
            scene.Validate();
            var byId = new Dictionary<int, Verlet>();
            var verlets = new List<Verlet>();
            foreach (var v in scene.Verlets)
            {
                var verlet = new Verlet(v.X, v.Y, v.Z, v.Radius, v.Mass, v.Color) { IsHeavy = v.Heavy };
                verlets.Add(verlet);
                byId[v.Id] = verlet;
            }

            var constraints = new List<Constraint>();
            var containers = new HashSet<Verlet>();
            foreach (var c in scene.Constraints)
            {
                Verlet a = byId[c.A], b = byId[c.B];
                constraints.Add(c.Type switch
                {
                    SceneConstraintType.Distance => new DistanceConstraint(a, b, c.Distance ?? Vector3.Distance(a.Position, b.Position)),
                    SceneConstraintType.Inside => new InsideConstraint(a, b),
                    _ => new OutsideConstraint(a, b)
                });
                if (c.Type == SceneConstraintType.Inside) containers.Add(b);
            }

            return new BuiltScene(verlets, constraints, containers);
        }
    }
}

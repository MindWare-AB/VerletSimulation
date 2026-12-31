using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>
    /// En scen: Verlets, constraints mellan dem, och ytor och volymer med Verlets som hörn. Sparas och öppnas som JSON,
    /// så att den kan byggas i VerletEditor och köras i VerletSimulation.
    /// </summary>
    public partial class Scene
    {
        /// <summary>
        /// Filformatets version. Höjs om formatet ändras så att äldre program inte kan läsa det.
        /// Version 3 har Verlets, constraints och, om det finns några, ytor och volymer. Version 1 och 2, med skål och bollar,
        /// kan fortfarande läsas och görs då om till Verlets och constraints.
        /// </summary>
        public const int CurrentVersion = 3;

        public static readonly Color DefaultVerletColor = Color.FromArgb(70, 150, 230);
        public static readonly Color DefaultContainerColor = Color.FromArgb(45, 55, 80);

        public int Version { get; set; } = CurrentVersion;

        /// <summary>Editorns vy när scenen sparades, eller null, t.ex. i en äldre fil. Skrivs bara när den finns.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SceneCamera? Camera { get; set; }

        public List<SceneVerlet> Verlets { get; set; } = new();
        public List<SceneConstraint> Constraints { get; set; } = new();

        /// <summary>
        /// Scenens översta nivå: en Verlet som omsluter alla andra, och som skrivs till filen när scenen sparas. Den är inte med i
        /// <see cref="Verlets"/>, så den ritas inte, simuleras inte och går inte att ändra. Läs den med <see cref="SceneRoot.Of"/>, som
        /// först räknar om den efter innehållet.
        /// </summary>
        [JsonIgnore]
        internal SceneVerlet Root { get; } = new() { Color = SceneRoot.CompositeColor };

        /// <summary>Ytorna och volymerna mellan Verlets. I filen är de två listor, som bara finns när de inte är tomma.</summary>
        [JsonIgnore]
        public List<SceneFigure> Figures { get; set; } = new();

        [JsonInclude, JsonPropertyName("surfaces"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        internal List<SceneFigure>? SavedSurfaces
        {
            get => Figures.Where(f => !f.IsVolume).ToList() is { Count: > 0 } surfaces ? surfaces : null;
            set => Figures.AddRange(value ?? []);
        }

        [JsonInclude, JsonPropertyName("volumes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        internal List<SceneFigure>? SavedVolumes
        {
            get => Figures.Where(f => f.IsVolume).ToList() is { Count: > 0 } volumes ? volumes : null;
            set => Figures.AddRange(value ?? []);
        }

        /// <summary>
        /// Sidorna i en fil från version 4.25 till 4.28 av programmet, som var fyrkanter med fyra hörn: var och en blir två ytor, delade längs
        /// diagonalen från det första hörnet, som den ritades då. Sparas aldrig.
        /// </summary>
        [JsonInclude, JsonPropertyName("sides"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        internal List<SceneFigure>? OldSides
        {
            get => null;
            set
            {
                foreach (var side in value ?? [])
                    if (side?.Corners is { Count: 4 } c)
                        Figures.AddRange([new SceneFigure { Corners = [c[0], c[1], c[2]], Texture = side.Texture }, new SceneFigure { Corners = [c[0], c[2], c[3]], Texture = side.Texture }]);
            }
        }

        public static JsonSerializerOptions JsonOptions { get; } = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new ColorJsonConverter(), new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        };

        /// <summary>Ett Id som ingen Verlet i scenen har ännu.</summary>
        public int NextId() => Verlets.Count == 0 ? 1 : Verlets.Max(v => v.Id) + 1;

        /// <summary>
        /// Numrerar om Verletarna från 1 och uppåt utan luckor, utifrån och in (<see cref="FromOutside"/>), och ändrar allt som pekar på dem:
        /// föräldrar, constraints, ytor, volymer, vridningar och ledernas Verlets i en rörelse. Returnerar hur många som fick ett nytt nummer.
        /// </summary>
        public int RenumberVerlets()
        {
            var map = FromOutside().Select((v, i) => (v.Id, New: i + 1)).ToDictionary(p => p.Id, p => p.New);
            // Ett id som inte finns, till exempel en led som har tagits bort, får inte råka peka på en annan Verlet.
            int missing = 0;
            int Map(int id)
            {
                if (!map.TryGetValue(id, out int mapped)) map[id] = mapped = --missing;
                return mapped;
            }
            int changed = Verlets.Count(v => map[v.Id] != v.Id);
            foreach (var v in Verlets)
            {
                v.Id = map[v.Id];
                if (v.Parent is int parent) v.Parent = Map(parent);
            }
            foreach (var c in Constraints) c.PointTo(Map);
            foreach (var s in Figures) s.PointTo(Map);
            return changed;
        }

        /// <summary>
        /// Verletarna utifrån och in, en nivå i taget: först de som inte ligger inuti någon, sedan de som ligger direkt inuti dem, och så
        /// vidare. De i samma Verlet kommer efter varandra, i samma ordning som förut. En Verlet ligger inuti sin förälder, eller utan
        /// förälder i den som den har en constraint inuti mot.
        /// </summary>
        private List<SceneVerlet> FromOutside()
        {
            var ids = Verlets.Select(v => v.Id).ToHashSet();
            var around = Constraints.Where(c => c.Type == SceneConstraintType.Inside && ids.Contains(c.B)).GroupBy(c => c.A).ToDictionary(g => g.Key, g => g.First().B);
            int? Outer(SceneVerlet v) => v.Parent is int p && ids.Contains(p) ? p : around.TryGetValue(v.Id, out int b) ? b : null;
            var inner = Verlets.OrderBy(v => v.Id).ToLookup(Outer);
            var order = inner[null].ToList();
            for (int i = 0; i < order.Count; i++) order.AddRange(inner[order[i].Id]);
            // De som ligger inuti varandra i en ring nås inte utifrån, och kommer sist.
            order.AddRange(Verlets.Except(order).OrderBy(v => v.Id).ToList());
            return order;
        }

        /// <summary>Numrerar om alla constraints från 1 och uppåt, i scenens ordning. Returnerar hur många som fick ett nytt nummer.</summary>
        public int RenumberConstraints()
        {
            int changed = 0;
            for (int i = 0; i < Constraints.Count; i++)
            {
                if (Constraints[i].Id != i + 1) changed++;
                Constraints[i].Id = i + 1;
            }
            return changed;
        }

        /// <summary>Ger varje constraint som saknar nummer, eller har samma som en tidigare, nästa lediga. De andra behåller sina.</summary>
        public void NumberConstraints()
        {
            var taken = new HashSet<int>();
            var without = Constraints.Where(c => c.Id <= 0 || !taken.Add(c.Id)).ToList();
            int next = taken.Count == 0 ? 1 : taken.Max() + 1;
            foreach (var c in without) c.Id = next++;
        }

        /// <summary>
        /// Ger varje yta som saknar nummer, eller har samma som en tidigare yta, nästa lediga, som <see cref="NumberConstraints"/>. Volymerna har
        /// sina egna nummer.
        /// </summary>
        public void NumberFigures()
        {
            foreach (var kind in Figures.GroupBy(f => f.IsVolume))
            {
                var taken = new HashSet<int>();
                var without = kind.Where(f => f.Id <= 0 || !taken.Add(f.Id)).ToList();
                int next = taken.Count == 0 ? 1 : taken.Max() + 1;
                foreach (var f in without) f.Id = next++;
            }
        }

        /// <summary>
        /// Tar bort dubbletter: constraints av samma typ mellan samma Verlets som en tidigare, som får vara kvar med sina värden. För fast avstånd,
        /// utanför och vinkel spelar ordningen på Verletarna ingen roll, och en vinkel har också samma ledpunkt. Rörelser räknas inte. Returnerar de borttagna.
        /// </summary>
        public HashSet<SceneConstraint> RemoveDuplicateConstraints()
        {
            var seen = new HashSet<(SceneConstraintType, int, int, int?, string?)>();
            var duplicates = Constraints.Where(c => c.Type != SceneConstraintType.Motion && !seen.Add(c.Type switch
            {
                SceneConstraintType.Inside => (c.Type, c.A, c.B, null, null),
                // En constraint för yta eller volym har samma Verlet och samma hörn, vilket hörn som än är först.
                SceneConstraintType.Surface or SceneConstraintType.VolumeInside or SceneConstraintType.VolumeOutside => (c.Type, c.A, 0, null, string.Join(",", c.Corners?.Order() ?? Enumerable.Empty<int>())),
                _ => (c.Type, Math.Min(c.A, c.B), Math.Max(c.A, c.B), c.Joint, null)
            })).ToHashSet<SceneConstraint>(ReferenceEqualityComparer.Instance);
            if (duplicates.Count > 0) Constraints.RemoveAll(duplicates.Contains);
            return duplicates;
        }

        /// <summary>Tar bort varje constraint mot en yta eller volym som inte finns, till exempel när den har tagits bort eller inte har kopierats. Returnerar hur många.</summary>
        public int DropBrokenTouches() => Constraints.RemoveAll(c => c.CornerCount > 0 && !Figures.Any(s => c.Corners != null && s.Connects(c.Corners)));

        public SceneVerlet? Find(int id) => Verlets.FirstOrDefault(v => v.Id == id);

        /// <summary>Tar bort en Verlet och alla constraints, ytor och volymer den ingår i.</summary>
        public void Remove(SceneVerlet verlet)
        {
            Verlets.Remove(verlet);
            Constraints.RemoveAll(c => c.Involves(verlet.Id));
            Figures.RemoveAll(s => s.Involves(verlet.Id));
            DropBrokenTouches();
            DropBrokenTwists();
        }

        /// <summary>Tar bort gränserna för vridning som mäts från en Verlet som inte finns längre. Böjningen behåller sina.</summary>
        public void DropBrokenTwists()
        {
            var ids = Verlets.Select(v => v.Id).ToHashSet();
            foreach (var c in Constraints)
                if (c.Twist is { } t && !(ids.Contains(t.Origin) && ids.Contains(t.Left) && ids.Contains(t.Right))) c.Twist = null;
        }

        /// <summary>
        /// Id för allt som ligger inuti de givna Verlets, i alla led, som deras inre (Parent) eller genom en constraint för
        /// inuti. En given Verlet räknas bara om den själv ligger inuti en annan av de givna.
        /// </summary>
        public HashSet<int> ContentsOf(IEnumerable<int> verlets)
        {
            var contents = new HashSet<int>();
            var outer = verlets.ToHashSet();
            for (bool found = outer.Count > 0; found;)
            {
                found = false;
                foreach (var c in Constraints)
                    if (c.Type == SceneConstraintType.Inside && outer.Contains(c.B) && contents.Add(c.A)) found |= outer.Add(c.A);
                foreach (var v in Verlets)
                    if (v.Parent is int parent && outer.Contains(parent) && contents.Add(v.Id)) found |= outer.Add(v.Id);
            }
            return contents;
        }

        /// <summary>Id för Verlets som någon annan Verlet ska vara inuti, dvs. B i en constraint för inuti.</summary>
        public HashSet<int> ContainerIds() =>
            Constraints.Where(c => c.Type == SceneConstraintType.Inside).Select(c => c.B).ToHashSet();

        /// <summary>
        /// De Verlets som inte syns i 3D, eftersom de ligger inuti en som inte är genomskinlig, på någon nivå, och för var och en id för
        /// den yttersta sådana.
        /// </summary>
        public Dictionary<int, int> HiddenInside()
        {
            var hidden = new Dictionary<int, int>();
            if (Verlets.All(v => v.IsTransparent)) return hidden;
            var byId = Verlets.ToDictionary(v => v.Id);
            foreach (var verlet in Verlets)
            {
                int steps = 0;
                for (var at = verlet; at.Parent is int parent && steps++ < Verlets.Count && byId.TryGetValue(parent, out var outer); at = outer)
                    if (!outer.IsTransparent) hidden[verlet.Id] = outer.Id;
            }
            return hidden;
        }

        /// <summary>Allt i scenen som kan ha en textur.</summary>
        public IEnumerable<ITextured> Textured() => Verlets.Concat<ITextured>(Constraints).Concat(Figures);

        public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

        /// <summary>
        /// Tar bort constraints av typen plan, som fanns i version 4.25 till 4.29 av programmet och höll en Verlet på ett avstånd från planet genom
        /// en yta, så att en fil med sådana fortfarande går att öppna. Ytan finns kvar.
        /// </summary>
        private static string WithoutPlanes(string json)
        {
            if (!json.Contains("\"plane\"")) return json;
            var root = System.Text.Json.Nodes.JsonNode.Parse(json);
            if (root?["constraints"] is not System.Text.Json.Nodes.JsonArray constraints) return json;
            constraints.RemoveAll(c => c is System.Text.Json.Nodes.JsonObject o && (string?)o["type"] == "plane");
            return root.ToJsonString();
        }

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

                json = WithoutPlanes(json);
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
            scene.DropBrokenTouches();
            scene.Validate();
            scene.RemoveDuplicateConstraints();
            return scene;
        }

        /// <summary>
        /// Egenskapen fast finns inte längre; Pinned ersätter den. En Verlet som i en äldre scenfil är
        /// markerad som fast ("fixed": true) blir därför fäst (Pinned). Verlets läses i samma ordning som i filen.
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
                    scene.Verlets[i].Pinned = true;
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
            foreach (var f in Figures)
                if (f?.Corners is not { Count: SceneFigure.SurfaceCorners or SceneFigure.VolumeCorners } corners || corners.Distinct().Count() != corners.Count || !corners.All(ids.Contains))
                    throw new InvalidDataException($"En Surface måste ha {SceneFigure.SurfaceCorners} olika Verlets som finns som hörn, och en Volume {SceneFigure.VolumeCorners} (nummer {f?.Id}).");
            foreach (var c in Constraints)
            {
                if (!ids.Contains(c.A) || !ids.Contains(c.B))
                    throw new InvalidDataException($"En constraint pekar på en Verlet som inte finns (id {c.A} och {c.B}).");
                if (c.A == c.B)
                    throw new InvalidDataException($"En constraint måste gälla två olika Verlets (id {c.A}).");
                if (c.Type == SceneConstraintType.Distance && !(c.Distance > 0f))
                    throw new InvalidDataException($"Constrainten för fast avstånd mellan Verlet {c.A} och {c.B} saknar ett avstånd större än 0.");
                if (c.CornerCount > 0 && (c.Corners is not { } corners || corners.Count != c.CornerCount || corners[0] != c.B
                    || corners.Contains(c.A) || corners.Distinct().Count() != corners.Count || !corners.All(ids.Contains)))
                    throw new InvalidDataException($"Constrainten mot en yta eller volym för Verlet {c.A} måste ha {c.CornerCount} andra Verlets som hörn.");
                if (c.Type == SceneConstraintType.Motion && c.Motion == null)
                    throw new InvalidDataException($"Rörelsen för Verlet {c.A} saknar rörelsedata.");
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

        /// <summary>
        /// Sparar scenen som JSON. En lista med bara tal skrivs på en rad, så att t.ex. en rörelses bildrutor inte får
        /// ett tal per rad. En textur i scenfilens mapp eller i mappen ovanför, eller under dem, sparas med sökvägen från
        /// scenfilens mapp, så att de kan flyttas tillsammans; andra sparas med hela sökvägen.
        /// </summary>
        public void Save(string path)
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? "";
            var textured = Textured().Where(t => t.Texture != null).Select(t => (item: t, file: t.Texture!)).ToList();
            string json;
            try
            {
                foreach (var (item, file) in textured) item.Texture = FromFolder(folder, file);
                json = ToJson();
            }
            finally
            {
                foreach (var (item, file) in textured) item.Texture = file;
            }
            File.WriteAllText(path, NumberListsOnOneLine(json));
        }

        private static string FromFolder(string folder, string file)
        {
            if (!Path.IsPathFullyQualified(file)) return file;
            string relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
            return Path.IsPathFullyQualified(relative) || relative.StartsWith("../../") ? file : relative;
        }

        // En JSON-lista med bara tal, som ToJson skriver ett tal per rad.
        private static readonly System.Text.RegularExpressions.Regex NumberList =
            new(@"\[\s*-?[0-9][0-9.eE+-]*(?:\s*,\s*-?[0-9][0-9.eE+-]*)*\s*\]", System.Text.RegularExpressions.RegexOptions.Compiled);

        private static string NumberListsOnOneLine(string json) =>
            NumberList.Replace(json, m => "[" + string.Join(", ", m.Value[1..^1].Split(',').Select(s => s.Trim())) + "]");

        /// <summary>Läser en scenfil. Texturernas sökvägar räknas från filens mapp och blir hela sökvägar.</summary>
        public static Scene Load(string path)
        {
            var scene = FromJson(File.ReadAllText(path));
            string folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? "";
            foreach (var t in scene.Textured())
            {
                if (string.IsNullOrWhiteSpace(t.Texture)) { t.Texture = null; continue; }
                if (ITextured.IsResource(t.Texture)) continue; // följer med programmet och har ingen mapp
                try { t.Texture = Path.GetFullPath(t.Texture, folder); }
                catch (ArgumentException) { } // inte en sökväg; då hittas ingen bild
            }
            return scene;
        }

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
            var bowlSource = bowlScene.Verlets.Where(v => v.Pinned).MaxBy(v => v.Radius)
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
                scene.Figures.AddRange(ballScene.Figures.Select(s => s.CopyFor(id => idMap[id])));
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
            scene.Figures.RemoveAll(s => s.Involves(root.Id));
            scene.DropBrokenTouches();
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
    }
}

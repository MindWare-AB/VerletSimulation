using System.Drawing;

namespace VerletCore
{
    /// <summary>
    /// Kropparna i en scen: scenens yttersta Body, <see cref="Scene.RootBody"/>, och varje Verlet som är en Body,
    /// med <see cref="SceneVerlet.Body"/> satt. Vilka kroppar som får ligga i vilka står i <see cref="NestingError"/>. En Verlet på
    /// översta nivån, utan Parent, ingår i den yttersta Bodyn, så att ingen Verlet står fristående.
    ///
    /// En Bodys radie och position räknas ut ur dess Verlets med <see cref="InnerBody"/> och <see cref="OuterBody"/>,
    /// när <see cref="Update"/> anropas, vilket editorn gör vid Iterate.
    /// </summary>
    public static class SceneBodies
    {
        /// <summary>
        /// Den minsta radie en Body får i scenen. En tom InnerBody, eller en OuterBody vars Verlets överlappar så
        /// att det inte finns någon tom plats, får radien 0, men en Verlet i en scenfil måste ha radie större än 0.
        /// </summary>
        public const float MinimumRadius = 0.001f;

        /// <summary>Färgen på en OuterBody som scenens yttersta Body. En InnerBody ritas alltid blå.</summary>
        public static readonly Color OuterBodyColor = Color.DarkOrange;

        /// <summary>En ny, tom Body av sorten <paramref name="kind"/>, att använda som scenens yttersta, med id 1, för en tom scen.</summary>
        public static SceneVerlet NewRoot(SceneBodyKind kind) => new()
        {
            Id = 1,
            Body = kind,
            Radius = MinimumRadius,
            Mass = 1f,
            Color = kind == SceneBodyKind.Inner ? InnerBody.InnerBodyColor : OuterBodyColor,
            Transparent = true
        };

        /// <summary>Vilken sorts Body Verleten är, eller null om den inte är någon. Den yttersta är alltid en Body, som standard en InnerBody.</summary>
        public static SceneBodyKind? KindOf(Scene scene, SceneVerlet verlet) =>
            verlet == scene.RootBody ? verlet.Body ?? SceneBodyKind.Inner : verlet.Body;

        /// <summary>Verletarna som ingår direkt i <paramref name="body"/>: för den yttersta de på översta nivån.</summary>
        public static List<SceneVerlet> Children(Scene scene, SceneVerlet body) =>
            body == scene.RootBody
                ? scene.Verlets.Where(v => v.Parent == null).ToList()
                : scene.Verlets.Where(v => v.Parent == body.Id).ToList();

        /// <summary>
        /// De Verlets i scenen som är fristående, alltså inte ingår i någon Body: utan yttersta Body
        /// (<see cref="Scene.RootBody"/>) varje Verlet på översta nivån, utan Parent, och dessutom varje Verlet vars
        /// Parent pekar på en Verlet som inte finns. Allt inuti en fristående Verlet räknas inte för sig. En Verlet får
        /// aldrig stå fristående, så en scen med sådana ska inte sparas.
        /// </summary>
        public static List<SceneVerlet> FreeVerlets(Scene scene)
        {
            var ids = scene.Verlets.Select(v => v.Id).ToHashSet();
            return scene.Verlets
                .Where(v => v.Parent is int parent ? !ids.Contains(parent) : scene.RootBody == null && v.Body == null)
                .ToList();
        }

        /// <summary>Felmeddelandet om scenen har fristående Verlets, se <see cref="FreeVerlets"/>, annars null.</summary>
        public static string? FreeVerletsError(Scene scene)
        {
            var free = FreeVerlets(scene);
            if (free.Count == 0) return null;
            string which = free.Count <= 10
                ? string.Join(", ", free.Select(v => v.Id))
                : string.Join(", ", free.Take(10).Select(v => v.Id)) + $" och {free.Count - 10} till";
            return $"En Verlet får aldrig stå fristående, utan måste alltid ingå i en InnerBody eller OuterBody. " +
                   $"{(free.Count == 1 ? "Verlet" : "Verletarna")} {which} ingår inte i någon Body." +
                   (scene.RootBody == null ? "\n\nScenen saknar en yttersta Body. Skapa en scen med File > New Body > Inner eller Outer först." : "");
        }

        /// <summary>Alla kroppar i scenen: den yttersta först, om den finns, sedan de bland scenens Verlets.</summary>
        public static IEnumerable<SceneVerlet> All(Scene scene)
        {
            if (scene.RootBody != null) yield return scene.RootBody;
            foreach (var v in scene.Verlets)
                if (v.Body != null) yield return v;
        }

        /// <summary>
        /// De kroppar som <paramref name="verlet"/> ligger i, på alla nivåer uppåt, den närmaste först. Verlets på
        /// översta nivån ligger i scenens yttersta Body, om den finns, och därmed alla Verlets i scenen.
        /// </summary>
        public static List<SceneVerlet> EnclosingBodies(Scene scene, SceneVerlet verlet)
        {
            var result = new List<SceneVerlet>();
            var byId = scene.Verlets.ToDictionary(v => v.Id);
            var seen = new HashSet<int>();
            for (var parent = verlet.Parent; parent is int id && seen.Add(id) && byId.TryGetValue(id, out var p); parent = p.Parent)
                if (p.Body != null) result.Add(p);
            if (scene.RootBody != null) result.Add(scene.RootBody);
            return result;
        }

        /// <summary>
        /// Ett felmeddelande om en Body i scenen ligger i en annan Body där den inte får ligga, annars null. En Body får
        /// aldrig ligga i en annan Body, på någon nivå, med ett undantag: en InnerBody får ligga i en annan InnerBody.
        /// En OuterBody får alltså aldrig ligga i någon Body, och ingen Body får ligga i en OuterBody. En Verlet får
        /// ligga i en annan Verlet och i en Body. Se <see cref="Body.NestingRule"/>.
        /// </summary>
        public static string? NestingError(Scene scene)
        {
            var problems = new List<string>();
            foreach (var inner in scene.Verlets.Where(v => v.Body != null))
                foreach (var outer in EnclosingBodies(scene, inner))
                    if (KindOf(scene, inner) == SceneBodyKind.Outer || KindOf(scene, outer) == SceneBodyKind.Outer)
                        problems.Add($"{KindName(scene, inner)} {inner.Id} ligger i {Name(outer)}.");
            if (problems.Count == 0) return null;
            return Body.NestingRule + "\n\n" + string.Join("\n", problems);

            string Name(SceneVerlet b) => b == scene.RootBody ? $"scenens yttersta {KindName(scene, b)}" : $"{KindName(scene, b)} {b.Id}";
        }

        private static string KindName(Scene scene, SceneVerlet body) => KindOf(scene, body) == SceneBodyKind.Outer ? "OuterBody" : "InnerBody";

        /// <summary>
        /// Ett felmeddelande om scenens kroppar inte går att räkna ut, annars null: om en Body ligger där den inte får,
        /// se <see cref="NestingError"/>, eller om en OuterBody innehåller färre än <see cref="OuterBody.MinimumVerlets"/>
        /// Verlets. Då ska Iterate inte köras.
        /// </summary>
        public static string? Validate(Scene scene)
        {
            if (NestingError(scene) is { } nested) return nested;
            var problems = new List<string>();
            foreach (var body in All(scene))
            {
                if (KindOf(scene, body) != SceneBodyKind.Outer) continue;
                int count = Children(scene, body).Count;
                if (count >= OuterBody.MinimumVerlets) continue;
                string name = body == scene.RootBody ? "Scenens yttersta OuterBody" : $"OuterBody {body.Id}";
                problems.Add($"{name} innehåller {count} Verlets.");
            }
            if (problems.Count == 0) return null;
            return $"En OuterBody måste alltid innehålla minst {OuterBody.MinimumVerlets} Verlets.\n\n" + string.Join("\n", problems);
        }

        /// <summary>
        /// Räknar ut radie och position för varje Body i scenen ur de Verlets som ingår i den, inifrån och ut: en
        /// InnerBody som den minsta cirkeln runt dem, där en InnerBody i den räknas genom sina Verlets, rekursivt, och en
        /// OuterBody som den största tomma cirkeln mellan dem. En annan Verlet, även en med egna inre, räknas som ett klot.
        /// Radien blir minst <see cref="MinimumRadius"/>. Massa, färg och allt annat lämnas som det är. En tom InnerBody
        /// behåller sin position.
        /// </summary>
        /// <exception cref="InvalidOperationException">Om <see cref="Validate"/> ger ett fel.</exception>
        public static void Update(Scene scene)
        {
            if (Validate(scene) is { } error) throw new InvalidOperationException(error);
            var done = new HashSet<SceneVerlet>(ReferenceEqualityComparer.Instance);
            // Den yttersta först, med allt i den; sedan kroppar som inte nås därifrån, t.ex. en InnerBody i en vanlig Verlet.
            foreach (var body in All(scene).ToList())
                if (!done.Contains(body)) Build(body);

            Body Build(SceneVerlet body)
            {
                var verlets = Children(scene, body)
                    .Select(v => KindOf(scene, v) == SceneBodyKind.Inner ? Build(v) : new Verlet(v.X, v.Y, v.Z, v.Radius, v.Mass, v.Color))
                    .ToList();
                Body built = KindOf(scene, body) == SceneBodyKind.Outer
                    ? new OuterBody(verlets, body.Color)
                    : new InnerBody(verlets);
                if (built is not InnerBody inner || inner.InnerVerlets().Any()) body.Position = built.Position;
                body.Radius = MathF.Max(MinimumRadius, built.Radius);
                done.Add(body);
                return built;
            }
        }
    }
}

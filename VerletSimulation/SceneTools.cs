namespace VerletSimulation;

/// <summary>Det som skript ofta behöver göra med en scen.</summary>
public static class SceneTools
{
    /// <summary>De Verlets som ligger direkt inuti <paramref name="verlet"/>.</summary>
    public static List<SceneVerlet> Inner(this Scene scene, SceneVerlet verlet) =>
        [.. scene.Verlets.Where(v => v.Parent == verlet.Id)];

    /// <summary>Alla Verlets som ligger inuti <paramref name="verlet"/>, på alla nivåer.</summary>
    public static List<SceneVerlet> AllInner(this Scene scene, SceneVerlet verlet)
    {
        var all = scene.Inner(verlet);
        for (int i = 0; i < all.Count; i++) all.AddRange(scene.Inner(all[i]));
        return all;
    }

    /// <summary>Flyttar en Verlet till <paramref name="position"/>, och allt inuti den lika mycket.</summary>
    public static void MoveTo(this Scene scene, SceneVerlet verlet, Vector3 position)
    {
        var delta = position - verlet.Position;
        foreach (var inner in scene.AllInner(verlet)) inner.Position += delta;
        verlet.Position = position;
    }

    /// <summary>
    /// Lägger till en kopia av en Verlet, med allt inuti den och alla deras constraints, ytor och volymer, på samma plats som originalet.
    /// Constraints mot andra Verlets, till exempel att den ska vara inuti skålen, gäller också kopian. Returnerar kopian.
    /// </summary>
    public static SceneVerlet Copy(this Scene scene, SceneVerlet verlet)
    {
        var originals = scene.AllInner(verlet).Prepend(verlet).ToList();
        var copyOf = new Dictionary<int, SceneVerlet>();
        foreach (var original in originals)
        {
            var copy = original.CopyProperties();
            copy.Id = scene.NextId();
            copy.Position = original.Position;
            scene.Verlets.Add(copy);
            copyOf[original.Id] = copy;
        }
        int Map(int id) => copyOf.TryGetValue(id, out var copy) ? copy.Id : id;
        foreach (var original in originals)
            if (original.Parent is int parent) copyOf[original.Id].Parent = Map(parent);
        scene.Constraints.AddRange(scene.Constraints.Where(c => copyOf.Keys.Any(c.Involves)).Select(c => c.CopyFor(Map)).ToList());
        scene.Figures.AddRange(scene.Figures.Where(s => s.Corners.All(copyOf.ContainsKey)).Select(s => s.CopyFor(Map)).ToList());
        scene.DropBrokenSurfaces(); // en kopia av bara några av en ytas hörn har ingen egen yta
        return copyOf[verlet.Id];
    }

    /// <summary>Tar bort en Verlet, med allt inuti den och alla deras constraints.</summary>
    public static void RemoveWithInner(this Scene scene, SceneVerlet verlet)
    {
        foreach (var v in scene.AllInner(verlet).Append(verlet).ToList()) scene.Remove(v);
    }

    /// <summary>Ser till att alla <paramref name="verlets"/> stöter i varandra: en constraint utanför mellan varje par som saknar en.</summary>
    public static void KeepApart(this Scene scene, IReadOnlyList<SceneVerlet> verlets)
    {
        var existing = scene.Constraints.Where(c => c.Type == SceneConstraintType.Outside)
            .Select(c => (Math.Min(c.A, c.B), Math.Max(c.A, c.B))).ToHashSet();
        for (int i = 0; i < verlets.Count; i++)
            for (int j = i + 1; j < verlets.Count; j++)
            {
                int a = verlets[i].Id, b = verlets[j].Id;
                if (existing.Add((Math.Min(a, b), Math.Max(a, b))))
                    scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Outside, A = a, B = b });
            }
    }

    /// <summary>
    /// En slumpvis plats inuti <paramref name="container"/> för ett klot med radien <paramref name="radius"/>, där det inte går in
    /// i någon av <paramref name="others"/>. Med <paramref name="height"/> väljs helst en plats på den höjden (y). Kastar InvalidOperationException om ingen ledig plats hittas.
    /// </summary>
    public static Vector3 FreePlace(SceneVerlet container, float radius, IEnumerable<SceneVerlet> others, Random random, float? height = null)
    {
        var occupied = others.ToList();
        float reach = container.Radius - radius;
        for (int attempt = 0; attempt < 100_000 && reach >= 0f; attempt++)
        {
            float Next() => random.NextSingle() * 2f - 1f;
            var offset = new Vector3(Next(), Next(), Next());
            if (offset.LengthSquared() > 1f) continue; // i kuben men utanför klotet
            var place = container.Position + offset * reach;
            if (height is float y && attempt < 50_000)
            {
                place.Y = y;
                if (Vector3.Distance(place, container.Position) > reach) continue;
            }
            if (occupied.All(v => Vector3.Distance(v.Position, place) >= v.Radius + radius)) return place;
        }
        throw new InvalidOperationException($"Det finns ingen ledig plats för ett klot med radien {radius:0.###} m inuti Verlet {container.Id}.");
    }
}

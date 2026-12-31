using System.Numerics;
using System.Text.Json;

namespace VerletCore
{
    /// <summary>
    /// En gemensam Verlet, som fotbollen: den ligger i en egen fil i Data/VerletEditor, och scenerna pekar på filen med
    /// <see cref="SceneVerlet.SharedFrom"/>. När en scen öppnas får den det som står i filen: radien, massan, texturen, Texture Scale och allt
    /// som är inuti. Scenen bestämmer bara var den ligger och hur den är vriden. Scenfilen har också en kopia, som används om filen inte finns.
    /// </summary>
    public static class SharedVerlets
    {
        /// <summary>Skillnader mindre än så här, i meter, är bara avrundning.</summary>
        private const float Tolerance = 1e-4f;

        /// <summary>En Verlet med allt som är inuti den, och de constraints som bara gäller dem.</summary>
        private sealed record Part(Scene Scene, List<SceneVerlet> Verlets, List<SceneConstraint> Constraints)
        {
            public SceneVerlet Outer => Verlets[0];

            public static Part Of(Scene scene, SceneVerlet outer)
            {
                var ids = new HashSet<int> { outer.Id };
                for (int before = 0; before != ids.Count;)
                {
                    before = ids.Count;
                    foreach (var v in scene.Verlets)
                        if (v.Parent is int parent && ids.Contains(parent)) ids.Add(v.Id);
                }
                return new Part(scene, [outer, .. scene.Verlets.Where(v => v != outer && ids.Contains(v.Id))],
                                [.. scene.Constraints.Where(c => ids.Contains(c.A) && ids.Contains(c.B))]);
            }

            private Dictionary<int, int> Places => Verlets.Select((v, i) => (v.Id, i)).ToDictionary(p => p.Id, p => p.i);

            /// <summary>Om de är uppbyggda likadant, med lika många Verlets i varandra på samma sätt.</summary>
            public bool SameStructure(Part other)
            {
                if (Verlets.Count != other.Verlets.Count) return false;
                var (own, others) = (Places, other.Places);
                return Enumerable.Range(1, Verlets.Count - 1).All(i => own[Verlets[i].Parent!.Value] == others[other.Verlets[i].Parent!.Value]);
            }

            /// <summary>Constraints med Verletarnas platser i stället för id, så att de går att jämföra mellan två scener.</summary>
            public List<string> Rules()
            {
                var places = Places;
                return [.. Constraints.Select(c => JsonSerializer.Serialize(c.CopyFor(id => places.GetValueOrDefault(id, -1)), Scene.JsonOptions)).Order(StringComparer.Ordinal)];
            }
        }

        /// <summary>Den gemensamma filen med namnet, i Data/VerletEditor eller en mapp i den, eller null.</summary>
        public static string? FileOf(string name)
        {
            if (DataFolder.Find(DataFolder.EditorScenes) is not { } folder || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            return Directory.EnumerateFiles(folder, $"{name}.{SceneFileName.Extension}", SearchOption.AllDirectories).FirstOrDefault();
        }

        /// <summary>Verleten i filen, eller null om den inte går att använda: den ska ha en enda Verlet ytterst, och inga ytor, volymer eller rörelser.</summary>
        private static Part? Read(string name)
        {
            try
            {
                if (FileOf(name) is not { } path) return null;
                var scene = Scene.Load(path);
                SceneRoot.Detach(scene);
                var top = scene.Verlets.Where(v => v.Parent == null).ToList();
                return top.Count == 1 && scene.Figures.Count == 0 && !MotionConstraints.In(scene).Any() ? Part.Of(scene, top[0]) : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { return null; }
        }

        /// <summary>Ger alla gemensamma Verlets i scenen det som står i deras filer. Returnerar namnen på de filer som inte gick att använda.</summary>
        public static List<string> Update(Scene scene)
        {
            var missing = new List<string>();
            foreach (var group in scene.Verlets.Where(v => v.SharedFrom != null).GroupBy(v => v.SharedFrom!).ToList())
            {
                if (Read(group.Key) is not { } model) { missing.Add(group.Key); continue; }
                foreach (var outer in group.ToList())
                    if (scene.Verlets.Contains(outer) && Part.Of(scene, outer) is var part && Differs(part, model)) Replace(part, model);
            }
            return missing;
        }

        /// <summary>De gemensamma Verlets i scenen som har ändrats, så att de inte längre är som i sin fil.</summary>
        public static List<SceneVerlet> Changed(Scene scene) =>
            [.. scene.Verlets.Where(v => v.SharedFrom != null).GroupBy(v => v.SharedFrom!)
                .SelectMany(g => Read(g.Key) is { } model ? g.Where(v => Differs(Part.Of(scene, v), model)) : [])];

        /// <summary>Sparar Verleten, med allt inuti den, som den gemensamma i sin fil. Den läggs med mitten i origo.</summary>
        public static void SaveShared(Scene scene, SceneVerlet outer)
        {
            string path = FileOf(outer.SharedFrom!) ?? throw new FileNotFoundException($"{outer.SharedFrom}.{SceneFileName.Extension} finns inte.");
            var part = Part.Of(scene, outer);
            var shared = new Scene { Camera = Scene.Load(path).Camera };
            foreach (var v in part.Verlets)
            {
                var copy = v.CopyProperties();
                copy.Id = v.Id;
                copy.Position = v.Position - outer.Position;
                copy.Parent = v == outer ? null : v.Parent;
                shared.Verlets.Add(copy);
            }
            shared.Constraints.AddRange(part.Constraints.Select(c => c.CopyFor(id => id)));
            shared.RenumberVerlets();
            shared.NumberConstraints();
            SceneRoot.SaveWithRoot(shared, path);
        }

        private static bool Differs(Part a, Part b) =>
            !a.SameStructure(b) || a.Verlets.Zip(b.Verlets).Any(p => Differs(p.First, p.Second)) || !a.Rules().SequenceEqual(b.Rules());

        // Var de ligger jämförs inte: det bestäms av scenen, och de fasta avstånden håller ihop formen.
        private static bool Differs(SceneVerlet a, SceneVerlet b) =>
            MathF.Abs(a.Radius - b.Radius) > Tolerance || a.Mass != b.Mass || a.Color.ToArgb() != b.Color.ToArgb() || a.Pinned != b.Pinned
            || a.Texture != b.Texture || a.TextureScale != b.TextureScale || a.Friction != b.Friction || a.Transparent != b.Transparent;

        private static void Replace(Part part, Part model)
        {
            var scene = part.Scene;
            var outer = part.Outer;
            bool same = part.SameStructure(model);
            var turn = same ? TurnBetween(model, part) : Quaternion.Identity;

            var newIds = new Dictionary<int, int>();
            var target = new List<SceneVerlet> { outer };
            if (same) target = part.Verlets;
            else
            {
                foreach (var v in part.Verlets.Skip(1)) scene.Remove(v);
                foreach (var v in model.Verlets.Skip(1))
                {
                    var added = new SceneVerlet { Id = scene.NextId() };
                    scene.Verlets.Add(added);
                    target.Add(added);
                }
            }
            for (int i = 0; i < target.Count; i++) newIds[model.Verlets[i].Id] = target[i].Id;
            for (int i = 0; i < target.Count; i++)
            {
                var (to, from) = (target[i], model.Verlets[i]);
                (to.Radius, to.Mass, to.Color, to.Pinned) = (from.Radius, from.Mass, from.Color, from.Pinned);
                (to.Texture, to.TextureScale, to.Friction, to.Transparent) = (from.Texture, from.TextureScale, from.Friction, from.Transparent);
                if (i == 0) continue;
                to.Parent = newIds[from.Parent!.Value];
                to.Position = outer.Position + Vector3.Transform(from.Position - model.Outer.Position, turn);
            }
            var old = part.Constraints.ToHashSet();
            scene.Constraints.RemoveAll(old.Contains);
            scene.Constraints.AddRange(model.Constraints.Select(c => c.CopyFor(id => newIds[id])));
            scene.NumberConstraints();
        }

        /// <summary>Hur <paramref name="to"/> är vriden jämfört med <paramref name="from"/>, efter de två första inre som pekar ut en riktning var.</summary>
        private static Quaternion TurnBetween(Part from, Part to)
        {
            for (int i = 1; i < from.Verlets.Count; i++)
                for (int j = i + 1; j < from.Verlets.Count; j++)
                    if (Axes(from, i, j) is { } a && Axes(to, i, j) is { } b)
                        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(Matrix4x4.Transpose(a) * b));
            return Quaternion.Identity;

            static Matrix4x4? Axes(Part part, int i, int j)
            {
                Vector3 p = part.Verlets[i].Position - part.Outer.Position, q = part.Verlets[j].Position - part.Outer.Position;
                var normal = Vector3.Cross(p, q);
                if (p.Length() < 1e-3f || normal.Length() < 1e-2f * p.Length() * q.Length() || q.Length() < 1e-3f) return null;
                Vector3 x = Vector3.Normalize(p), z = Vector3.Normalize(normal), y = Vector3.Cross(z, x);
                return new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
            }
        }
    }
}

using System.Numerics;

namespace VerletMotionCore
{
    /// <summary>
    /// Scenens egen Verlet: den minsta sfär som helt omsluter alla Verlets på översta nivån, med deras
    /// radier medräknade. Ovanifrån och från sidan syns den som den minsta cirkeln runt dem, när de
    /// ligger i samma plan.
    ///
    /// Medan scenen redigeras finns den inte bland scenens Verlets, så att alla Verlets kan markeras
    /// som vanligt. Vyn ritar ringen och räknar om den varje gång, så att den alltid följer när Verlets
    /// flyttas, läggs till, tas bort eller ändrar radie. När scenen sparas läggs den till i filen som
    /// en vanlig Verlet, som Verlets på översta nivån pekar på med parent och har en constraint inuti
    /// mot. När filen öppnas tas den bort igen, och när filen importeras blir den den sammansatta Verleten.
    /// </summary>
    public static partial class SceneRoot
    {
        /// <summary>Färgen på ringen runt en sammansatt Verlet, som scenens egen Verlet och den omslutande runt en kropp.</summary>
        public static readonly Color CompositeColor = Color.FromArgb(190, 200, 225);

        /// <summary>
        /// Scenens egen Verlet i en sparad scen: den enda Verleten på översta nivån, när den är markerad som Body,
        /// även om den är tom. I en fil från en äldre version, utan markering, är det den enda Verleten på översta
        /// nivån när den har inre Verlets och är lika stor som den minsta sfären runt dem. Annars null, t.ex. när
        /// en ensam sammansatt Verlet har marginal runt sina inre.
        /// </summary>
        public static SceneVerlet? Find(Scene scene)
        {
            var top = scene.Verlets.Where(v => v.Parent == null).ToList();
            if (top.Count != 1) return null;
            var root = top[0];
            if (root.Body != null) return root;
            var children = scene.Verlets.Where(v => v.Parent == root.Id).ToList();
            if (children.Count == 0) return null;
            var (center, radius) = Enclosing(children);
            float tolerance = 1e-3f * MathF.Max(1f, radius);
            return Vector3.Distance(center, root.Position) <= tolerance && MathF.Abs(radius - root.Radius) <= tolerance ? root : null;
        }

        /// <summary>
        /// Tar bort scenens egen Verlet ur en öppnad scen och gör den till scenens yttersta Body,
        /// <see cref="Scene.RootBody"/>, som den också returnerar. Verlets som låg i den hamnar på översta nivån,
        /// och deras constraints inuti mot den tas bort; andra constraints mot den behålls, med dess id. En scen utan en sådan Verlet, t.ex. från en äldre version, får
        /// en ny, tom InnerBody som yttersta, så att ingen Verlet står fristående. En sammansatt Verlet, som andra pekar
        /// på men som inte är markerad som Body, förblir en vanlig Verlet.
        /// </summary>
        /// <exception cref="InvalidDataException">Om en Body i scenen ligger där den inte får, t.ex. en OuterBody i den yttersta; se SceneBodies.NestingError.</exception>
        public static SceneVerlet Detach(Scene scene)
        {
            var root = Find(scene);
            if (root != null)
            {
                scene.Verlets.Remove(root);
                // Constraints inuti från Verlets i den mot den lade SaveWithRoot till och tas bort. Andra constraints mot
                // den, som användaren har lagt till, behålls: den yttersta Bodyn kan ingå i constraints som en vanlig Verlet.
                var children = scene.Verlets.Where(v => v.Parent == root.Id).Select(v => v.Id).ToHashSet();
                scene.Constraints.RemoveAll(c => c.Type == SceneConstraintType.Inside && c.B == root.Id && children.Contains(c.A));
                foreach (var v in scene.Verlets.Where(v => v.Parent == root.Id)) v.Parent = null;
                root.Body ??= SceneBodyKind.Inner;
                root.Parent = null;
            }
            else
            {
                root = SceneBodies.NewRoot(SceneBodyKind.Inner);
                root.Id = scene.NextId();
                var top = scene.Verlets.Where(v => v.Parent == null).ToList();
                if (top.Count > 0)
                {
                    (root.Position, root.Radius) = Enclosing(top);
                    root.Mass = top.Sum(v => v.Mass);
                }
            }
            scene.RootBody = root;
            // Alla Verlets ligger nu i den yttersta Bodyn: en Body bland dem måste få ligga där.
            if (SceneBodies.NestingError(scene) is { } nested) throw new InvalidDataException(nested);
            return root;
        }

        /// <summary>
        /// Sparar scenen med dess egen Verlet, scenens yttersta Body: en Verlet med Verlets på översta nivån som inre,
        /// som de pekar på med parent. Den sparas med sin sort, sin färg och den radie och position som räknades ut
        /// senast, vid Iterate, och med Verletarnas sammanlagda massa. Är den en InnerBody får varje Verlet på översta
        /// nivån en constraint inuti mot den, så att den hänger ihop som sammansatt Verlet när scenen importeras; en
        /// OuterBody får inga. Den sparas även när den är tom, så att sorten följer med. En scen utan yttersta Body
        /// får en InnerBody runt Verlets på översta nivån, som förr. Filen skrivs som en hierarki, i version 4 (se
        /// Scene.ToTreeJson): den yttersta Bodyn med sin typ, och allt den innehåller inuti den, på alla nivåer. Den
        /// öppna scenen ändras inte.
        /// </summary>
        public static void SaveWithRoot(Scene scene, string path)
        {
            var top = scene.Verlets.Where(v => v.Parent == null).ToList();
            if (top.Count == 0 && scene.RootBody == null)
            {
                scene.SaveTree(path);
                return;
            }

            var root = scene.RootBody?.CopyProperties() ?? new SceneVerlet { Color = CompositeColor, Body = SceneBodyKind.Inner };
            // Den yttersta Bodyn behåller sitt id, så att constraints som användaren har lagt till mot den följer med.
            // Har en Verlet samma id, vilket inte ska hända, får den ett nytt, och constraints mot den pekas om i filen.
            int? oldId = scene.RootBody?.Id;
            root.Id = oldId is int id && id > 0 && scene.Verlets.All(v => v.Id != id) ? id : scene.NextId();
            var renamed = oldId is int old && old != root.Id
                ? scene.Constraints.Select((c, i) => (i, c)).Where(p => p.c.Involves(old)).ToList()
                : [];
            foreach (var (i, c) in renamed) scene.Constraints[i] = c.CopyFor(x => x == oldId ? root.Id : x);
            if (scene.RootBody != null) root.Position = scene.RootBody.Position;
            else (root.Position, root.Radius) = Enclosing(top);
            root.Radius = MathF.Max(SceneBodies.MinimumRadius, root.Radius);
            root.Mass = top.Count > 0 ? top.Sum(v => v.Mass) : MathF.Max(root.Mass, 1f);
            var inside = root.Body == SceneBodyKind.Outer ? [] :
                top.Where(v => !scene.Constraints.Any(c => c.Type == SceneConstraintType.Inside && c.A == v.Id && c.B == root.Id))
                   .Select(v => new SceneConstraint { Type = SceneConstraintType.Inside, A = v.Id, B = root.Id }).ToList();

            foreach (var v in top) v.Parent = root.Id;
            scene.Verlets.Insert(0, root);
            scene.Constraints.AddRange(inside);
            try
            {
                scene.SaveTree(path);
            }
            finally
            {
                scene.Verlets.Remove(root);
                foreach (var c in inside) scene.Constraints.Remove(c);
                foreach (var v in top) v.Parent = null;
                foreach (var (i, c) in renamed) scene.Constraints[i] = c;
            }
        }

        // ---- Minsta omslutande sfär ----

        /// <summary>
        /// Den minsta sfär som helt omsluter alla <paramref name="verlets"/>, med radierna medräknade.
        /// Räknas med Welzls algoritm för klot. Radien sätts till sist så att varje Verlet säkert är
        /// helt inuti, även om avrundningar skulle ge en något för liten sfär.
        /// </summary>
        public static (Vector3 center, float radius) Enclosing(IEnumerable<SceneVerlet> verlets) =>
            Enclosing(verlets.Select(v => (v.Position, v.Radius)));

        /// <summary>Den minsta sfär som helt omsluter alla klot, givna som medelpunkt och radie; se <see cref="EnclosingSphere"/>.</summary>
        public static (Vector3 center, float radius) Enclosing(IEnumerable<(Vector3 center, float radius)> spheres) =>
            EnclosingSphere.Of(spheres);
    }
}

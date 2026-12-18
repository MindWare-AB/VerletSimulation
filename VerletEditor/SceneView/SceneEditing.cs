using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Ändringar av scenen i SceneView som gäller hela markeringen eller ett helt skelett: ta bort, duplicera och importera.</summary>
    internal sealed class SceneEditing
    {
        private readonly SceneView _owner;

        internal SceneEditing(SceneView owner) => _owner = owner;

        /// <summary>
        /// Tar bort det markerade: de markerade constraints, och de markerade Verlets tillsammans med
        /// alla constraints de ingår i. Med <paramref name="verlets"/> eller <paramref name="constraints"/>
        /// false tas bara den andra sorten bort, som Verlet > Remove och Constraint > Remove gör.
        /// </summary>
        public void DeleteSelected(bool verlets = true, bool constraints = true)
        {
            if (_owner.Scene == null) return;
            var removeVerlets = verlets ? _owner.Selection._selectedVerlets.ToList() : [];
            int removedConstraints = constraints ? _owner.Scene.Constraints.RemoveAll(_owner.Selection.IsSelectedConstraint) : 0;
            if (removeVerlets.Count == 0 && removedConstraints == 0) return;

            // En sammansatt Verlet tas bort tillsammans med allt den innehåller.
            var ids = _owner.Composites.WithDescendants(removeVerlets).Select(v => v.Id).ToHashSet();
            removedConstraints += _owner.Scene.Constraints.RemoveAll(c => ids.Contains(c.A) || ids.Contains(c.B) || (c.Joint is int j && ids.Contains(j)));
            _owner.Scene.Verlets.RemoveAll(v => ids.Contains(v.Id));
            _owner.Scene.DropBrokenTwists();

            _owner.SetStatusMessage(removeVerlets.Count switch
            {
                0 => $"{removedConstraints} constraints togs bort.",
                1 => $"Verlet {removeVerlets[0].Id} och {removedConstraints} constraints togs bort.",
                _ => $"{removeVerlets.Count} Verlets och {removedConstraints} constraints togs bort."
            });

            // Det som inte togs bort är fortfarande markerat.
            var keepVerlets = _owner.Selection._selectedVerlets.Where(v => !ids.Contains(v.Id)).ToList();
            var remaining = new HashSet<SceneConstraint>(_owner.Scene.Constraints, ReferenceEqualityComparer.Instance);
            var keepConstraints = _owner.Selection._selectedConstraints.Where(remaining.Contains).ToList();
            _owner.Selection.SetSelection(keepVerlets, keepConstraints, (object?)keepConstraints.LastOrDefault() ?? keepVerlets.LastOrDefault());
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        /// <summary>
        /// Gör en kopia av varje markerad Verlet, med nytt id och samma egenskaper, förskjuten i vyns plan
        /// med den största radien bland dem, så att kopiorna syns bredvid originalen. Kopiorna får också
        /// originalens constraints: constraints mellan två markerade Verlets kopieras mellan kopiorna,
        /// och constraints mot en Verlet som inte är markerad kopieras mot samma Verlet, så att en kopia
        /// av en boll i skålen också hålls i skålen. En kopia av en Verlet med constraints för utanför får
        /// dessutom en constraint för utanför mot sitt original, så att de inte går igenom varandra.
        /// Kopiorna blir markerade, så att de kan dras på plats.
        /// </summary>
        public void DuplicateSelected()
        {
            if (_owner.Scene == null || _owner.Selection._selectedVerlets.Count == 0) return;
            _owner.Adding.CancelPending();

            float shift = _owner.Selection._selectedVerlets.Max(v => v.Radius);
            var copyOf = new Dictionary<int, SceneVerlet>();
            // En sammansatt Verlet kopieras med allt den innehåller, och kopiorna av de inre pekar på kopian.
            var originals = _owner.Composites.WithDescendants(_owner.Selection._selectedVerlets);
            foreach (var original in originals)
            {
                var copy = original.CopyProperties();
                copy.Id = _owner.Scene.NextId();
                copy.Position = _owner.Viewport.WithPlane(original.Position, _owner.Viewport.PlaneOf(original.Position) + new Vector2(shift, shift));
                _owner.Scene.Verlets.Add(copy);
                copyOf[original.Id] = copy;
            }
            foreach (var original in originals.Where(v => v.Parent != null))
                copyOf[original.Id].Parent = copyOf.TryGetValue(original.Parent!.Value, out var parentCopy) ? parentCopy.Id : original.Parent;

            int copiedConstraints = 0;
            foreach (var c in _owner.Scene.Constraints.ToList())
            {
                if (!copyOf.Keys.Any(c.Involves)) continue;
                _owner.Scene.Constraints.Add(c.CopyFor(id => copyOf.TryGetValue(id, out var copied) ? copied.Id : id));
                copiedConstraints++;
            }
            // Bara de markerade får en constraint för utanför mot sitt original; de inre ligger i var sin ring.
            foreach (var original in _owner.Selection._selectedVerlets)
            {
                var copy = copyOf[original.Id];
                if (_owner.Scene.Constraints.Any(c => c.Type == SceneConstraintType.Outside && c.Involves(original.Id) && !c.Involves(copy.Id)))
                {
                    _owner.Scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Outside, A = original.Id, B = copy.Id });
                    copiedConstraints++;
                }
            }

            var copies = _owner.Selection._selectedVerlets.Select(v => copyOf[v.Id]).ToList();
            _owner.Composites.ResetCompositePositions();
            _owner.Selection.SetSelection(copies, [], copies[^1]);
            _owner.SetStatusMessage(copies.Count == 1
                ? $"Verlet {copies[0].Id} är en kopia, med {copiedConstraints} constraints."
                : $"{copies.Count} Verlets kopierades, med {copiedConstraints} constraints.");
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        /// <summary>
        /// Verlet > Import: lägger till allt i <paramref name="imported"/> i den öppna scenen som en enda
        /// sammansatt Verlet, utan att ta bort något som redan finns. Den sammansatta är en ring som omsluter
        /// de importerade Verlets, med deras sammanlagda massa, och varje importerad Verlet på översta nivån
        /// får en constraint för inuti mot ringen. De importerade Verlets och constraints får nya id efter
        /// scenens största, så att de inte krockar, och positionerna behålls. Den sammansatta blir markerad.
        /// </summary>
        /// <summary>
        /// File > Import Motion: lägger till ett skelett som Verlets och constraints. Varje led blir en
        /// Verlet, och varje ben mellan två leder en constraint för fast avstånd med benets längd. Varje stag
        /// blir också en constraint för fast avstånd, med avståndet mellan lederna som det är nu. Hela kroppen
        /// läggs i en ny omslutande Verlet med massan <paramref name="totalMass"/>, se <see cref="TestScene.AddEnclosing"/>:
        /// den minsta ringen runt lederna, som var och en har en constraint inuti mot den. Den hålls sedan så liten
        /// som möjligt, se <see cref="SceneComposites.FitEnclosing"/>.
        ///
        /// Den nya omslutande Verleten innehåller bara kroppens leder, och inga Verlets som redan finns i scenen
        /// flyttas eller ändras. Kroppen läggs därför där dess ring inte överlappar någon av dem, se
        /// <see cref="FreeSpotForBody"/>, så att ringen inte heller ser ut att omsluta dem eller knuffar dem i ett test.
        ///
        /// Är en Verlet markerad, <paramref name="container"/>, läggs den omslutande Verleten inuti den: kroppen
        /// flyttas till en ledig plats inuti den, så nära dess mitt som möjligt, ringen får en constraint inuti mot
        /// den, och den markerade blir en sammansatt Verlet som ringen ingår i. En omslutande Verlet runt en annan
        /// kropp tar inte emot en ny kropp, eftersom den då skulle växa runt båda; då läggs kroppen fristående.
        /// Annars ligger kroppen fristående, där den lästes in eller, om platsen är upptagen, åt höger om det som
        /// finns där. Den omslutande Verleten markeras. Returnerar vilken Verlet varje led blev, med ledens namn.
        /// </summary>
        public Dictionary<string, int> AddSkeleton(IReadOnlyList<(string name, Vector3 position, Color color)> joints,
                                                   IReadOnlyList<(string a, string b)> bones,
                                                   IReadOnlyList<(string a, string b)> braces,
                                                   IReadOnlyList<MotionAngle> angles,
                                                   float radius, float mass, float totalMass, string sourceName,
                                                   SceneVerlet? container = null)
        {
            if (_owner.Scene == null) return [];
            _owner.Adding.CancelPending();
            if (container != null && !_owner.Scene.Verlets.Contains(container)) container = null;
            string note = "";
            if (container is { Enclosing: true })
            {
                note = $" Verlet {container.Id} omsluter redan en annan kropp och tar inte emot en till, så den nya ligger fristående.";
                container = null;
            }

            // Kroppen flyttas, utan att vridas, till en plats där ringen runt den inte överlappar något som redan finns.
            var (bodyCenter, bodyRadius) = SceneRoot.Enclosing(joints.Select(j => (j.position, radius)));
            var (spot, free) = FreeSpotForBody(bodyCenter, bodyRadius, container);
            var shift = spot - bodyCenter;
            joints = joints.Select(j => (j.name, j.position + shift, j.color)).ToList();

            var ids = TestScene.AddSkeletonTo(_owner.Scene, joints, bones, braces, angles, radius, mass);
            var enclosing = TestScene.AddEnclosing(_owner.Scene, ids.Values, totalMass);
            string where = "fristående";
            if (container != null)
            {
                enclosing.Parent = container.Id;
                _owner.Scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Inside, A = enclosing.Id, B = container.Id });
                where = enclosing.Radius <= container.Radius
                    ? $"inuti Verlet {container.Id}"
                    : $"inuti Verlet {container.Id}, men den är för liten för kroppen ({container.Radius:0.###} m mot {enclosing.Radius:0.###} m), så constraint inuti är inte uppfylld förrän den görs större";
                if (!free && enclosing.Radius <= container.Radius)
                    note += $" Det fanns ingen ledig plats i Verlet {container.Id}, så kroppen ligger i dess mitt och överlappar det som redan finns där.";
            }
            else if (shift.X != 0f) where += $", {shift.X:0.##} m åt sidan så att den inte överlappar något som redan finns";
            _owner.Composites.ResetCompositePositions();
            _owner.Selection.SetSelection([enclosing], [], enclosing);
            _owner.SetStatusMessage($"Skelettet från {sourceName}: {ids.Count} leder blev Verlets i den omslutande Verlet {enclosing.Id}, {where}, med {bones.Count} ben och {braces.Count} stag som constraints för fast avstånd och {angles.Count} vinklar vid lederna.{note}");
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
            return ids;
        }

        /// <summary>
        /// Var en ny kropp med en omslutande ring med mitten <paramref name="center"/> och radien <paramref name="radius"/>
        /// kan läggas utan att ringen överlappar något som redan finns, med <see cref="TestScene.BodyGap"/> emellan.
        /// Ringen flyttas bara åt sidan, längs x, som syns i både sidvyn och vyn uppifrån. Överlapp räknas i vyns plan.
        ///
        /// Fristående: det som ligger på översta nivån, alla Verlets utan Parent, är i vägen, och ringen flyttas från
        /// där kroppen lästes in åt höger förbi det, så att den aldrig hamnar inuti något. Inuti
        /// <paramref name="container"/>: det som redan ligger i den, med Parent eller en constraint inuti mot den, är i
        /// vägen, och ringen ska rymmas helt i den. Platser i höjd med dess mitt prövas, från mitten och utåt åt båda
        /// håll; finns ingen ledig blir det mitten, och free är false.
        /// </summary>
        private (Vector3 spot, bool free) FreeSpotForBody(Vector3 center, float radius, SceneVerlet? container)
        {
            var scene = _owner.Scene!;
            float gap = TestScene.BodyGap;
            // Avståndet räknas i vyns plan, som ringen ritas i: det är aldrig större än i rummet, så en Verlet som bara
            // ligger på ett annat djup, i den koordinat som inte syns, räknas också som i vägen.
            float Seen(Vector3 a, Vector3 b) => Vector2.Distance(_owner.Viewport.PlaneOf(a), _owner.Viewport.PlaneOf(b));
            bool Blocked(Vector3 at, IEnumerable<SceneVerlet> others) =>
                others.Any(o => Seen(o.Position, at) < o.Radius + radius + gap);

            if (container == null)
            {
                var top = scene.Verlets.Where(v => v.Parent == null).ToList();
                var at = center;
                // Varje varv flyttar ringen förbi en Verlet i vägen, åt höger, så det tar som mest ett varv per Verlet.
                for (int attempt = 0; attempt <= top.Count; attempt++)
                {
                    var blocking = top.Where(o => Seen(o.Position, at) < o.Radius + radius + gap).ToList();
                    if (blocking.Count == 0) return (at, true);
                    at.X = blocking.Max(o => o.X + o.Radius) + radius + gap;
                }
                return (at, false);
            }

            var insideIds = scene.Constraints.Where(c => c.Type == SceneConstraintType.Inside && c.B == container.Id).Select(c => c.A).ToHashSet();
            var contents = scene.Verlets.Where(v => v.Parent == container.Id || insideIds.Contains(v.Id)).ToList();
            var middle = container.Position;
            float room = container.Radius - radius;
            if (room >= 0f)
            {
                float step = MathF.Max(0.01f, MathF.Min(radius, room) / 8f);
                for (float offset = 0f; offset <= room; offset += step)
                    foreach (float sign in offset == 0f ? new[] { 1f } : new[] { 1f, -1f })
                    {
                        var at = middle + new Vector3(sign * offset, 0f, 0f);
                        if (!Blocked(at, contents)) return (at, true);
                    }
            }
            return (middle, contents.Count == 0 || !Blocked(middle, contents));
        }

        public void ImportScene(Scene imported, string sourceName)
        {
            if (_owner.Scene == null) return;
            _owner.Adding.CancelPending();
            if (imported.Verlets.Count == 0)
            {
                _owner.SetStatusMessage($"{sourceName} innehåller inga Verlets, så inget importerades.");
                return;
            }

            // Den sammansatta Verleten är den importerade scenens egen Verlet: den minsta ringen som helt
            // omsluter scenens Verlets på översta nivån. En fil från en äldre version, utan den, får en
            // likadan ring uträknad här.
            var root = SceneRoot.Detach(imported);
            var top = imported.Verlets.Where(v => v.Parent == null).ToList();
            var (center, radius) = SceneRoot.Enclosing(top);

            int nextId = _owner.Scene.NextId();
            var composite = new SceneVerlet
            {
                Id = nextId++,
                Position = center,
                Radius = radius,
                Mass = root?.Mass ?? top.Sum(v => v.Mass),
                Color = root?.Color ?? SceneRenderer.CompositeColor,
                Heavy = root?.Heavy ?? false,
                Transparent = root?.Transparent ?? false
            };

            var idMap = new Dictionary<int, int>();
            var copies = new List<SceneVerlet>();
            foreach (var v in imported.Verlets)
            {
                var copy = v.CopyProperties();
                copy.Id = nextId++;
                copy.Position = v.Position;
                idMap[v.Id] = copy.Id;
                copies.Add(copy);
            }
            // De på översta nivån ingår i ringen; sammansatta Verlets i filen behåller sina inre.
            foreach (var (v, copy) in imported.Verlets.Zip(copies))
                copy.Parent = v.Parent is int parent ? idMap[parent] : composite.Id;

            var constraints = imported.Constraints
                .Select(c => c.CopyFor(id => idMap[id]))
                .ToList();
            // Varje Verlet på översta nivån hålls inuti ringen, så att den sammansatta hänger ihop i simuleringen.
            constraints.AddRange(top.Select(v => new SceneConstraint { Type = SceneConstraintType.Inside, A = idMap[v.Id], B = composite.Id }));

            _owner.Scene.Verlets.Add(composite);
            _owner.Scene.Verlets.AddRange(copies);
            _owner.Scene.Constraints.AddRange(constraints);
            _owner.Composites.ResetCompositePositions();

            _owner.Selection.SetSelection([composite], [], composite);
            _owner.SetStatusMessage($"Verlet {composite.Id} är sammansatt av {copies.Count} Verlets och {constraints.Count} constraints från {sourceName}.");
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }
    }
}

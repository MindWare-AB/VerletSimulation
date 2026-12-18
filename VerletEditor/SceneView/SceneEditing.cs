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
        /// Är en Verlet markerad, <paramref name="container"/>, läggs den omslutande Verleten inuti den: hela kroppen
        /// flyttas så att ringens mitt hamnar i den markerades mitt, ringen får en constraint inuti mot den, och den
        /// markerade blir en sammansatt Verlet som ringen ingår i. Annars ligger kroppen fristående där den lästes in.
        /// Den omslutande Verleten markeras. Returnerar vilken Verlet varje led blev, med ledens namn.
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
            if (container != null)
            {
                // Kroppen flyttas så att ringen runt den hamnar mitt i den markerade Verleten.
                var (center, _) = SceneRoot.Enclosing(joints.Select(j => (j.position, radius)));
                var shift = container.Position - center;
                joints = joints.Select(j => (j.name, j.position + shift, j.color)).ToList();
            }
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
            }
            _owner.Composites.ResetCompositePositions();
            _owner.Selection.SetSelection([enclosing], [], enclosing);
            _owner.SetStatusMessage($"Skelettet från {sourceName}: {ids.Count} leder blev Verlets i den omslutande Verlet {enclosing.Id}, {where}, med {bones.Count} ben och {braces.Count} stag som constraints för fast avstånd och {angles.Count} vinklar vid lederna.");
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
            return ids;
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

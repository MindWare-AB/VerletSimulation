using System.Numerics;
using System.Reflection;

namespace VerletCore
{
    /// <summary>
    /// Kollisionerna i en simulering, i Test > Iterate i VerletEditor och i VerletSimulation. En scen har oftast inga constraints för
    /// utanför mellan sina Verlets, så utan det här går de rakt igenom varandra.
    ///
    /// Verlets som ligger i samma Verlet, eller på översta nivån, krockar med varandra. En Verlet med något inuti sig är bara en första,
    /// snabb kontroll: överlappar två inte händer ingenting, och annars jämförs det som är inuti dem, nivå för nivå, tills det är
    /// tomma Verlets som stöter i varandra. Den yttre stöter alltså aldrig själv i något, vare sig den har en textur eller inte. Det gäller
    /// också constraints för inuti, utanför, yta och volym: en boll av flera Verlets i en skål stannar när en av dem når skålen.
    ///
    /// Par som har en egen constraint mellan sig hoppas över, liksom par där den ena ska vara inuti den andra. Tunga Verlets flyttas
    /// aldrig, eftersom deras inversa massa är 0.
    ///
    /// Två omslutande Verlets, alltså två gubbar, krockar med lederna och delarna mellan dem, se LimbCollisions. Delarna i samma gubbe
    /// krockar inte med varandra.
    ///
    /// En sammansatt Verlets ring följer med sina inre Verlets: i simuleringen är ringen tung, så att gravitationen inte drar i den, och
    /// efter varje kollisionsvarv flyttas den till den minsta sfären runt sina inre. De inres constraints inuti mot sin egen ring tas bort.
    /// Ett fast avstånd till ringen från något utanför den flyttar ringen och dess inre lika mycket. En ring som är tung i scenen rör sig
    /// aldrig och är en fast behållare, som skålen. En omslutande Verlet får också sin radie efter kroppens ställning.
    /// </summary>
    public sealed partial class TestCollisions : Constraint
    {
        private readonly List<(Body A, Body B)> _pairs; // de som kan krocka: alla par på översta nivån, och i varje Verlet med något inuti
        private readonly List<Composite> _composites; // de innersta först, så att en yttre ring följer inre ringar
        private readonly Dictionary<Verlet, int> _index;
        private readonly HashSet<(int, int)> _constrained;
        private readonly HashSet<(int, int)> _nested;
        private readonly Simulation _simulation;
        private readonly Dictionary<(int, int), LimbCollisions> _limbs = []; // för varje par av gubbar eller tomma Verlets som har varit nära varandra

        private TestCollisions(Verlet any, List<(Body A, Body B)> pairs, List<Composite> composites, Dictionary<Verlet, int> index,
                               HashSet<(int, int)> constrained, HashSet<(int, int)> nested, Simulation simulation) : base(any, any)
        {
            _simulation = simulation;
            _index = index;
            _pairs = pairs;
            _composites = composites;
            _constrained = constrained;
            _nested = nested;
        }

        /// <summary>
        /// Lägger till kollisionerna i simuleringen i ett fönster som just har byggt den ur
        /// <paramref name="scene"/>. Simuleringens Verlets ligger i samma ordning som scenens.
        /// Returnerar false om simuleringen inte gick att nå.
        /// </summary>
        public static bool Install(Form window, Scene scene)
        {
            var field = window.GetType().GetFields(BindingFlags.NonPublic | BindingFlags.Instance)
                .FirstOrDefault(f => f.FieldType == typeof(Simulation));
            return field?.GetValue(window) is Simulation simulation && Install(simulation, scene);
        }

        /// <summary>
        /// Lägger till kollisionerna i en simulering som just har byggts ur <paramref name="scene"/> med SceneBuilder,
        /// så att dess Verlets ligger i samma ordning som scenens. Returnerar false om de inte stämmer med scenen.
        /// </summary>
        public static bool Install(Simulation simulation, Scene scene)
        {
            var verlets = simulation.Verlets;
            if (verlets.Count != scene.Verlets.Count || verlets.Count == 0) return false;

            var byId = new Dictionary<int, Verlet>();
            var index = new Dictionary<Verlet, int>();
            for (int i = 0; i < verlets.Count; i++) { byId[scene.Verlets[i].Id] = verlets[i]; index[verlets[i]] = i; }
            (int, int) Key(Verlet a, Verlet b) => PairOf(index, a, b);
            var parentOf = scene.Verlets.Where(v => v.Parent is int p && byId.ContainsKey(p))
                                        .ToDictionary(v => byId[v.Id], v => byId[v.Parent!.Value]);
            var childrenOf = parentOf.GroupBy(kv => kv.Value).ToDictionary(g => g.Key, g => g.Select(kv => kv.Key).ToList());

            List<Verlet> DescendantsOf(Verlet v)
            {
                var result = new List<Verlet>();
                if (childrenOf.TryGetValue(v, out var children))
                    foreach (var child in children) { result.Add(child); result.AddRange(DescendantsOf(child)); }
                return result;
            }
            int Depth(Verlet v) { int d = 0; while (parentOf.TryGetValue(v, out var p) && d < verlets.Count) { v = p; d++; } return d; }

            // Sammansatta Verlets: ringen blir tung i simuleringen och följer sina inre.
            var pinnedInScene = scene.Verlets.Where(v => v.Pinned).Select(v => byId[v.Id]).ToHashSet();
            var enclosing = scene.Verlets.Where(v => v.Enclosing).Select(v => byId[v.Id]).ToHashSet();
            var minRadius = scene.Verlets.Where(v => v.MinRadius != null).ToDictionary(v => byId[v.Id], v => v.MinRadius!.Value);
            // En Verlet runt något tungt, som en yta med tunga hörn, sitter fast med det och är en fast behållare. Annars följde den det som rör
            // sig inuti den, och när något knuffade tillbaka den drogs det rörliga med, tvärs igenom ytan. En kropp får hänga i en tung led.
            foreach (var ring in childrenOf.Keys.Where(r => !enclosing.Contains(r)).ToList())
                if (DescendantsOf(ring).Any(pinnedInScene.Contains)) pinnedInScene.Add(ring);
            var composites = childrenOf.Keys
                .OrderByDescending(Depth)
                .Select(ring => { var all = DescendantsOf(ring); return new Composite(ring, childrenOf[ring], all, all.Where(d => !pinnedInScene.Contains(d)).ToList(), pinnedInScene.Contains(ring), enclosing.Contains(ring), minRadius.GetValueOrDefault(ring)); })
                .ToList();
            foreach (var composite in composites) composite.Ring.IsPinned = true;

            // Det som krockar, nivå för nivå. Lederna i en gubbe är en grupp utan krockar inbördes.
            Body BodyOf(Verlet v)
            {
                var inner = childrenOf.TryGetValue(v, out var children) ? children.Select(BodyOf).ToList() : [];
                var parts = new List<Limb>();
                if (enclosing.Contains(v))
                {
                    var members = DescendantsOf(v).Where(m => !childrenOf.ContainsKey(m)).ToHashSet();
                    parts.AddRange(members.Select(leaf => new Limb(leaf, leaf)));
                    parts.AddRange(simulation.Constraints.OfType<DistanceConstraint>()
                        .Where(c => c.A != c.B && members.Contains(c.A) && members.Contains(c.B)).Select(c => new Limb(c.A, c.B)));
                }
                return new Body(v, inner, parts, inner.Count > 0 ? [.. inner.SelectMany(b => b.Leaves)] : [v]);
            }
            var groups = new List<List<Body>>();
            void AddGroup(List<Body> group)
            {
                if (group.Count > 1) groups.Add(group);
                foreach (var body in group)
                    if (body.Parts.Count == 0 && body.Inner.Count > 0) AddGroup(body.Inner);
            }
            AddGroup([.. verlets.Where(v => !parentOf.ContainsKey(v)).Select(BodyOf)]);

            // Ringen är ett skal som följer sina inre Verlets. Därför, i testsimuleringen:
            //  - De inre Verlets constraints för inuti mot sin egen ring tas bort. De hålls ihop av sina egna
            //    constraints, och ringen flyttas efter dem. Annars drar den stillastående ringen tillbaka
            //    dem vid varje rörelse åt sidan, och den sammansatta Verleten bromsas.
            //  - Constraints för inuti, utanför, yta och volym mellan ringen och något utanför den gäller i stället var och en av de
            //    tomma Verletarna inuti. Annars stannar en gubbe när ringen når skålen, med fötterna i luften, och en boll av flera
            //    Verlets faller som en sten utan att vridas av det den träffar.
            //  - Ett fast avstånd till ringen flyttar ringen med allt inuti.
            var compositeOf = composites.ToDictionary(c => c.Ring);
            // Det som stöter i omvärlden för en Verlet: de tomma inuti den, på alla nivåer, och annars den själv. En fast behållare är sig själv.
            List<Verlet> TouchingOf(Verlet v) => compositeOf.TryGetValue(v, out var comp) && !comp.PinnedInScene
                ? [.. comp.Children.SelectMany(TouchingOf)]
                : [v];
            List<Composite> RingsAmong(params Verlet[] some) => some.Where(compositeOf.ContainsKey).Select(v => compositeOf[v]).ToList();
            var separate = new HashSet<(int, int)>(); // par vars constraint för utanför redan håller isär allt som är inuti dem
            var rebuilt = new List<Constraint>();
            // Det som ligger inuti ringarna följer med när constrainten flyttar dem.
            void Add(Constraint c, List<Composite> carried)
            {
                if (carried.Count > 0) c.Carrying = solve => Carry(carried, solve);
                rebuilt.Add(c);
            }
            foreach (var c in simulation.Constraints)
            {
                // En vinkel löses som den är, mellan de tre Verlets den gäller; ringarna är tunga och rör sig inte av den.
                // En rörelse i scenen gör inget här; den byggs till en MotionConstraint av TestScene.AddMotionConstraints.
                if (c is AngleConstraint or SceneOnlyConstraint)
                {
                    rebuilt.Add(c);
                    continue;
                }
                // Mot en yta eller volym stannar det som är inuti, som mot allt annat. Lederna i en gubbe studsar inte, så att han kan gå på den.
                if (c is TouchConstraint touch)
                {
                    foreach (var part in TouchingOf(c.A))
                    {
                        var own = touch.For(part);
                        var rings = RingsAmong([part, .. touch.Corners]);
                        // Ringen är tung i simuleringen, och farten finns i det som är inuti den.
                        if (rings.Count > 0)
                            own.ContentsOf = v => rings.Find(r => r.Ring == v) is { } composite ? composite.PinnedInScene ? [] : composite.Movable : null;
                        Add(own, rings);
                    }
                    continue;
                }
                compositeOf.TryGetValue(c.A, out var ca);
                compositeOf.TryGetValue(c.B, out var cb);
                // En ring som är tung i scenen följer inte sina inre, se FollowChildren: den är en fast behållare, som
                // skålen. Constraints för inuti mot den behålls därför och gäller de inres leder, som mot skålen;
                // annars faller det som ligger i en tung Verlet, t.ex. en importerad kropp, rakt igenom den.
                if (c is InsideConstraint && cb is { PinnedInScene: true }) cb = null;
                if (c is InsideConstraint && cb != null && cb.Descendants.Contains(c.A)) continue; // inre mot sin egen, rörliga ring
                bool aOutside = ca != null && !ca.Descendants.Contains(c.B);
                bool bOutside = cb != null && !cb.Descendants.Contains(c.A);
                if (!aOutside && !bOutside)
                {
                    rebuilt.Add(c);
                }
                else if (c is InsideConstraint && aOutside && cb == null)
                {
                    foreach (var part in TouchingOf(c.A))
                        Add(new InsideConstraint(part, c.B), RingsAmong(part));
                }
                else if (c is OutsideConstraint)
                {
                    if (ca is not { PinnedInScene: true } && cb is not { PinnedInScene: true } && !(enclosing.Contains(c.A) && enclosing.Contains(c.B)))
                        separate.Add(Key(c.A, c.B));
                    foreach (var a in TouchingOf(c.A))
                        foreach (var b in TouchingOf(c.B))
                            Add(new OutsideConstraint(a, b), RingsAmong(a, b));
                }
                else
                {
                    var carried = new List<Composite>();
                    if (aOutside) carried.Add(ca!);
                    if (bOutside) carried.Add(cb!);
                    Add(c, carried);
                }
            }
            // Allt studsar, mot varandra och mot skålen, ytor och volymer, utom lederna i en gubbe, så att han kan gå. En fast behållare, som skålen,
            // studsar mindre. En constraint för inuti studsar bara mot en sådan.
            var containers = rebuilt.OfType<InsideConstraint>().Select(c => c.B).Concat(childrenOf.Keys).Where(pinnedInScene.Contains).ToHashSet();
            foreach (var v in verlets) v.Bounce = Outward(v).Any(enclosing.Contains) ? 0f : containers.Contains(v) ? Bounce.Container : Bounce.Default;
            foreach (var c in rebuilt)
                if (c is TouchConstraint { A.Bounce: > 0f } touch)
                    touch.Bounces = [.. Enumerable.Range(0, touch.Faces).Select(_ => new Bounce(simulation, [c.A, .. touch.Corners], touch.ContentsOf))];
                else if (c is OutsideConstraint || c is InsideConstraint && pinnedInScene.Contains(c.B)) c.Bounce = Bounce.Between(simulation, [c.A, c.B]);
            // Friktion har bara det som har en textur, eller ligger i något med en textur, som en fotboll av flera Verlets. En fast behållare, som
            // skålen, ger inte sin friktion till det som ligger i den, men till det som rör vid den. Lederna i en gubbe har ingen, så att han kan gå.
            // Den innersta med en textur bestämmer friktionstalet, se SceneVerlet.Friction.
            var textured = scene.Verlets.Where(v => v.Texture != null).ToDictionary(v => byId[v.Id], v => v.UsedFriction);
            var joined = rebuilt.OfType<DistanceConstraint>().SelectMany(c => new[] { c.A, c.B }).ToHashSet();
            foreach (var v in verlets)
            {
                var around = Outward(v);
                if (around.Any(enclosing.Contains) || around.TakeWhile(x => x == v || !pinnedInScene.Contains(x)).FirstOrDefault(textured.ContainsKey) is not { } source) continue;
                v.Friction = textured[source];
                v.Rolls = !joined.Contains(v);
            }
            foreach (var c in rebuilt)
                if (c is TouchConstraint { A.Friction: > 0f } touch) touch.Frictions = [.. Enumerable.Range(0, touch.Faces).Select(_ => new Friction(simulation))];
                else if (c is InsideConstraint or OutsideConstraint && (c.A.Friction > 0f || c.B.Friction > 0f)) c.Friction = new Friction(simulation);
            simulation.Constraints.Clear();
            simulation.Constraints.AddRange(rebuilt);

            // Par med en egen constraint kolliderar inte. Ska den ena vara inuti den andra gör inte heller de som de ligger i det.
            var constrained = new HashSet<(int, int)>();
            var nested = new HashSet<(int, int)>();
            foreach (var c in simulation.Constraints)
            {
                if (c is AngleConstraint or TouchConstraint) continue; // ändpunkterna i en vinkel, och en Verlet och hörnen i en yta eller volym, kan fortfarande stöta i varandra
                constrained.Add(Key(c.A, c.B));
                if (c is not InsideConstraint) continue;
                foreach (var a in Outward(c.A))
                    foreach (var b in Outward(c.B))
                        if (a != b) nested.Add(Key(a, b));
            }
            var pairs = new List<(Body, Body)>();
            foreach (var group in groups)
                for (int i = 0; i < group.Count; i++)
                    for (int j = i + 1; j < group.Count; j++)
                        if (Key(group[i].Outer, group[j].Outer) is var pair && !nested.Contains(pair) && !separate.Contains(pair)) pairs.Add((group[i], group[j]));
            simulation.Constraints.Add(new TestCollisions(verlets[0], pairs, composites, index, constrained, nested, simulation));
            return true;

            // Verleten och de som den ligger i, utåt.
            List<Verlet> Outward(Verlet v)
            {
                var result = new List<Verlet> { v };
                while (parentOf.TryGetValue(v, out var p) && result.Count <= verlets.Count) result.Add(v = p);
                return result;
            }
        }

        /// <summary>Ett par Verlets som deras platser i simuleringen, den lägsta först.</summary>
        private static (int, int) PairOf(Dictionary<Verlet, int> index, Verlet a, Verlet b)
        {
            int i = index[a], j = index[b];
            return i <= j ? (i, j) : (j, i);
        }

        /// <summary>Ett kollisionsvarv: de som ligger i samma Verlet jämförs parvis, se <see cref="Collide"/>.</summary>
        protected override void Move()
        {
            foreach (var (a, b) in _pairs) Collide(a, b, a, b);
            FollowChildren();
        }

        /// <summary>
        /// Överlappar de två inte händer ingenting. Annars jämförs det som är inuti dem, och två tomma Verlets skjuts isär, utan att få fart
        /// om de låg i varandra från början. Två gubbar krockar med alla sina delar. <paramref name="wholeA"/> och <paramref name="wholeB"/>
        /// är de i gruppen som <paramref name="a"/> och <paramref name="b"/> är eller ligger i.
        /// </summary>
        private void Collide(Body a, Body b, Body wholeA, Body wholeB)
        {
            float reach = a.Outer.Radius + b.Outer.Radius;
            bool apart = Vector3.DistanceSquared(a.Outer.Position, b.Outer.Position) >= reach * reach;
            bool limbs = a.Parts.Count > 0 && b.Parts.Count > 0;
            if (apart && !limbs) return;
            var pair = PairOf(_index, a.Outer, b.Outer);
            if (limbs)
            {
                _limbs.TryGetValue(pair, out var known);
                if (apart)
                {
                    known?.Reset();
                    return;
                }
                if (_nested.Contains(pair)) return;
                if (known == null) _limbs[pair] = known = new LimbCollisions(_simulation, a.Parts, b.Parts, a.Outer, b.Outer, a.Leaves, b.Leaves);
                known.Solve();
                return;
            }
            if (_nested.Contains(pair)) return;

            if (a.Inner.Count > 0)
            {
                foreach (var inner in a.Inner) Collide(inner, b, wholeA, wholeB);
                return;
            }
            if (b.Inner.Count > 0)
            {
                foreach (var inner in b.Inner) Collide(a, inner, wholeA, wholeB);
                return;
            }
            if (_constrained.Contains(pair)) return;
            if (!_limbs.TryGetValue(pair, out var contact))
                _limbs[pair] = contact = new LimbCollisions(_simulation, [new Limb(a.Outer, a.Outer)], [new Limb(b.Outer, b.Outer)], a.Outer, b.Outer, wholeA.Leaves, wholeB.Leaves);
            contact.Solve();
        }

        /// <summary>
        /// Flyttar varje ring till den minsta sfären runt sina närmaste inre, de innersta först. En omslutande
        /// Verlet får också den sfärens radie, eller sin valda radie om den är större, så att hela kroppen alltid ligger inuti den, i varje ställning.
        /// </summary>
        private void FollowChildren()
        {
            foreach (var composite in _composites)
            {
                if (composite.PinnedInScene) continue;
                var (center, radius) = SceneRoot.Enclosing(composite.Children.Select(c => (c.Position, c.Radius)));
                composite.Ring.Position = center;
                composite.Ring.PreviousPosition = center;
                if (composite.Enclosing && radius > 0f) composite.Ring.Radius = MathF.Max(radius, composite.MinRadius);
            }
        }

        /// <summary>
        /// Löser en constraint där en ring möter något utanför sin sammansatta Verlet: ringen får vara
        /// rörlig med sin massa medan constrainten löses, och lika långt som den flyttas, flyttas dess inre.
        /// </summary>
        private static void Carry(List<Composite> carried, Action solve)
        {
            Span<Vector3> before = stackalloc Vector3[carried.Count];
            for (int i = 0; i < carried.Count; i++)
            {
                before[i] = carried[i].Ring.Position;
                if (!carried[i].PinnedInScene) carried[i].Ring.IsPinned = false;
            }
            solve();
            for (int i = 0; i < carried.Count; i++)
            {
                var composite = carried[i];
                composite.Ring.IsPinned = true;
                var moved = composite.Ring.Position - before[i];
                if (moved == Vector3.Zero) continue;
                foreach (var inner in composite.Movable)
                    inner.Position += moved;
            }
        }
    }
}

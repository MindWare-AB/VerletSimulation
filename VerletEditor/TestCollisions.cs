using System.Numerics;
using System.Reflection;

namespace VerletEditor
{
    /// <summary>
    /// Kollisioner i testsimuleringen under Test > Scene. En scen från editorn har inga constraints för
    /// utanför mellan alla par, som 100-bollarsscenen i VerletSimulation har, så utan det här kolliderar
    /// ingenting. Kollisionerna hanteras i två steg:
    ///
    /// 1. Kropparna på översta nivån, vanliga Verlets och sammansatta Verlets, jämförs med sina yttre
    ///    sfärer: en sammansatt Verlets ring och en vanlig Verlets eget klot.
    /// 2. Överlappar två kroppar kolliderar deras Verlets parvis, de inre Verlets i en sammansatt och
    ///    en vanlig Verlet själv, med samma constraint för utanför som i 100-bollarsscenen.
    ///
    /// Par som redan har en constraint mellan sig hoppas över, liksom kroppar där den ena ska vara
    /// inuti den andra, t.ex. bollar i skålen. Tunga Verlets flyttas aldrig, eftersom deras inversa massa är 0.
    ///
    /// En sammansatt Verlets ring följer med sina inre Verlets: i simuleringen är ringen tung, så att
    /// gravitationen inte drar i den, och efter varje kollisionsvarv flyttas den till den minsta sfären
    /// runt sina inre. Det är de inre Verlets som stöter i omvärlden: ringens constraints inuti och
    /// utanför mot Verlets utanför den, t.ex. inuti skålen, gäller i stället var och en av de inre, och
    /// de inres constraints inuti mot sin egen ring tas bort. Andra constraints mot ringen, t.ex. fast
    /// avstånd, flyttar ringen och dess inre lika mycket, som en kropp. En ring som är tung i scenen rör sig aldrig.
    /// </summary>
    public sealed class TestCollisions : Constraint
    {
        private readonly List<Body> _bodies;
        private readonly List<Composite> _composites; // de innersta först, så att en yttre ring följer inre ringar
        private readonly Dictionary<Verlet, int> _index;
        private readonly HashSet<(int, int)> _constrained;
        private readonly HashSet<(int, int)> _nested;
        private readonly Dictionary<(int, int), OutsideConstraint> _contacts = new();

        /// <summary>En kropp på översta nivån: dess yttre sfär och de Verlets som kolliderar.</summary>
        private sealed record Body(Verlet Outer, List<Verlet> Leaves, HashSet<Verlet> Members);

        /// <summary>
        /// En sammansatt Verlet i simuleringen: ringen, dess närmaste inre, alla inre på alla nivåer, och de
        /// inre som följer med när ringen flyttas: alla som inte är tunga i scenen.
        /// </summary>
        private sealed record Composite(Verlet Ring, List<Verlet> Children, List<Verlet> Descendants, List<Verlet> Movable, bool HeavyInScene);

        private TestCollisions(Verlet any, List<Body> bodies, List<Composite> composites, Dictionary<Verlet, int> index,
                               HashSet<(int, int)> constrained, HashSet<(int, int)> nested) : base(any, any)
        {
            _index = index;
            _bodies = bodies;
            _composites = composites;
            _constrained = constrained;
            _nested = nested;
        }

        /// <summary>
        /// Lägger till kollisionerna i simuleringen i VerletSimulations fönster, som just har byggt den ur
        /// <paramref name="scene"/>. Simuleringens Verlets ligger i samma ordning som scenens.
        /// Returnerar false om simuleringen inte gick att nå.
        /// </summary>
        public static bool Install(Form window, Scene scene)
        {
            var field = window.GetType().GetFields(BindingFlags.NonPublic | BindingFlags.Instance)
                .FirstOrDefault(f => f.FieldType == typeof(VerletSimulation.Simulation));
            if (field?.GetValue(window) is not VerletSimulation.Simulation simulation) return false;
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
            Verlet Top(Verlet v) { int d = 0; while (parentOf.TryGetValue(v, out var p) && d < verlets.Count) { v = p; d++; } return v; }

            // Sammansatta Verlets: ringen blir tung i simuleringen och följer sina inre.
            var heavyInScene = scene.Verlets.Where(v => v.Heavy).Select(v => byId[v.Id]).ToHashSet();
            var composites = childrenOf.Keys
                .OrderByDescending(Depth)
                .Select(ring => { var all = DescendantsOf(ring); return new Composite(ring, childrenOf[ring], all, all.Where(d => !heavyInScene.Contains(d)).ToList(), heavyInScene.Contains(ring)); })
                .ToList();
            foreach (var composite in composites) composite.Ring.IsHeavy = true;

            // Kropparna på översta nivån.
            var bodies = verlets.Where(v => !parentOf.ContainsKey(v)).Select(v =>
            {
                var members = DescendantsOf(v).Append(v).ToHashSet();
                var leaves = members.Where(m => !childrenOf.ContainsKey(m)).ToList();
                return new Body(v, leaves, members);
            }).ToList();

            // Ringen är bara ett skal som följer sina inre Verlets; det är de inre som stöter i omvärlden,
            // som bollarna i 100-bollarsscenen. Därför, i testsimuleringen:
            //  - De inre Verlets constraints för inuti mot sin egen ring tas bort. De hålls ihop av sina egna
            //    constraints, och ringen flyttas efter dem. Annars drar den stillastående ringen tillbaka
            //    dem vid varje rörelse åt sidan, och den sammansatta Verleten bromsas.
            //  - En constraint inuti eller utanför mellan ringen och en Verlet utanför den, t.ex. inuti
            //    skålen, gäller i stället var och en av ringens inre Verlets. Annars stannar den sammansatta
            //    Verleten när ringen, som är ett klot runt en platt boll och därför sticker ut, når skålen.
            //  - Övriga constraints mot ringen, t.ex. fast avstånd, flyttar hela den sammansatta Verleten.
            var compositeOf = composites.ToDictionary(c => c.Ring);
            List<Verlet> LeavesOf(Verlet v) => compositeOf.TryGetValue(v, out var comp)
                ? comp.Descendants.Where(d => !childrenOf.ContainsKey(d)).ToList()
                : [v];
            var rebuilt = new List<Constraint>();
            foreach (var c in simulation.Constraints)
            {
                // En vinkel löses som den är, mellan de tre Verlets den gäller; ringarna är tunga och rör sig inte av den.
                if (c is AngleConstraint)
                {
                    rebuilt.Add(c);
                    continue;
                }
                compositeOf.TryGetValue(c.A, out var ca);
                compositeOf.TryGetValue(c.B, out var cb);
                if (c is InsideConstraint && cb != null && cb.Descendants.Contains(c.A)) continue; // inre mot sin egen ring
                bool aOutside = ca != null && !ca.Descendants.Contains(c.B);
                bool bOutside = cb != null && !cb.Descendants.Contains(c.A);
                if (!aOutside && !bOutside)
                {
                    rebuilt.Add(c);
                }
                else if (c is InsideConstraint && aOutside && cb == null)
                {
                    foreach (var leaf in LeavesOf(c.A)) rebuilt.Add(new InsideConstraint(leaf, c.B));
                }
                else if (c is OutsideConstraint)
                {
                    foreach (var a in LeavesOf(c.A))
                        foreach (var b in LeavesOf(c.B))
                            rebuilt.Add(new OutsideConstraint(a, b));
                }
                else
                {
                    var carried = new List<Composite>();
                    if (aOutside) carried.Add(ca!);
                    if (bOutside) carried.Add(cb!);
                    rebuilt.Add(c switch
                    {
                        DistanceConstraint d => new CarriedDistance(d, carried),
                        InsideConstraint => new CarriedInside(c.A, c.B, carried),
                        _ => new CarriedOutside(c.A, c.B, carried)
                    });
                }
            }
            simulation.Constraints.Clear();
            simulation.Constraints.AddRange(rebuilt);

            // Par med en egen constraint kolliderar inte; kroppar där den ena ska vara inuti den andra inte heller.
            var constrained = new HashSet<(int, int)>();
            var nested = new HashSet<(int, int)>();
            foreach (var c in simulation.Constraints)
            {
                if (c is AngleConstraint) continue; // ändpunkterna i en vinkel kan fortfarande stöta i varandra
                constrained.Add(Key(c.A, c.B));
                if (c is InsideConstraint) nested.Add(Key(Top(c.A), Top(c.B)));
            }
            simulation.Constraints.Add(new TestCollisions(verlets[0], bodies, composites, index, constrained, nested));
            return true;
        }

        /// <summary>Ett par Verlets som deras platser i simuleringen, den lägsta först.</summary>
        private static (int, int) PairOf(Dictionary<Verlet, int> index, Verlet a, Verlet b)
        {
            int i = index[a], j = index[b];
            return i <= j ? (i, j) : (j, i);
        }

        /// <summary>Ett kollisionsvarv: först de yttre sfärerna, sedan Verlets i de kroppar som överlappar.</summary>
        public override void Solve()
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                var a = _bodies[i];
                for (int j = i + 1; j < _bodies.Count; j++)
                {
                    var b = _bodies[j];
                    float reach = a.Outer.Radius + b.Outer.Radius;
                    if (Vector3.DistanceSquared(a.Outer.Position, b.Outer.Position) >= reach * reach) continue;
                    if (_nested.Contains(PairOf(_index, a.Outer, b.Outer))) continue;

                    foreach (var va in a.Leaves)
                        foreach (var vb in b.Leaves)
                        {
                            var key = PairOf(_index, va, vb);
                            if (_constrained.Contains(key)) continue;
                            if (!_contacts.TryGetValue(key, out var contact))
                                _contacts[key] = contact = new OutsideConstraint(va, vb);
                            contact.Solve();
                        }
                }
            }
            FollowChildren();
        }

        /// <summary>Flyttar varje ring till den minsta sfären runt sina närmaste inre, de innersta först.</summary>
        private void FollowChildren()
        {
            foreach (var composite in _composites)
            {
                if (composite.HeavyInScene) continue;
                var (center, _) = SceneRoot.Enclosing(composite.Children.Select(c => (c.Position, c.Radius)));
                composite.Ring.Position = center;
                composite.Ring.PreviousPosition = center;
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
                if (!carried[i].HeavyInScene) carried[i].Ring.IsHeavy = false;
            }
            solve();
            for (int i = 0; i < carried.Count; i++)
            {
                var composite = carried[i];
                composite.Ring.IsHeavy = true;
                var moved = composite.Ring.Position - before[i];
                if (moved == Vector3.Zero) continue;
                foreach (var inner in composite.Movable)
                    inner.Position += moved;
            }
        }

        private sealed class CarriedDistance(DistanceConstraint original, List<Composite> carried)
            : DistanceConstraint(original.A, original.B, original.Distance)
        {
            public override void Solve() => Carry(carried, base.Solve);
        }

        private sealed class CarriedInside(Verlet inner, Verlet outer, List<Composite> carried) : InsideConstraint(inner, outer)
        {
            public override void Solve() => Carry(carried, base.Solve);
        }

        private sealed class CarriedOutside(Verlet a, Verlet b, List<Composite> carried) : OutsideConstraint(a, b)
        {
            public override void Solve() => Carry(carried, base.Solve);
        }
    }
}

using System.Numerics;
using System.Reflection;

namespace VerletCore
{
    /// <summary>
    /// Kollisioner i testsimuleringen under File > Import Motion. En scen från editorn har inga constraints för
    /// utanför mellan alla par, som scenen med 100 bollar har, så utan det här kolliderar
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
    /// runt sina inre, och de inres constraints inuti mot sin egen ring tas bort. En constraint mellan ringen och
    /// något utanför den, t.ex. att en boll ska vara inuti skålen, gäller ringen själv och flyttar den och dess inre
    /// lika mycket, som en kropp. Undantaget är en omslutande Verlet runt en kropp: där gäller inuti och utanför var
    /// och en av lederna, så att fötterna når golvet. En ring som är tung i scenen rör sig aldrig.
    ///
    /// En omslutande Verlet, ringen som editorn lägger runt en inläst kropp, kolliderar med andra omslutande Verlets
    /// som ett klot: i steg 2 stöter de två ringarna i varandra i stället för sina leder, och var och en tar med sig
    /// sin kropp lika långt som den knuffas. I VerletSimulation (bodiesTouch) är det i stället lederna och delarna mellan dem, se LimbCollisions, som stöter i varandra
    /// också mellan två kroppar, så att de kan få kontakt; ringarna får då överlappa. Mot allt annat kolliderar kroppens leder som vanligt. En omslutande
    /// Verlet får också sin radie efter kroppens ställning, så att hela kroppen alltid ligger inuti den.
    /// </summary>
    public sealed partial class TestCollisions : Constraint
    {
        private readonly List<Body> _bodies;
        private readonly List<Composite> _composites; // de innersta först, så att en yttre ring följer inre ringar
        private readonly Dictionary<Verlet, int> _index;
        private readonly HashSet<(int, int)> _constrained;
        private readonly HashSet<(int, int)> _nested;
        private readonly Dictionary<(int, int), OutsideConstraint> _contacts = new();
        private readonly bool _bodiesTouch;
        private readonly Simulation _simulation;
        private readonly Dictionary<(int, int), LimbCollisions> _limbs = []; // för varje par av kroppar som har varit nära varandra
        private readonly Dictionary<Verlet, Composite> _enclosing; // de omslutande Verlets, efter sin ring

        private TestCollisions(Verlet any, List<Body> bodies, List<Composite> composites, Dictionary<Verlet, int> index,
                               HashSet<(int, int)> constrained, HashSet<(int, int)> nested, bool bodiesTouch, Simulation simulation) : base(any, any)
        {
            _simulation = simulation;
            _bodiesTouch = bodiesTouch;
            _index = index;
            _bodies = bodies;
            _composites = composites;
            _constrained = constrained;
            _nested = nested;
            _enclosing = composites.Where(c => c.Enclosing).ToDictionary(c => c.Ring);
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
        /// Med <paramref name="bodiesTouch"/> krockar två kroppar med sina leder, armar, ben och bål i stället för med sina omslutande Verlets.
        /// </summary>
        public static bool Install(Simulation simulation, Scene scene, bool bodiesTouch = false)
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
            Verlet Top(Verlet v) { int d = 0; while (parentOf.TryGetValue(v, out var p) && d < verlets.Count) { v = p; d++; } return v; }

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

            // Kropparna på översta nivån.
            var bodies = verlets.Where(v => !parentOf.ContainsKey(v)).Select(v =>
            {
                var members = DescendantsOf(v).Append(v).ToHashSet();
                var leaves = members.Where(m => !childrenOf.ContainsKey(m)).ToList();
                var parts = new List<Limb>();
                if (bodiesTouch && enclosing.Contains(v))
                {
                    parts.AddRange(leaves.Select(leaf => new Limb(leaf, leaf)));
                    parts.AddRange(simulation.Constraints.OfType<DistanceConstraint>()
                        .Where(c => c.A != c.B && members.Contains(c.A) && members.Contains(c.B) && !childrenOf.ContainsKey(c.A) && !childrenOf.ContainsKey(c.B))
                        .Select(c => new Limb(c.A, c.B)));
                }
                return new Body(v, leaves, members, parts);
            }).ToList();

            // Ringen är ett skal som följer sina inre Verlets. Därför, i testsimuleringen:
            //  - De inre Verlets constraints för inuti mot sin egen ring tas bort. De hålls ihop av sina egna
            //    constraints, och ringen flyttas efter dem. Annars drar den stillastående ringen tillbaka
            //    dem vid varje rörelse åt sidan, och den sammansatta Verleten bromsas.
            //  - En constraint mellan ringen och en Verlet utanför den, t.ex. inuti skålen, gäller ringen och flyttar
            //    hela den sammansatta Verleten, så att en boll aldrig sticker ut ur skålen.
            //  - Är ringen en omslutande Verlet runt en kropp gäller inuti och utanför i stället var och en av lederna.
            //    Annars stannar kroppen när ringen når skålen, med fötterna i luften.
            var compositeOf = composites.ToDictionary(c => c.Ring);
            List<Verlet> LeavesOf(Verlet v) => compositeOf.TryGetValue(v, out var comp)
                ? comp.Descendants.Where(d => !childrenOf.ContainsKey(d)).ToList()
                : [v];
            // Det som stöter i omvärlden för en Verlet: lederna i en kropp, annars den själv.
            List<Verlet> TouchingOf(Verlet v) => compositeOf.TryGetValue(v, out var comp) && comp.Enclosing ? LeavesOf(v) : [v];
            List<Composite> RingsAmong(params Verlet[] some) => some.Where(compositeOf.ContainsKey).Select(v => compositeOf[v]).ToList();
            var rebuilt = new List<Constraint>();
            foreach (var c in simulation.Constraints)
            {
                // En vinkel löses som den är, mellan de tre Verlets den gäller; ringarna är tunga och rör sig inte av den.
                // En rörelse i scenen gör inget här; den byggs till en MotionConstraint av TestScene.AddMotionConstraints.
                if (c is AngleConstraint or SceneOnlyConstraint)
                {
                    rebuilt.Add(c);
                    continue;
                }
                // Ett plan flyttar en sammansatt Verlet som en kropp. Är avståndet det minsta gäller det i stället lederna i en kropp, så att det är de
                // som stannar mot planet, lika långt från det med sin egen yta som ringen skulle ha gjort.
                if (c is PlaneConstraint plane)
                {
                    var leaves = plane.AtLeast ? TouchingOf(c.A) : [c.A];
                    var rings = leaves.Concat(plane.Corners).Distinct().Where(compositeOf.ContainsKey).Select(v => compositeOf[v]).ToList();
                    foreach (var leaf in leaves)
                    {
                        float nearer = c.A.Radius - leaf.Radius, distance = plane.Distance;
                        if (!ReferenceEquals(leaf, c.A)) distance = distance >= 0f ? MathF.Max(0f, distance - nearer) : MathF.Min(-1e-6f, distance + nearer);
                        var own = new PlaneConstraint(leaf, plane.Corners, distance, plane.AtLeast);
                        rebuilt.Add(rings.Count == 0 ? own : new CarriedPlane(own, rings));
                    }
                    continue;
                }
                // Mot en yta stannar lederna i en kropp, och annars Verleten själv, också en sammansatt, som då flyttas hel. Lederna studsar inte,
                // så att gubben kan gå på ytan.
                if (c is SurfaceConstraint surface)
                {
                    foreach (var part in TouchingOf(c.A))
                    {
                        float bounce = ReferenceEquals(part, c.A) ? surface.Bounce : 0f;
                        rebuilt.Add(RingsAmong([part, .. surface.Corners]) is { Count: > 0 } rings ? new CarriedSurface(part, surface.Corners, bounce, rings) : new SurfaceConstraint(part, surface.Corners, bounce));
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
                        rebuilt.Add(ReferenceEquals(part, c.A) ? new CarriedInside(part, c.B, [ca!]) : new InsideConstraint(part, c.B));
                }
                else if (c is OutsideConstraint)
                {
                    foreach (var a in TouchingOf(c.A))
                        foreach (var b in TouchingOf(c.B))
                            rebuilt.Add(RingsAmong(a, b) is { Count: > 0 } rings ? new CarriedOutside(a, b, rings) : new OutsideConstraint(a, b));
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
                if (c is AngleConstraint or PlaneConstraint or SurfaceConstraint) continue; // ändpunkterna i en vinkel, och en Verlet och ytans hörn, kan fortfarande stöta i varandra
                constrained.Add(Key(c.A, c.B));
                if (c is InsideConstraint) nested.Add(Key(Top(c.A), Top(c.B)));
            }
            simulation.Constraints.Add(new TestCollisions(verlets[0], bodies, composites, index, constrained, nested, bodiesTouch, simulation));
            return true;
        }

        /// <summary>Ett par Verlets som deras platser i simuleringen, den lägsta först.</summary>
        private static (int, int) PairOf(Dictionary<Verlet, int> index, Verlet a, Verlet b)
        {
            int i = index[a], j = index[b];
            return i <= j ? (i, j) : (j, i);
        }

        /// <summary>
        /// Ett kollisionsvarv: först de yttre sfärerna, sedan Verlets i de kroppar som överlappar. Två omslutande
        /// Verlets kolliderar i stället med varandra, som klot: de knuffas isär efter sina massor, och var och en tar
        /// med sig sin kropp lika långt.
        /// </summary>
        public override void Solve()
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                var a = _bodies[i];
                for (int j = i + 1; j < _bodies.Count; j++)
                {
                    var b = _bodies[j];
                    float reach = a.Outer.Radius + b.Outer.Radius;
                    _limbs.TryGetValue((i, j), out var limbs);
                    if (Vector3.DistanceSquared(a.Outer.Position, b.Outer.Position) >= reach * reach)
                    {
                        limbs?.Reset();
                        continue;
                    }
                    var pair = PairOf(_index, a.Outer, b.Outer);
                    if (_nested.Contains(pair)) continue;

                    if (!_bodiesTouch && _enclosing.TryGetValue(a.Outer, out var ea) && _enclosing.TryGetValue(b.Outer, out var eb))
                    {
                        if (!_constrained.Contains(pair)) CollideEnclosing(ea, eb);
                        continue;
                    }

                    if (a.Parts.Count > 0 && b.Parts.Count > 0)
                    {
                        if (limbs == null) _limbs[(i, j)] = limbs = new LimbCollisions(_simulation, a.Parts, b.Parts, a.Outer, b.Outer);
                        limbs.Solve();
                        continue;
                    }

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

        /// <summary>
        /// Två omslutande Verlets som överlappar knuffas isär, som klot, efter sina massor, och var och en tar med sig
        /// hela sin kropp. Knuffen flyttar både position och förra position, så att den inte i sig blir en hastighet:
        /// ringarna ändrar radie med kroppens ställning, och en överlapp på några centimeter skulle annars skjuta iväg
        /// kropparna. I stället tas den del av hastigheten bort som för kropparna mot varandra, fördelad efter massorna,
        /// som en stöt utan studs. En tung ring, eller en tung led, flyttas inte.
        /// </summary>
        private static void CollideEnclosing(Composite a, Composite b)
        {
            Vector3 delta = b.Ring.Position - a.Ring.Position;
            float distance = delta.Length();
            float overlap = a.Ring.Radius + b.Ring.Radius - distance;
            if (overlap <= 0f) return;
            float wa = a.PinnedInScene || a.Ring.Mass <= 0f ? 0f : 1f / a.Ring.Mass;
            float wb = b.PinnedInScene || b.Ring.Mass <= 0f ? 0f : 1f / b.Ring.Mass;
            float sum = wa + wb;
            if (sum <= 0f) return;
            Vector3 normal = distance > 1e-6f ? delta / distance : Vector3.UnitZ;

            // Hastigheten som förskjutning per delsteg: medelvärdet för kroppens rörliga leder.
            static Vector3 Velocity(Composite c)
            {
                Vector3 total = Vector3.Zero;
                int count = 0;
                foreach (var v in c.Movable)
                {
                    if (v.IsPinned) continue;
                    total += v.Position - v.PreviousPosition;
                    count++;
                }
                return count > 0 ? total / count : Vector3.Zero;
            }
            float approach = Vector3.Dot(Velocity(b) - Velocity(a), normal); // negativ när de närmar sig

            static void Shift(Composite c, Vector3 move, Vector3 slowDown)
            {
                c.Ring.Position += move;
                foreach (var v in c.Movable)
                {
                    if (v.IsPinned) continue;
                    v.Position += move;
                    v.PreviousPosition += move + slowDown;
                }
            }
            Vector3 stop = approach < 0f ? normal * approach : Vector3.Zero;
            Shift(a, -normal * (overlap * wa / sum), -stop * (wa / sum));
            Shift(b, normal * (overlap * wb / sum), stop * (wb / sum));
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

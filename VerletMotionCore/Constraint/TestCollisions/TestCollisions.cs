using System.Numerics;
using System.Reflection;

namespace VerletMotionCore
{
    /// <summary>
    /// Kollisioner i testsimuleringen under File > Import Motion. En scen från editorn har inga constraints för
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
    ///
    /// En omslutande Verlet, ringen som editorn lägger runt en inläst kropp, kolliderar med andra omslutande Verlets
    /// som ett klot: i steg 2 stöter de två ringarna i varandra i stället för sina leder, och var och en tar med sig
    /// sin kropp lika långt som den knuffas. Mot allt annat kolliderar kroppens leder som vanligt. En omslutande
    /// Verlet får också sin radie efter kroppens ställning, så att hela kroppen alltid ligger inuti den.
    ///
    /// Med <c>enclosingAsSphere: false</c>, som VerletMotion använder, är den omslutande Verleten i stället bara en
    /// snabb förkontroll: överlappar två kroppars omslutande Verlets jämförs varje led i den ena med varje led i den
    /// andra, och för varje par som överlappar knuffas båda kropparna isär, hela kroppen med roten, så att dragningen
    /// mot rörelsen inte drar tillbaka lederna in i den andra kroppen. Ringarna stöter då inte
    /// själva i varandra, och kroppar vars ringar inte överlappar jämförs inte alls. De ringar som överlappade i det
    /// senaste varvet finns i <see cref="OverlappingEnclosing"/>.
    /// </summary>
    public sealed partial class TestCollisions : Constraint
    {
        private readonly List<Body> _bodies;
        private readonly List<Composite> _composites; // de innersta först, så att en yttre ring följer inre ringar
        private readonly Dictionary<Verlet, int> _index;
        private readonly HashSet<(int, int)> _constrained;
        private readonly HashSet<(int, int)> _nested;
        private readonly Dictionary<(int, int), OutsideConstraint> _contacts = new();
        private readonly Dictionary<Verlet, Composite> _enclosing; // de omslutande Verlets, efter sin ring
        private readonly bool _enclosingAsSphere; // om två omslutande Verlets stöter i varandra som klot
        private readonly HashSet<Verlet> _overlapping = new(); // omslutande Verlets som överlappar en annan

        /// <summary>
        /// De omslutande Verlets som överlappade en annan omslutande Verlet i det senaste kollisionsvarvet, så att
        /// förkontrollen slog till och lederna jämfördes.
        /// </summary>
        public IReadOnlySet<Verlet> OverlappingEnclosing => _overlapping;

        // Varje omslutande Verlets rot-Verlet, för knuffriktningen när två leder står nästan på samma plats.
        private readonly Dictionary<Verlet, Verlet> _roots = new();

        // Ledpar från olika kroppar som har hittats överlappa sedan ResetCounts.
        private readonly HashSet<(int, int)> _contactPairs = new();

        /// <summary>
        /// Hur många gånger två leder i olika kroppar har hittats överlappa och knuffats isär sedan
        /// <see cref="ResetCounts"/>, i alla delsteg och constraint-varv.
        /// </summary>
        public int JointContacts { get; private set; }

        /// <summary>Hur många olika ledpar, från olika kroppar, som har överlappat sedan <see cref="ResetCounts"/>.</summary>
        public int JointContactPairs => _contactPairs.Count;

        /// <summary>Nollställer <see cref="JointContacts"/> och <see cref="JointContactPairs"/>, till exempel före varje steg.</summary>
        public void ResetCounts()
        {
            JointContacts = 0;
            _contactPairs.Clear();
        }

        /// <summary>
        /// Talar om vilken Verlet som är roten i kroppen inuti den omslutande Verleten <paramref name="ring"/>. När två
        /// leder i olika kroppar står så nära varandra att linjen mellan dem inte ger någon riktning, knuffas
        /// kropparna isär längs linjen mellan sina rötter.
        /// </summary>
        public void SetRoot(Verlet ring, Verlet root) => _roots[ring] = root;

        /// <summary>
        /// Under det här avståndet, i meter, ger linjen mellan två leders mitt ingen pålitlig knuffriktning, och
        /// riktningen mellan kropparnas rötter används i stället.
        /// </summary>
        public const float NearZeroDistance = 1e-3f;

        private TestCollisions(Verlet any, List<Body> bodies, List<Composite> composites, Dictionary<Verlet, int> index,
                               HashSet<(int, int)> constrained, HashSet<(int, int)> nested, bool enclosingAsSphere)
            : base(any, any)
        {
            _enclosingAsSphere = enclosingAsSphere;
            _index = index;
            _bodies = bodies;
            _composites = composites;
            _constrained = constrained;
            _nested = nested;
            _enclosing = composites.Where(c => c.Enclosing).ToDictionary(c => c.Ring);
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
            return field?.GetValue(window) is VerletSimulation.Simulation simulation && Install(simulation, scene);
        }

        /// <summary>
        /// Lägger till kollisionerna i en simulering som just har byggts ur <paramref name="scene"/> med SceneBuilder,
        /// så att dess Verlets ligger i samma ordning som scenens. Returnerar false om de inte stämmer med scenen.
        /// </summary>
        /// <param name="enclosingAsSphere">
        /// True, som i editorns testfönster: två omslutande Verlets som överlappar stöter i varandra som klot och tar
        /// med sig sina kroppar. False, som i VerletMotion: de omslutande Verlets är bara en förkontroll, och det är
        /// kropparnas leder som stöter i varandra.
        /// </param>
        public static bool Install(VerletSimulation.Simulation simulation, Scene scene, bool enclosingAsSphere = true)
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
            var heavyInScene = scene.Verlets.Where(v => v.Heavy).Select(v => byId[v.Id]).ToHashSet();
            var enclosing = scene.Verlets.Where(v => v.Enclosing).Select(v => byId[v.Id]).ToHashSet();
            var composites = childrenOf.Keys
                .OrderByDescending(Depth)
                .Select(ring => { var all = DescendantsOf(ring); return new Composite(ring, childrenOf[ring], all, all.Where(d => !heavyInScene.Contains(d)).ToList(), heavyInScene.Contains(ring), enclosing.Contains(ring)); })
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
            simulation.Constraints.Add(new TestCollisions(verlets[0], bodies, composites, index, constrained, nested, enclosingAsSphere));
            return true;
        }

        /// <summary>Ett par Verlets som deras platser i simuleringen, den lägsta först.</summary>
        private static (int, int) PairOf(Dictionary<Verlet, int> index, Verlet a, Verlet b)
        {
            int i = index[a], j = index[b];
            return i <= j ? (i, j) : (j, i);
        }

        /// <summary>
        /// Ett kollisionsvarv: först de yttre sfärerna, sedan Verlets i de kroppar som överlappar. Med
        /// enclosingAsSphere kolliderar två omslutande Verlets i stället med varandra, som klot: de knuffas isär efter
        /// sina massor, och var och en tar med sig sin kropp lika långt. Utan det är de omslutande Verlets bara en
        /// förkontroll: överlappar två ringar jämförs varje led i den ena kroppen med varje led i den andra, och för
        /// varje par som överlappar knuffas båda kropparna isär, hela kroppen med roten, se <see cref="PushApart"/>.
        /// Körs i varje constraint-varv i varje delsteg, efter dragningen mot rörelsen, som ligger först.
        /// </summary>
        public override void Solve()
        {
            _overlapping.Clear();
            for (int i = 0; i < _bodies.Count; i++)
            {
                var a = _bodies[i];
                for (int j = i + 1; j < _bodies.Count; j++)
                {
                    var b = _bodies[j];
                    float reach = a.Outer.Radius + b.Outer.Radius;
                    if (Vector3.DistanceSquared(a.Outer.Position, b.Outer.Position) >= reach * reach) continue;
                    var pair = PairOf(_index, a.Outer, b.Outer);
                    if (_nested.Contains(pair)) continue;

                    if (_enclosing.TryGetValue(a.Outer, out var ea) && _enclosing.TryGetValue(b.Outer, out var eb))
                    {
                        if (_constrained.Contains(pair)) continue;
                        _overlapping.Add(a.Outer);
                        _overlapping.Add(b.Outer);
                        if (_enclosingAsSphere) CollideEnclosing(ea, eb);
                        else CollideJoints(ea, eb, a.Leaves, b.Leaves);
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
        /// Två kroppar vars omslutande Verlets överlappar: varje led i den ena jämförs med varje led i den andra, och
        /// för varje par som överlappar knuffas båda kropparna isär så långt som leden överlappar, längs linjen mellan
        /// ledernas mitt, med <see cref="PushApart"/>. Hela kroppen flyttas, med roten, så att dragningen mot rörelsen,
        /// som räknar varje led från roten, inte drar tillbaka lederna in i den andra kroppen.
        /// </summary>
        private void CollideJoints(Composite a, Composite b, List<Verlet> jointsA, List<Verlet> jointsB)
        {
            foreach (var va in jointsA)
                foreach (var vb in jointsB)
                {
                    if (_constrained.Contains(PairOf(_index, va, vb))) continue;
                    Vector3 delta = vb.Position - va.Position;
                    float reach = va.Radius + vb.Radius;
                    float distanceSquared = delta.LengthSquared();
                    if (distanceSquared >= reach * reach) continue;
                    float distance = MathF.Sqrt(distanceSquared);
                    Vector3 normal = distance > NearZeroDistance ? delta / distance : FallbackNormal(a, b);
                    JointContacts++;
                    _contactPairs.Add(PairOf(_index, va, vb));
                    PushApart(a, b, normal, reach - distance);
                }
        }

        /// <summary>
        /// Knuffriktningen, från a mot b, när två leder står nästan på samma plats: längs linjen mellan kropparnas
        /// rötter, eller mellan ringarnas mitt om rötterna inte är kända, eller, om även den är nära noll, en fast
        /// riktning: z, åt höger i sidvyn.
        /// </summary>
        private Vector3 FallbackNormal(Composite a, Composite b)
        {
            Vector3 from = _roots.TryGetValue(a.Ring, out var ra) ? ra.Position : a.Ring.Position;
            Vector3 to = _roots.TryGetValue(b.Ring, out var rb) ? rb.Position : b.Ring.Position;
            Vector3 delta = to - from;
            float length = delta.Length();
            return length > NearZeroDistance ? delta / length : Vector3.UnitZ;
        }

        /// <summary>
        /// Två omslutande Verlets som överlappar knuffas isär, som klot, med <see cref="PushApart"/>.
        /// </summary>
        private static void CollideEnclosing(Composite a, Composite b)
        {
            Vector3 delta = b.Ring.Position - a.Ring.Position;
            float distance = delta.Length();
            float overlap = a.Ring.Radius + b.Ring.Radius - distance;
            if (overlap <= 0f) return;
            PushApart(a, b, distance > 1e-6f ? delta / distance : Vector3.UnitZ, overlap);
        }

        /// <summary>
        /// Knuffar två kroppar isär, <paramref name="overlap"/> meter tillsammans längs <paramref name="normal"/>, från
        /// a mot b, efter sina massor, och var och en tar med sig hela sin kropp, med roten. Knuffen flyttar både
        /// position och förra position, så att den inte i sig blir en hastighet: ringarna ändrar radie med kroppens
        /// ställning, och en överlapp på några centimeter skulle annars skjuta iväg kropparna. I stället tas den del
        /// av hastigheten bort som för kropparna mot varandra, fördelad efter massorna, som en stöt utan studs. En tung
        /// ring, eller en tung led, flyttas inte.
        /// </summary>
        private static void PushApart(Composite a, Composite b, Vector3 normal, float overlap)
        {
            float wa = a.HeavyInScene || a.Ring.Mass <= 0f ? 0f : 1f / a.Ring.Mass;
            float wb = b.HeavyInScene || b.Ring.Mass <= 0f ? 0f : 1f / b.Ring.Mass;
            float sum = wa + wb;
            if (sum <= 0f) return;

            // Hastigheten som förskjutning per delsteg: medelvärdet för kroppens rörliga leder.
            static Vector3 Velocity(Composite c)
            {
                Vector3 total = Vector3.Zero;
                int count = 0;
                foreach (var v in c.Movable)
                {
                    if (v.IsHeavy) continue;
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
                    if (v.IsHeavy) continue;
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
        /// Verlet får också den sfärens radie, så att hela kroppen alltid ligger inuti den, i varje ställning.
        /// </summary>
        private void FollowChildren()
        {
            foreach (var composite in _composites)
            {
                if (composite.HeavyInScene) continue;
                var (center, radius) = SceneRoot.Enclosing(composite.Children.Select(c => (c.Position, c.Radius)));
                composite.Ring.Position = center;
                composite.Ring.PreviousPosition = center;
                if (composite.Enclosing && radius > 0f) composite.Ring.Radius = radius;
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
    }
}

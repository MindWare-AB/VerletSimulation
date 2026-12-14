using System.Numerics;
using VerletCore;

namespace VerletSimulation
{
    /// <summary>
    /// Löser alla constraints för utanför (kollisioner) i en scen, men jämför bara det som ligger nära.
    /// Samma par kolliderar som förut, alltså de som har en constraint för utanför, men i två steg:
    ///
    /// 1. Verlets som hålls ihop av constraints för fast avstånd eller vinkel är en kropp, t.ex. en boll av
    ///    tre Verlets. Kroppens yttre ring är det minsta klot runt dess mitt som rymmer alla dess Verlets,
    ///    och räknas om vid varje lösning. Ringarna läggs i ett rutnät, och bara ringar i samma eller
    ///    angränsande rutor testas mot varandra.
    /// 2. Bara när två ringar överlappar jämförs deras inre Verlets: de par som har en constraint för utanför.
    ///
    /// Par inom samma kropp har ingen ring att testa och löses alltid.
    /// </summary>
    public sealed class CollisionGrid : Constraint
    {
        // Ringarna görs lite större, så att en kollision inte missas för att något flyttats sedan de räknades.
        private const float MarginFraction = 0.05f, MinMargin = 0.005f;

        // Över så här många kroppar slås kroppsparen upp i en ordbok i stället för i en tabell med en plats per par.
        private const int MaxTableBodies = 2048;

        private readonly Verlet[][] _bodies;
        private readonly OutsideConstraint[][] _pairList;                // varje kroppspars par av Verlets
        private readonly int[]? _pairTable;                              // kropp i * antal + kropp j → plats i _pairList, eller -1
        private readonly Dictionary<long, int>? _pairLookup;             // samma sak när kropparna är många
        private readonly OutsideConstraint[] _withinBodies;
        private readonly Vector3[] _centers;
        private readonly float[] _radii;

        // Rutnätet som en hashtabell i fält: _head[hink] är första kroppen i hinken, _next[kropp] nästa.
        private readonly int[] _head;
        private readonly int[] _next;
        private readonly (int x, int y, int z)[] _cellOf;

        /// <summary>Antal constraints för utanför som rutnätet löser.</summary>
        public int PairCount { get; }

        /// <summary>Ringtester sedan förra <see cref="ResetCounts"/>: par av yttre ringar som jämförts.</summary>
        public long RingTests { get; private set; }

        /// <summary>Tester mellan Verlets sedan förra <see cref="ResetCounts"/>: constraints för utanför som lösts.</summary>
        public long VerletTests { get; private set; }

        public void ResetCounts() => RingTests = VerletTests = 0;

        private CollisionGrid(Verlet a, Verlet b, Verlet[][] bodies, Dictionary<long, OutsideConstraint[]> pairs,
                              OutsideConstraint[] withinBodies, int pairCount) : base(a, b)
        {
            int n = bodies.Length;
            _bodies = bodies;
            _withinBodies = withinBodies;
            PairCount = pairCount;
            _centers = new Vector3[n];
            _radii = new float[n];
            _pairList = new OutsideConstraint[pairs.Count][];
            if (n <= MaxTableBodies)
            {
                _pairTable = new int[n * n];
                Array.Fill(_pairTable, -1);
            }
            else _pairLookup = new Dictionary<long, int>(pairs.Count);
            int index = 0;
            foreach (var (key, list) in pairs)
            {
                _pairList[index] = list;
                int first = (int)(key >> 32), second = (int)(uint)key;
                if (_pairTable != null) _pairTable[first * n + second] = _pairTable[second * n + first] = index;
                else _pairLookup![key] = index;
                index++;
            }
            int buckets = 1;
            while (buckets < 2 * n) buckets <<= 1;
            _head = new int[buckets];
            _next = new int[n];
            _cellOf = new (int, int, int)[n];
        }

        /// <summary>
        /// Ett rutnät för alla constraints för utanför bland <paramref name="constraints"/>, eller null om det inte finns några.
        /// Kropparna hittas genom constraints för fast avstånd och vinkel bland de övriga.
        /// </summary>
        public static CollisionGrid? Create(IReadOnlyList<Constraint> constraints)
        {
            var outside = constraints.OfType<OutsideConstraint>().ToList();
            if (outside.Count == 0) return null;

            // Kroppar: Verlets som hänger ihop genom fast avstånd eller vinkel.
            var parent = new Dictionary<Verlet, Verlet>();
            Verlet Find(Verlet v)
            {
                if (!parent.TryGetValue(v, out var p)) { parent[v] = v; return v; }
                while (!ReferenceEquals(p, parent[p])) p = parent[p];
                parent[v] = p;
                return p;
            }
            void Union(Verlet a, Verlet b) => parent[Find(a)] = Find(b);
            foreach (var c in constraints)
            {
                if (c is DistanceConstraint) Union(c.A, c.B);
                else if (c is AngleConstraint angle) { Union(angle.A, angle.Joint); Union(angle.Joint, angle.B); }
            }

            var bodyOf = new Dictionary<Verlet, int>();
            var members = new List<List<Verlet>>();
            var byRoot = new Dictionary<Verlet, int>();
            foreach (var v in outside.SelectMany(c => new[] { c.A, c.B }))
            {
                if (bodyOf.ContainsKey(v)) continue;
                var root = Find(v);
                if (!byRoot.TryGetValue(root, out int body))
                {
                    body = members.Count;
                    byRoot[root] = body;
                    members.Add([]);
                }
                bodyOf[v] = body;
                members[body].Add(v);
            }

            var pairs = new Dictionary<long, List<OutsideConstraint>>();
            var within = new List<OutsideConstraint>();
            foreach (var c in outside)
            {
                int a = bodyOf[c.A], b = bodyOf[c.B];
                if (a == b) { within.Add(c); continue; }
                long key = Key(a, b);
                if (!pairs.TryGetValue(key, out var list)) pairs[key] = list = [];
                list.Add(c);
            }

            return new CollisionGrid(outside[0].A, outside[0].B,
                members.Select(m => m.ToArray()).ToArray(),
                pairs.ToDictionary(kv => kv.Key, kv => kv.Value.ToArray()),
                within.ToArray(), outside.Count);
        }

        private static long Key(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        public override void Solve()
        {
            foreach (var c in _withinBodies) c.Solve();
            VerletTests += _withinBodies.Length;

            // Steg 1: varje kropps yttre ring, och rutnätet med en ruta lika stor som den största ringens diameter.
            float maxRadius = 0f;
            for (int i = 0; i < _bodies.Length; i++)
            {
                var body = _bodies[i];
                var center = Vector3.Zero;
                foreach (var v in body) center += v.Position;
                center /= body.Length;
                float radius = 0f;
                foreach (var v in body) radius = MathF.Max(radius, Vector3.Distance(v.Position, center) + v.Radius);
                radius += MathF.Max(MinMargin, radius * MarginFraction);
                _centers[i] = center;
                _radii[i] = radius;
                maxRadius = MathF.Max(maxRadius, radius);
            }
            if (maxRadius <= 0f) return;
            float cell = 2f * maxRadius;

            // Varje kropp ligger i rutan där dess mitt är.
            int mask = _head.Length - 1;
            Array.Fill(_head, -1);
            for (int i = 0; i < _bodies.Length; i++)
            {
                var c = Cell(_centers[i], cell);
                _cellOf[i] = c;
                int bucket = Hash(c.x, c.y, c.z) & mask;
                _next[i] = _head[bucket];
                _head[bucket] = i;
            }

            // Ringar i samma eller angränsande rutor: med rutor lika stora som den största diametern når två
            // ringar som överlappar aldrig längre än till grannrutan. Varje kropp ligger i en enda ruta, så
            // varje par hittas en gång, från den lägre kroppen. Två grannrutor kan hamna i samma hink, och
            // då gås hinken bara igenom en gång; kroppar från andra rutor i hinken hoppas över.
            Span<int> visited = stackalloc int[27];
            int n = _bodies.Length;
            for (int i = 0; i < n; i++)
            {
                var (cx, cy, cz) = _cellOf[i];
                int visitedCount = 0;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            int bucket = Hash(cx + dx, cy + dy, cz + dz) & mask;
                            if (visited[..visitedCount].Contains(bucket)) continue;
                            visited[visitedCount++] = bucket;
                            for (int j = _head[bucket]; j >= 0; j = _next[j])
                            {
                                if (j <= i) continue;
                                var (jx, jy, jz) = _cellOf[j];
                                if (Math.Abs(jx - cx) > 1 || Math.Abs(jy - cy) > 1 || Math.Abs(jz - cz) > 1) continue;
                                int index = _pairTable != null ? _pairTable[i * n + j]
                                    : _pairLookup!.TryGetValue(Key(i, j), out int found) ? found : -1;
                                if (index < 0) continue;
                                var pairs = _pairList[index];
                                RingTests++;
                                float reach = _radii[i] + _radii[j];
                                if (Vector3.DistanceSquared(_centers[i], _centers[j]) >= reach * reach) continue;

                                // Steg 2: ringarna överlappar, så deras inre Verlets jämförs.
                                foreach (var c in pairs) c.Solve();
                                VerletTests += pairs.Length;
                            }
                        }
            }
        }

        private static int Hash(int x, int y, int z) => unchecked(x * 73856093 ^ y * 19349663 ^ z * 83492791);

        private static (int x, int y, int z) Cell(Vector3 p, float size) =>
            ((int)MathF.Floor(p.X / size), (int)MathF.Floor(p.Y / size), (int)MathF.Floor(p.Z / size));
    }
}

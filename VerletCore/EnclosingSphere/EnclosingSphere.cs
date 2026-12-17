using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Den minsta sfär som helt omsluter ett antal klot, med radierna medräknade, räknad med Welzls algoritm för
    /// klot. Ligger kloten i samma plan är det den minsta omslutande cirkeln i det planet, med medelpunkten i
    /// planet. Används av <see cref="InnerBody"/> och av VerletMotionCores SceneRoot.
    /// </summary>
    public static partial class EnclosingSphere
    {
        /// <summary>
        /// Den minsta sfär som helt omsluter alla klot, givna som medelpunkt och radie. Radien sätts till sist så
        /// att varje klot säkert är helt inuti, även om avrundningar skulle ge en något för liten sfär. Utan klot
        /// blir det (0, 0, 0) med radien 0.
        /// </summary>
        public static (Vector3 center, float radius) Of(IEnumerable<(Vector3 center, float radius)> spheres)
        {
            var all = spheres.Select(s => new Sphere(s.center, s.radius)).ToList();
            if (all.Count == 0) return (Vector3.Zero, 0f);

            // Ett klot helt inuti ett annat påverkar inte svaret, och skulle bara göra beräkningen osäker.
            // Två lika klot på samma ställe: bara det första behålls.
            var candidates = new List<Sphere>();
            for (int i = 0; i < all.Count; i++)
            {
                bool covered = false;
                for (int j = 0; j < all.Count && !covered; j++)
                {
                    if (j == i) continue;
                    float reach = Vector3.Distance(all[j].Center, all[i].Center) + all[i].Radius;
                    covered = reach < all[j].Radius - 1e-6f || (reach <= all[j].Radius && j < i);
                }
                if (!covered) candidates.Add(all[i]);
            }

            // Slumpvis ordning ger förväntat linjär tid. Fast frö, så att samma scen ger samma ring.
            var random = new Random(12345);
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }

            var sphere = Welzl(candidates, candidates.Count, []);
            var center = float.IsFinite(sphere.Center.X) && float.IsFinite(sphere.Center.Y) && float.IsFinite(sphere.Center.Z)
                ? sphere.Center
                : all.Aggregate(Vector3.Zero, (s, b) => s + b.Center) / all.Count;
            float radius = all.Max(b => Vector3.Distance(center, b.Center) + b.Radius);
            return (center, radius);
        }

        private static Sphere Welzl(List<Sphere> candidates, int n, List<Sphere> boundary)
        {
            if (n == 0 || boundary.Count == 4) return Support(boundary);
            var sphere = candidates[n - 1];
            var smaller = Welzl(candidates, n - 1, boundary);
            if (Contains(smaller, sphere)) return smaller;
            return Welzl(candidates, n - 1, [.. boundary, sphere]);
        }

        private static bool Contains(Sphere outer, Sphere inner) =>
            outer.Radius >= 0f && Vector3.Distance(outer.Center, inner.Center) + inner.Radius <= outer.Radius * (1f + 1e-5f) + 1e-6f;

        /// <summary>
        /// Den minsta sfär som alla klot i <paramref name="boundary"/> tangerar inifrån: medelpunkten
        /// ligger i det plan, den linje eller den punkt som deras medelpunkter spänner upp, och
        /// avståndet till varje medelpunkt är sfärens radie minus klotets.
        /// </summary>
        private static Sphere Support(List<Sphere> boundary)
        {
            if (boundary.Count == 0) return new(Vector3.Zero, -1f);
            var p1 = boundary[0].Center;
            float r1 = boundary[0].Radius;
            if (boundary.Count == 1) return boundary[0];

            int k = boundary.Count - 1;
            var q = new Vector3[k];
            var s = new double[k];
            var b = new double[k];
            for (int j = 0; j < k; j++)
            {
                q[j] = boundary[j + 1].Center - p1;
                s[j] = boundary[j + 1].Radius - r1;
                b[j] = (q[j].LengthSquared() - s[j] * s[j]) / 2.0;
            }
            var gram = new double[k, k];
            for (int i = 0; i < k; i++)
                for (int j = 0; j < k; j++)
                    gram[i, j] = Vector3.Dot(q[i], q[j]);

            // Medelpunkten är p1 + x0 + ρ·x1, där ρ är sfärens radie minus r1.
            if (Solve(gram, b) is not { } alpha || Solve(gram, s) is not { } beta)
                return Fallback(boundary);
            Vector3 x0 = Vector3.Zero, x1 = Vector3.Zero;
            for (int j = 0; j < k; j++)
            {
                x0 += q[j] * (float)alpha[j];
                x1 += q[j] * (float)beta[j];
            }

            // |x0 + ρ·x1|² = ρ²: välj den minsta roten där sfären är minst lika stor som varje klot.
            double a = x1.LengthSquared() - 1.0, bb = 2.0 * Vector3.Dot(x0, x1), c = x0.LengthSquared();
            double least = Math.Max(0.0, s.Max());
            var roots = new List<double>();
            if (Math.Abs(a) < 1e-12)
            {
                if (Math.Abs(bb) > 1e-12) roots.Add(-c / bb);
            }
            else
            {
                double disc = bb * bb - 4 * a * c;
                if (disc >= 0)
                {
                    double sq = Math.Sqrt(disc);
                    roots.Add((-bb - sq) / (2 * a));
                    roots.Add((-bb + sq) / (2 * a));
                }
            }
            var valid = roots.Where(r => r >= least - 1e-9).ToList();
            if (valid.Count == 0) return Fallback(boundary);
            double rho = valid.Min();
            return new(p1 + x0 + x1 * (float)rho, (float)(rho + r1));
        }

        /// <summary>När klotens medelpunkter ligger så att ekvationerna saknar lösning: en sfär som omsluter dem.</summary>
        private static Sphere Fallback(List<Sphere> boundary)
        {
            var center = boundary.Aggregate(Vector3.Zero, (s, b) => s + b.Center) / boundary.Count;
            return new(center, boundary.Max(b => Vector3.Distance(center, b.Center) + b.Radius));
        }

        /// <summary>Löser m·x = v med Gausselimination, eller null om m är (nästan) singulär.</summary>
        private static double[]? Solve(double[,] m, double[] v)
        {
            int n = v.Length;
            var a = new double[n, n + 1];
            double scale = 0;
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++) { a[i, j] = m[i, j]; scale = Math.Max(scale, Math.Abs(m[i, j])); }
                a[i, n] = v[i];
            }
            for (int col = 0; col < n; col++)
            {
                int pivot = col;
                for (int r = col + 1; r < n; r++)
                    if (Math.Abs(a[r, col]) > Math.Abs(a[pivot, col])) pivot = r;
                if (Math.Abs(a[pivot, col]) <= 1e-9 * Math.Max(scale, 1e-12)) return null;
                for (int j = 0; j <= n; j++) (a[col, j], a[pivot, j]) = (a[pivot, j], a[col, j]);
                for (int r = 0; r < n; r++)
                {
                    if (r == col) continue;
                    double f = a[r, col] / a[col, col];
                    for (int j = col; j <= n; j++) a[r, j] -= f * a[col, j];
                }
            }
            var x = new double[n];
            for (int i = 0; i < n; i++) x[i] = a[i, n] / a[i, i];
            return x;
        }
    }
}

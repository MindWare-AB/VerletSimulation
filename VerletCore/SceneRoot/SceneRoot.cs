using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Scenens egen Verlet: den minsta sfär som helt omsluter alla Verlets på översta nivån, med deras
    /// radier medräknade. Ovanifrån och från sidan syns den som den minsta cirkeln runt dem, när de
    /// ligger i samma plan.
    ///
    /// Varje scen har en, <see cref="Of"/>, som visas som Root i editorns träd. Den finns inte bland scenens
    /// Verlets, så att den varken ritas, simuleras eller kan ändras, och räknas om varje gång den läses, så att
    /// den alltid följer när Verlets flyttas, läggs till, tas bort eller ändrar radie. När scenen sparas skrivs
    /// just den till filen som en vanlig Verlet, som Verlets på översta nivån pekar på med parent och har en constraint inuti
    /// mot. När filen öppnas lyfts den ut igen, och när filen importeras blir den den sammansatta Verleten.
    /// </summary>
    public static partial class SceneRoot
    {
        /// <summary>Färgen på ringen runt en sammansatt Verlet, som scenens egen Verlet och den omslutande runt en kropp.</summary>
        public static readonly Color CompositeColor = Color.FromArgb(190, 200, 225);

        /// <summary>
        /// Scenens egen Verlet, omräknad efter innehållet: den minsta sfären runt Verletarna på översta nivån, med deras sammanlagda
        /// massa och numret efter det högsta i scenen, så att ingen annan Verlet har det. I en tom scen har den varken radie eller massa.
        /// </summary>
        public static SceneVerlet Of(Scene scene)
        {
            var top = scene.Verlets.Where(v => v.Parent == null).ToList();
            var root = scene.Root;
            root.Id = scene.NextId();
            (root.Position, root.Radius) = Enclosing(top);
            root.Mass = top.Sum(v => v.Mass);
            return root;
        }

        /// <summary>
        /// Scenens egen Verlet i en sparad scen: den enda Verleten på översta nivån, med inre Verlets,
        /// och lika stor som den minsta sfären runt dem. Annars null, t.ex. i en fil från en äldre
        /// version, där en ensam sammansatt Verlet har marginal runt sina inre.
        /// </summary>
        public static SceneVerlet? Find(Scene scene)
        {
            var top = scene.Verlets.Where(v => v.Parent == null).ToList();
            if (top.Count != 1) return null;
            var root = top[0];
            var children = scene.Verlets.Where(v => v.Parent == root.Id).ToList();
            if (children.Count == 0) return null;
            var (center, radius) = Enclosing(children);
            float tolerance = 1e-3f * MathF.Max(1f, radius);
            return Vector3.Distance(center, root.Position) <= tolerance && MathF.Abs(radius - root.Radius) <= tolerance ? root : null;
        }

        /// <summary>
        /// Tar bort scenens egen Verlet ur en öppnad scen, om den har en, och returnerar den. Verlets
        /// som låg i den hamnar på översta nivån, och deras constraints mot den tas bort.
        /// </summary>
        public static SceneVerlet? Detach(Scene scene)
        {
            var root = Find(scene);
            if (root == null) return null;
            scene.Verlets.Remove(root);
            scene.Constraints.RemoveAll(c => c.Involves(root.Id));
            scene.Figures.RemoveAll(s => s.Involves(root.Id));
            scene.DropBrokenSurfaces();
            foreach (var v in scene.Verlets.Where(v => v.Parent == root.Id)) v.Parent = null;
            return root;
        }

        /// <summary>
        /// Sparar scenen med dess egen Verlet, <see cref="Of"/>, som Verlets på översta nivån
        /// pekar på med parent och har en constraint inuti mot. Den öppna scenen ändras inte. En tom scen sparas utan den.
        /// </summary>
        public static void SaveWithRoot(Scene scene, string path)
        {
            var top = scene.Verlets.Where(v => v.Parent == null).ToList();
            if (top.Count == 0)
            {
                scene.Save(path);
                return;
            }

            var root = Of(scene);
            var inside = top.Select(v => new SceneConstraint { Type = SceneConstraintType.Inside, A = v.Id, B = root.Id }).ToList();

            foreach (var v in top) v.Parent = root.Id;
            scene.Verlets.Insert(0, root);
            scene.Constraints.AddRange(inside);
            try
            {
                scene.Save(path);
            }
            finally
            {
                scene.Verlets.Remove(root);
                foreach (var c in inside) scene.Constraints.Remove(c);
                foreach (var v in top) v.Parent = null;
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

        /// <summary>Den minsta sfär som helt omsluter alla klot, givna som medelpunkt och radie.</summary>
        public static (Vector3 center, float radius) Enclosing(IEnumerable<(Vector3 center, float radius)> spheres)
        {
            var all = spheres.Select(s => new Ball(s.center, s.radius)).ToList();
            if (all.Count == 0) return (Vector3.Zero, 0f);

            // Ett klot helt inuti ett annat påverkar inte svaret, och skulle bara göra beräkningen osäker.
            // Två lika klot på samma ställe: bara det första behålls.
            var balls = new List<Ball>();
            for (int i = 0; i < all.Count; i++)
            {
                bool covered = false;
                for (int j = 0; j < all.Count && !covered; j++)
                {
                    if (j == i) continue;
                    float reach = Vector3.Distance(all[j].Center, all[i].Center) + all[i].Radius;
                    covered = reach < all[j].Radius - 1e-6f || (reach <= all[j].Radius && j < i);
                }
                if (!covered) balls.Add(all[i]);
            }

            // Slumpvis ordning ger förväntat linjär tid. Fast frö, så att samma scen ger samma ring.
            var random = new Random(12345);
            for (int i = balls.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (balls[i], balls[j]) = (balls[j], balls[i]);
            }

            var ball = Welzl(balls, balls.Count, []);
            var center = float.IsFinite(ball.Center.X) && float.IsFinite(ball.Center.Y) && float.IsFinite(ball.Center.Z)
                ? ball.Center
                : all.Aggregate(Vector3.Zero, (s, b) => s + b.Center) / all.Count;
            float radius = all.Max(b => Vector3.Distance(center, b.Center) + b.Radius);
            return (center, radius);
        }

        private static Ball Welzl(List<Ball> balls, int n, List<Ball> boundary)
        {
            if (n == 0 || boundary.Count == 4) return Support(boundary);
            var ball = balls[n - 1];
            var smaller = Welzl(balls, n - 1, boundary);
            if (Contains(smaller, ball)) return smaller;
            return Welzl(balls, n - 1, [.. boundary, ball]);
        }

        private static bool Contains(Ball outer, Ball inner) =>
            outer.Radius >= 0f && Vector3.Distance(outer.Center, inner.Center) + inner.Radius <= outer.Radius * (1f + 1e-5f) + 1e-6f;

        /// <summary>
        /// Den minsta sfär som alla klot i <paramref name="boundary"/> tangerar inifrån: medelpunkten
        /// ligger i det plan, den linje eller den punkt som deras medelpunkter spänner upp, och
        /// avståndet till varje medelpunkt är sfärens radie minus klotets.
        /// </summary>
        private static Ball Support(List<Ball> boundary)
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
        private static Ball Fallback(List<Ball> boundary)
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

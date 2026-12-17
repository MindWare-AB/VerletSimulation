using System.Drawing;
using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// En kropp som är den största tomma cirkeln mellan sina Verlets: den största cirkel som inte innehåller någon
    /// av dem, med deras radier medräknade. Verletarna ligger i <see cref="Verlet.Inner"/>, och de måste alltid vara
    /// minst tre. En Verlet med egna inre, som en <see cref="Ball"/>, räknas som ett klot. Ingen Body får ligga i en
    /// OuterBody, på någon nivå, och en OuterBody får inte själv ligga i någon Body; se <see cref="Body"/>.
    ///
    /// Mittpunkten ligger inom området som Verletarna spänner upp, det konvexa höljet runt deras mittpunkter, och
    /// mittpunkt och radie väljs så att den tomma cirkeln blir så stor som möjligt: mittpunkten är den punkt i
    /// höljet där det minsta avståndet till någon Verlets kant, |c − pᵢ| − rᵢ, är störst, och radien är det
    /// avståndet. Cirkeln räknas i planet som Verletarna ligger i, se <see cref="Update"/>.
    /// </summary>
    public class OuterBody : Body
    {
        /// <summary>Det minsta antalet Verlets en OuterBody måste innehålla.</summary>
        public const int MinimumVerlets = 3;

        /// <summary>
        /// Skapar kroppen mellan <paramref name="verlets"/>, som måste vara minst tre. Massan blir deras sammanlagda
        /// massa, och läget räknas direkt med <see cref="Update"/>.
        /// </summary>
        /// <exception cref="ArgumentException">Om det är färre än tre Verlets, eller om någon av dem är en Body eller innehåller en.</exception>
        public OuterBody(IEnumerable<Verlet> verlets, Color color) : base(0f, 0f, 0f, 0f, 0f, color)
        {
            var list = verlets.ToList();
            EnsureAllowedInside(list, nameof(verlets));
            Inner.AddRange(list);
            if (Inner.Count < MinimumVerlets)
                throw new ArgumentException($"En OuterBody måste innehålla minst {MinimumVerlets} Verlets, inte {Inner.Count}.", nameof(verlets));
            Mass = Inner.Sum(v => v.Mass);
            Update();
        }

        /// <summary>Verletarna som cirkeln ska hålla sig utanför: de i <see cref="Verlet.Inner"/>, var och en som ett klot.</summary>
        public IEnumerable<Verlet> OuterVerlets() => Inner;

        /// <summary>
        /// Räknar om kroppens mittpunkt och radie ur Verletarna: den största tomma cirkeln, med mittpunkten inom
        /// det konvexa höljet runt deras mittpunkter. Hastigheten blir medelvärdet av deras hastigheter, och förra
        /// positionen sätts till positionen, så att kroppen inte får en egen fart utöver deras.
        ///
        /// Cirkeln räknas i planet som Verletarna ligger i: det plan som går genom deras mittpunkt, den mittpunkt
        /// som är längst från den och den som är längst från linjen mellan dem. Ligger Verletarna i samma plan, som
        /// i VerletMotions sidvy med x = 0, är svaret exakt; annars räknas det med deras mittpunkter projicerade på
        /// planet. Om Verletarna överlappar så att det inte finns någon tom plats i höljet blir radien 0.
        ///
        /// Den största tomma cirkeln tangerar antingen tre Verlets, i en punkt inuti höljet, eller två lika nära
        /// Verlets, i en punkt på höljets kant. Alla sådana punkter prövas, och den med störst tom cirkel väljs.
        /// Det tar tid i storleksordningen n⁴ för n Verlets, vilket går bra för kroppar med några tiotal.
        ///
        /// Simuleringen räknar inte om kroppen av sig själv: anropa Update när Verletarna har flyttats, till
        /// exempel efter varje steg.
        /// </summary>
        /// <exception cref="InvalidOperationException">Om kroppen innehåller färre än tre Verlets, eller om en Body har lagts inuti den.</exception>
        public void Update()
        {
            if (Inner.Count < MinimumVerlets)
                throw new InvalidOperationException($"En OuterBody måste innehålla minst {MinimumVerlets} Verlets, men har {Inner.Count}.");
            EnsureAllowedInside();

            var verlets = OuterVerlets().ToList();
            if (verlets.Count == 0) return;
            var (origin, u, v) = Plane(verlets.Select(x => x.Position).ToList());
            var circles = verlets
                .Select(x => (X: (double)Vector3.Dot(x.Position - origin, u), Y: (double)Vector3.Dot(x.Position - origin, v), R: (double)x.Radius))
                .ToList();

            var (cx, cy, radius) = LargestEmptyCircle(circles);
            Position = origin + u * (float)cx + v * (float)cy;
            PreviousPosition = Position;
            Radius = (float)Math.Max(0.0, radius);
            Velocity = verlets.Aggregate(Vector3.Zero, (sum, x) => sum + x.Velocity) / verlets.Count;
        }

        // ---- Planet ----

        /// <summary>
        /// Ett plan genom punkterna, som en punkt i planet och två vinkelräta enhetsvektorer i det. Planet går genom
        /// den första punkten, den som är längst från den och den som är längst från linjen mellan dem. Ligger alla
        /// på en linje väljs ett plan genom linjen; är alla samma punkt blir det planet x = konstant.
        /// </summary>
        private static (Vector3 origin, Vector3 u, Vector3 v) Plane(List<Vector3> points)
        {
            var p0 = points[0];
            var p1 = points.MaxBy(p => Vector3.DistanceSquared(p, p0));
            var along = p1 - p0;
            var u = along.LengthSquared() > 1e-12f ? Vector3.Normalize(along) : Vector3.UnitZ;
            var p2 = points.MaxBy(p => { var d = p - p0; return (d - u * Vector3.Dot(d, u)).LengthSquared(); });
            var side = p2 - p0;
            var normal = Vector3.Cross(u, side);
            if (normal.LengthSquared() <= 1e-12f)
            {
                // På en linje: ett plan genom linjen, helst med x-axeln som normal, som sidvyns plan.
                normal = Vector3.Cross(u, Vector3.Cross(Vector3.UnitX, u));
                if (normal.LengthSquared() <= 1e-12f) normal = Vector3.Cross(u, Vector3.UnitY);
            }
            normal = Vector3.Normalize(normal);
            var v = Vector3.Normalize(Vector3.Cross(normal, u));
            return (p0, u, v);
        }

        // ---- Den största tomma cirkeln ----

        /// <summary>
        /// Mittpunkten i det konvexa höljet runt cirklarnas mittpunkter där det minsta avståndet till någon cirkels
        /// kant är störst, och det avståndet. Kandidaterna är punkterna som tangerar tre cirklar inuti höljet och
        /// punkterna på höljets kanter där två cirklar är lika nära.
        /// </summary>
        private static (double x, double y, double radius) LargestEmptyCircle(List<(double X, double Y, double R)> circles)
        {
            var hull = ConvexHull(circles.Select(c => (c.X, c.Y)).ToList());
            double bestX = circles.Average(c => c.X), bestY = circles.Average(c => c.Y);
            double best = Clearance(circles, bestX, bestY);
            void Try(double x, double y)
            {
                if (!double.IsFinite(x) || !double.IsFinite(y) || !InsideHull(hull, x, y)) return;
                double clearance = Clearance(circles, x, y);
                if (clearance > best) (best, bestX, bestY) = (clearance, x, y);
            }

            int n = circles.Count;
            // Punkter som tangerar tre cirklar utifrån: |c − pᵢ| = R + rᵢ för alla tre.
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                    for (int k = j + 1; k < n; k++)
                        foreach (var (x, y) in Tangent(circles[i], circles[j], circles[k]))
                            Try(x, y);

            // Punkter på höljets kanter där två cirklar är lika nära.
            for (int e = 0; e < hull.Count; e++)
            {
                var a = hull[e];
                var b = hull[(e + 1) % hull.Count];
                if (hull.Count == 2 && e == 1) break; // höljet är en sträcka: en kant
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                        foreach (double t in EqualOnSegment(a, b, circles[i], circles[j]))
                            Try(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
            }
            return (bestX, bestY, best);
        }

        /// <summary>Det minsta avståndet från punkten till någon cirkels kant, negativt om punkten är inuti en cirkel.</summary>
        private static double Clearance(List<(double X, double Y, double R)> circles, double x, double y)
        {
            double least = double.MaxValue;
            foreach (var c in circles)
                least = Math.Min(least, Math.Sqrt((x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y)) - c.R);
            return least;
        }

        /// <summary>
        /// Mittpunkterna i de cirklar som tangerar tre cirklar utifrån (Apollonius problem): |c − pᵢ|² = (R + rᵢ)².
        /// Skillnaderna mellan ekvationerna är linjära i c och R, så c uttrycks i R, och den första ekvationen ger
        /// en andragradsekvation i R. Ligger mittpunkterna på en linje finns ingen sådan punkt att pröva.
        /// </summary>
        private static IEnumerable<(double x, double y)> Tangent((double X, double Y, double R) p,
                                                              (double X, double Y, double R) q,
                                                              (double X, double Y, double R) s)
        {
            double a1 = 2 * (q.X - p.X), b1 = 2 * (q.Y - p.Y), c1 = 2 * (q.R - p.R);
            double d1 = q.X * q.X + q.Y * q.Y - q.R * q.R - (p.X * p.X + p.Y * p.Y - p.R * p.R);
            double a2 = 2 * (s.X - p.X), b2 = 2 * (s.Y - p.Y), c2 = 2 * (s.R - p.R);
            double d2 = s.X * s.X + s.Y * s.Y - s.R * s.R - (p.X * p.X + p.Y * p.Y - p.R * p.R);
            double det = a1 * b2 - a2 * b1;
            double scale = Math.Max(1e-12, Math.Abs(a1 * b2) + Math.Abs(a2 * b1));
            if (Math.Abs(det) <= 1e-9 * scale) yield break;

            // x = x0 + xr·R, y = y0 + yr·R.
            double x0 = (d1 * b2 - d2 * b1) / det, xr = -(c1 * b2 - c2 * b1) / det;
            double y0 = (a1 * d2 - a2 * d1) / det, yr = -(a1 * c2 - a2 * c1) / det;
            double u = x0 - p.X, v = y0 - p.Y;
            double qa = xr * xr + yr * yr - 1, qb = 2 * (u * xr + v * yr - p.R), qc = u * u + v * v - p.R * p.R;
            if (Math.Abs(qa) < 1e-12)
            {
                if (Math.Abs(qb) > 1e-12) { double r = -qc / qb; yield return (x0 + xr * r, y0 + yr * r); }
                yield break;
            }
            double disc = qb * qb - 4 * qa * qc;
            if (disc < 0) yield break;
            double sq = Math.Sqrt(disc);
            foreach (double r in new[] { (-qb - sq) / (2 * qa), (-qb + sq) / (2 * qa) })
                yield return (x0 + xr * r, y0 + yr * r);
        }

        /// <summary>
        /// Var på sträckan från <paramref name="a"/> till <paramref name="b"/>, som andel från 0 till 1, två cirklar
        /// är lika nära: |c − pᵢ| − rᵢ = |c − pⱼ| − rⱼ. En linje skär kurvan där det gäller i högst två punkter;
        /// de hittas genom att leta teckenbyten längs sträckan och halvera intervallen.
        /// </summary>
        private static IEnumerable<double> EqualOnSegment((double X, double Y) a, (double X, double Y) b,
                                                          (double X, double Y, double R) p, (double X, double Y, double R) q)
        {
            double Difference(double t)
            {
                double x = a.X + (b.X - a.X) * t, y = a.Y + (b.Y - a.Y) * t;
                return Math.Sqrt((x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y)) - p.R
                     - (Math.Sqrt((x - q.X) * (x - q.X) + (y - q.Y) * (y - q.Y)) - q.R);
            }

            const int samples = 32;
            double previousT = 0, previous = Difference(0);
            for (int s = 1; s <= samples; s++)
            {
                double t = (double)s / samples, value = Difference(t);
                if (previous == 0) yield return previousT;
                else if (Math.Sign(previous) != Math.Sign(value) && value != 0)
                {
                    double lo = previousT, hi = t, fLo = previous;
                    for (int iteration = 0; iteration < 50; iteration++)
                    {
                        double mid = (lo + hi) / 2, fMid = Difference(mid);
                        if (Math.Sign(fMid) == Math.Sign(fLo)) (lo, fLo) = (mid, fMid);
                        else hi = mid;
                    }
                    yield return (lo + hi) / 2;
                }
                (previousT, previous) = (t, value);
            }
            if (previous == 0) yield return 1;
        }

        /// <summary>
        /// Det konvexa höljet runt punkterna, moturs, med Andrews algoritm. Ligger alla på en linje blir det de två
        /// ändpunkterna, och är alla samma punkt blir det den punkten.
        /// </summary>
        private static List<(double X, double Y)> ConvexHull(List<(double X, double Y)> points)
        {
            var sorted = points.Distinct().OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
            if (sorted.Count <= 2) return sorted;
            static double Cross((double X, double Y) o, (double X, double Y) a, (double X, double Y) b) =>
                (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);

            var hull = new List<(double X, double Y)>();
            foreach (var pass in new[] { sorted, Enumerable.Reverse(sorted).ToList() })
            {
                int start = hull.Count;
                foreach (var p in pass)
                {
                    while (hull.Count >= start + 2 && Cross(hull[^2], hull[^1], p) <= 0) hull.RemoveAt(hull.Count - 1);
                    hull.Add(p);
                }
                hull.RemoveAt(hull.Count - 1);
            }
            return hull.Count >= 2 ? hull : [sorted[0], sorted[^1]];
        }

        /// <summary>
        /// Om punkten ligger i höljet, med en liten marginal för avrundningar. Är höljet en sträcka ska punkten ligga
        /// på den, och är det en punkt ska den vara den punkten.
        /// </summary>
        private static bool InsideHull(List<(double X, double Y)> hull, double x, double y)
        {
            double size = 1;
            foreach (var p in hull) size = Math.Max(size, Math.Max(Math.Abs(p.X), Math.Abs(p.Y)));
            double tolerance = 1e-9 * size;
            if (hull.Count == 1) return Math.Abs(x - hull[0].X) <= tolerance && Math.Abs(y - hull[0].Y) <= tolerance;
            if (hull.Count == 2)
            {
                var (a, b) = (hull[0], hull[1]);
                double dx = b.X - a.X, dy = b.Y - a.Y, length = Math.Sqrt(dx * dx + dy * dy);
                double t = ((x - a.X) * dx + (y - a.Y) * dy) / (length * length);
                double off = Math.Abs((x - a.X) * dy - (y - a.Y) * dx) / length;
                return t >= -1e-9 && t <= 1 + 1e-9 && off <= tolerance;
            }
            for (int i = 0; i < hull.Count; i++)
            {
                var a = hull[i];
                var b = hull[(i + 1) % hull.Count];
                double edge = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                if ((b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X) < -tolerance * edge) return false;
            }
            return true;
        }
    }
}

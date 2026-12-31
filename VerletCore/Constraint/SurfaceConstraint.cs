using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// A stannar mot en yta, triangeln mellan tre hörn, med sin egen yta mot den. Till skillnad från <see cref="PlaneConstraint"/> gäller det bara
    /// själva triangeln: bredvid den är vägen fri, och mot en kant eller ett hörn knuffas A bort från den närmaste punkten där. Båda sidorna är
    /// lika, och A stannar på den sida den kommer från. B är det första hörnet.
    ///
    /// Solve håller bara A utanför ytan. Studsen ger Simulation efter varje delsteg, med <see cref="Begin"/> och <see cref="End"/>, räknad från
    /// farten A kom med, eftersom Solve tar bort den.
    /// </summary>
    public class SurfaceConstraint(Verlet a, IReadOnlyList<Verlet> corners, float bounce = SurfaceConstraint.DefaultBounce) : Constraint(a, corners[0])
    {
        /// <summary>Studsen hos en vanlig Verlet, samma som för fotbollen, se <see cref="RollingBall.Bounce"/>.</summary>
        public const float DefaultBounce = 0.65f;

        /// <summary>Under den här farten mot ytan, i m/s, studsar A inte, så att den kan ligga still.</summary>
        private const float MinBounceSpeed = 0.3f;

        public IReadOnlyList<Verlet> Corners { get; } = corners;

        /// <summary>Hur stor del av farten mot ytan som är kvar åt andra hållet efter en studs, 0–1.</summary>
        public float Bounce { get; } = bounce;

        // A och de tre hörnen: hur långt de flyttades av sin fart i delsteget, och stöten i det, om det blev någon.
        private readonly Vector3[] _moved = new Vector3[1 + SceneFigure.SurfaceCorners];
        private Vector3 _hitNormal, _hitShares;

        /// <summary>Hur mycket A är inne i ytan, i meter, eller noll.</summary>
        public float Error => MathF.Max(0f, A.Radius - Contact().distance);

        /// <summary>
        /// Avståndet från triangeln till A:s mitt, riktningen dit från den närmaste punkten, och hörnens andelar i den punkten. Har mitten gått
        /// igenom ytan i det här delsteget är avståndet negativt, och riktningen mot den sida den kom från.
        /// </summary>
        public (Vector3 normal, float distance, Vector3 shares) Contact()
        {
            Vector3 p = A.Position, p0 = Corners[0].Position, p1 = Corners[1].Position, p2 = Corners[2].Position;
            var (foot, shares) = Closest(p, p0, p1, p2);
            var plane = FigureShape.NormalOf(p0, p1, p2);

            Vector3 from = Before(A), q0 = Before(Corners[0]), q1 = Before(Corners[1]), q2 = Before(Corners[2]);
            float height = Vector3.Dot(plane, p - p0), before = Vector3.Dot(FigureShape.NormalOf(q0, q1, q2), from - q0);
            if (height * before < 0f)
            {
                // Mitten har bytt sida av planet. Gick den genom triangeln, eller förbi den?
                float t = before / (before - height);
                Vector3 r0 = Vector3.Lerp(q0, p0, t), r1 = Vector3.Lerp(q1, p1, t), r2 = Vector3.Lerp(q2, p2, t), at = Vector3.Lerp(from, p, t);
                float size = MathF.Max(Vector3.DistanceSquared(r0, r1), Vector3.DistanceSquared(r0, r2));
                if (Vector3.DistanceSquared(Closest(at, r0, r1, r2).point, at) <= 1e-6f * size) return (before > 0f ? plane : -plane, -MathF.Abs(height), shares);
            }

            float distance = Vector3.Distance(p, foot);
            return (distance > 1e-6f ? (p - foot) / distance : before < 0f ? -plane : plane, distance, shares);
        }

        /// <summary>Var en Verlet var före delsteget. En tung flyttas inte av simuleringen, och har ingen förra position att räkna med.</summary>
        private static Vector3 Before(Verlet v) => v.InverseMass == 0f ? v.Position : v.PreviousPosition;

        /// <summary>Knuffar A och hörnen åt var sitt håll. Hörnen delar på knuffen efter hur nära A de är, så att ytan börjar rotera när den träffas långt från mitten.</summary>
        public override void Solve()
        {
            var (normal, distance, shares) = Contact();
            float error = A.Radius - distance;
            if (error <= 0f || normal == Vector3.Zero) return;
            float sum = A.InverseMass;
            for (int i = 0; i < Corners.Count; i++) sum += shares[i] * shares[i] * Corners[i].InverseMass;
            if (sum <= 0f) return;
            (_hitNormal, _hitShares) = (normal, shares);
            var push = normal * (error / sum);
            A.Position += push * A.InverseMass;
            for (int i = 0; i < Corners.Count; i++) Corners[i].Position -= push * (shares[i] * Corners[i].InverseMass);
        }

        /// <summary>De Verlets som får farten när <paramref name="v"/> studsar: den själv, eller allt som rör sig inuti en sammansatt.</summary>
        protected virtual IReadOnlyList<Verlet> PartsOf(Verlet v) => [v];

        private Verlet Member(int i) => i == 0 ? A : Corners[i - 1];

        /// <summary>Hur långt en Verlet har flyttats i delsteget, för en sammansatt i medeltal efter massan, och dess inversa massa.</summary>
        private (Vector3 moved, float inverseMass) Motion(Verlet v)
        {
            float mass = 0f;
            var total = Vector3.Zero;
            foreach (var part in PartsOf(v))
            {
                if (part.InverseMass == 0f) continue;
                mass += part.Mass;
                total += (part.Position - part.PreviousPosition) * part.Mass;
            }
            return mass > 0f ? (total / mass, 1f / mass) : (Vector3.Zero, 0f);
        }

        /// <summary>När Verlets har flyttats efter sin fart, och innan constraints löses.</summary>
        internal void Begin()
        {
            _hitNormal = Vector3.Zero;
            for (int i = 0; i < _moved.Length; i++) _moved[i] = Motion(Member(i)).moved;
        }

        /// <summary>När constraints är lösta: ger A och hörnen farten efter studsen. Rörelsemängden är densamma före och efter.</summary>
        internal void End(float h)
        {
            if (_hitNormal == Vector3.Zero) return;
            Span<float> weights = [1f, -_hitShares.X, -_hitShares.Y, -_hitShares.Z];
            Span<float> inverse = stackalloc float[weights.Length];
            float into = 0f, away = 0f, sum = 0f;
            for (int i = 0; i < weights.Length; i++)
            {
                var (moved, inverseMass) = Motion(Member(i));
                into -= weights[i] * Vector3.Dot(_moved[i], _hitNormal);
                away += weights[i] * Vector3.Dot(moved, _hitNormal);
                sum += weights[i] * weights[i] * inverseMass;
                inverse[i] = inverseMass;
            }
            float missing = Bounce * into - away;
            if (into <= MinBounceSpeed * h || missing <= 0f || sum <= 0f) return;
            for (int i = 0; i < weights.Length; i++)
            {
                if (inverse[i] == 0f) continue;
                var change = _hitNormal * (missing / sum * weights[i] * inverse[i]);
                foreach (var part in PartsOf(Member(i)))
                    if (part.InverseMass > 0f) part.PreviousPosition -= change;
            }
        }

        /// <summary>Den punkt i triangeln a, b, c som är närmast p, inuti, på en kant eller i ett hörn, och hörnens andelar i den, som tillsammans är 1.</summary>
        public static (Vector3 point, Vector3 shares) Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, normal = Vector3.Cross(ab, ac);
            float area = normal.LengthSquared();
            if (area > 1e-20f)
            {
                float forB = Vector3.Dot(Vector3.Cross(p - a, ac), normal) / area, forC = Vector3.Dot(Vector3.Cross(ab, p - a), normal) / area;
                if (forB >= 0f && forC >= 0f && forB + forC <= 1f) return (a + ab * forB + ac * forC, new Vector3(1f - forB - forC, forB, forC));
            }
            // Utanför triangeln är den närmaste punkten på en av kanterna.
            float ofAb = Along(a, b), ofBc = Along(b, c), ofCa = Along(c, a);
            Vector3 onAb = Vector3.Lerp(a, b, ofAb), onBc = Vector3.Lerp(b, c, ofBc), onCa = Vector3.Lerp(c, a, ofCa);
            float dAb = Vector3.DistanceSquared(p, onAb), dBc = Vector3.DistanceSquared(p, onBc), dCa = Vector3.DistanceSquared(p, onCa);
            if (dAb <= dBc && dAb <= dCa) return (onAb, new Vector3(1f - ofAb, ofAb, 0f));
            return dBc <= dCa ? (onBc, new Vector3(0f, 1f - ofBc, ofBc)) : (onCa, new Vector3(ofCa, 0f, 1f - ofCa));

            float Along(Vector3 from, Vector3 to)
            {
                var edge = to - from;
                float length = edge.LengthSquared();
                return length > 1e-20f ? Math.Clamp(Vector3.Dot(p - from, edge) / length, 0f, 1f) : 0f;
            }
        }
    }
}

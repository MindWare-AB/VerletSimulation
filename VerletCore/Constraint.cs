using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Basklass för en constraint mellan två Verlets. Solve() flyttar Verlets
    /// direkt (positionsbaserad dynamik) så att villkoret uppfylls.
    /// Korrektionen fördelas efter invers massa, så tyngre Verlets flyttas mindre.
    /// </summary>
    public abstract class Constraint
    {
        public Verlet A { get; }
        public Verlet B { get; }

        protected Constraint(Verlet a, Verlet b)
        {
            A = a;
            B = b;
        }

        public abstract void Solve();

        /// <summary>
        /// Flyttar A och B längs normalen (riktning från A mot B) så att avståndet ändras med <paramref name="error"/>.
        /// Positivt error = avståndet ska öka.
        /// </summary>
        protected void ApplyCorrection(Vector3 normal, float error)
        {
            float wA = A.InverseMass;
            float wB = B.InverseMass;
            float wSum = wA + wB;
            if (wSum <= 0f) return;

            Vector3 correction = normal * (error / wSum);
            A.Position -= correction * wA;
            B.Position += correction * wB;
        }

        /// <summary>Riktning och avstånd från A till B. Ger en godtycklig riktning om de ligger exakt på varandra.</summary>
        protected (Vector3 normal, float distance) Separation()
        {
            Vector3 delta = B.Position - A.Position;
            float distance = delta.Length();
            Vector3 normal = distance > 1e-6f ? delta / distance : Vector3.UnitY;
            return (normal, distance);
        }
    }

    /// <summary>Håller ett fast avstånd mellan mittpunkterna på A och B.</summary>
    public class DistanceConstraint : Constraint
    {
        public float Distance { get; set; }

        public DistanceConstraint(Verlet a, Verlet b, float distance) : base(a, b)
        {
            Distance = distance;
        }

        /// <summary>Använder nuvarande avstånd mellan A och B som fast avstånd.</summary>
        public DistanceConstraint(Verlet a, Verlet b) : this(a, b, Vector3.Distance(a.Position, b.Position)) { }

        public override void Solve()
        {
            var (normal, distance) = Separation();
            ApplyCorrection(normal, Distance - distance);
        }
    }

    /// <summary>A (Inner) ska ligga helt inuti B (Outer).</summary>
    public class InsideConstraint : Constraint
    {
        public Verlet Inner => A;
        public Verlet Outer => B;

        public InsideConstraint(Verlet inner, Verlet outer) : base(inner, outer) { }

        public override void Solve()
        {
            float maxDistance = Outer.Radius - Inner.Radius;
            // Snabbt test utan kvadratrot: redan innanför, inget att göra.
            if (Vector3.DistanceSquared(A.Position, B.Position) <= maxDistance * maxDistance) return;

            var (normal, distance) = Separation();
            ApplyCorrection(normal, maxDistance - distance); // negativt: dra ihop
        }
    }

    /// <summary>A och B får inte överlappa varandra.</summary>
    public class OutsideConstraint : Constraint
    {
        public OutsideConstraint(Verlet a, Verlet b) : base(a, b) { }

        public override void Solve()
        {
            float minDistance = A.Radius + B.Radius;
            // Snabbt test utan kvadratrot: de flesta par ligger långt isär.
            if (Vector3.DistanceSquared(A.Position, B.Position) >= minDistance * minDistance) return;

            var (normal, distance) = Separation();
            ApplyCorrection(normal, minDistance - distance); // positivt: skjut isär
        }
    }
}

namespace VerletCore
{
    /// <summary>
    /// Håller vinkeln vid ledpunkten <see cref="Joint"/>, mellan riktningarna mot ändpunkterna A och B,
    /// mellan <see cref="MinAngle"/> och <see cref="MaxAngle"/> grader, i tre dimensioner. 180° är rakt,
    /// som ett utsträckt knä. Är vinkeln utanför intervallet flyttas alla tre Verlets mot den närmaste
    /// gränsen, positionsbaserat som de andra constraints: varje Verlet flyttas efter sin inversa massa,
    /// så att tunga (Heavy) aldrig flyttas och tyngre flyttas mindre.
    /// </summary>
    public class AngleConstraint : Constraint
    {
        public Verlet Joint { get; }

        /// <summary>Minsta vinkel i grader, 0–180.</summary>
        public float MinAngle { get; set; }

        /// <summary>Största vinkel i grader, 0–180.</summary>
        public float MaxAngle { get; set; }

        public AngleConstraint(Verlet a, Verlet joint, Verlet b, float minAngle, float maxAngle) : base(a, b)
        {
            Joint = joint;
            MinAngle = minAngle;
            MaxAngle = maxAngle;
        }

        /// <summary>Vinkeln vid ledpunkten i grader, eller NaN om en ändpunkt ligger på ledpunkten.</summary>
        public float Angle => AngleAt(A.Position, Joint.Position, B.Position);

        /// <summary>Vinkeln vid <paramref name="joint"/> mellan riktningarna mot <paramref name="a"/> och <paramref name="b"/>, i grader.</summary>
        public static float AngleAt(Vector3 a, Vector3 joint, Vector3 b)
        {
            Vector3 u = a - joint, v = b - joint;
            float lu = u.Length(), lv = v.Length();
            if (lu < 1e-6f || lv < 1e-6f) return float.NaN;
            return MathF.Acos(Math.Clamp(Vector3.Dot(u, v) / (lu * lv), -1f, 1f)) * 180f / MathF.PI;
        }

        /// <summary>Hur många grader vinkeln ligger utanför intervallet, eller 0.</summary>
        public float AngleError
        {
            get
            {
                float angle = Angle;
                if (float.IsNaN(angle)) return 0f;
                float low = MathF.Min(MinAngle, MaxAngle), high = MathF.Max(MinAngle, MaxAngle);
                return angle < low ? low - angle : angle > high ? angle - high : 0f;
            }
        }

        public override void Solve()
        {
            Vector3 u = A.Position - Joint.Position, v = B.Position - Joint.Position;
            float lu = u.Length(), lv = v.Length();
            if (lu < 1e-6f || lv < 1e-6f) return;
            Vector3 nu = u / lu, nv = v / lv;
            float cos = Math.Clamp(Vector3.Dot(nu, nv), -1f, 1f);
            float angle = MathF.Acos(cos);
            float low = Math.Clamp(MathF.Min(MinAngle, MaxAngle), 0f, 180f) * MathF.PI / 180f;
            float high = Math.Clamp(MathF.Max(MinAngle, MaxAngle), 0f, 180f) * MathF.PI / 180f;
            float error = angle < low ? angle - low : angle > high ? angle - high : 0f;
            if (MathF.Abs(error) < 1e-5f) return; // inom avrundningen, t.ex. en rak led som ska vara rak

            // Hur vinkeln ändras när A och B flyttas (gradienten). Ligger de tre på en linje är riktningen
            // vinkelrät mot linjen: mot samma sida för att böja en rak led, mot var sin för att öppna en hopfälld.
            Vector3 gA, gB;
            float sin = MathF.Sqrt(MathF.Max(0f, 1f - cos * cos));
            if (sin > 1e-4f)
            {
                gA = -(nv - cos * nu) / (lu * sin);
                gB = -(nu - cos * nv) / (lv * sin);
            }
            else
            {
                Vector3 side = Vector3.Cross(nu, MathF.Abs(nu.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX);
                side = Vector3.Normalize(side);
                gA = (cos < 0f ? -side : side) / lu;
                gB = -side / lv;
            }
            Vector3 gJ = -(gA + gB);

            float wA = A.InverseMass, wB = B.InverseMass, wJ = Joint.InverseMass;
            float sum = wA * gA.LengthSquared() + wB * gB.LengthSquared() + wJ * gJ.LengthSquared();
            if (sum <= 1e-12f) return;
            float lambda = -error / sum;
            A.Position += gA * (wA * lambda);
            B.Position += gB * (wB * lambda);
            Joint.Position += gJ * (wJ * lambda);
        }
    }
}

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
    ///
    /// Vinkeln kan dessutom ha gränser för vridningen, se <see cref="SetTwist"/>: riktningen mot B kring axeln
    /// mot A, mätt från en referensriktning som följer kroppen. Tillsammans anger böjningen och vridningen
    /// riktningen mot B relativt riktningen mot A i tre dimensioner.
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

        // ---- Vridning ----

        /// <summary>Minsta och största vridvinkel i grader; den största kan vara över 180 när intervallet går förbi 180.</summary>
        public float MinTwist { get; private set; }
        public float MaxTwist { get; private set; }
        public bool HasTwist => _points != null;

        // A, led, B och kroppens tre Verlets. Samma Verlet kan stå flera gånger; _first är dess första plats.
        private Verlet[]? _points;
        private int[] _first = [];
        private BodyAxis _axis;

        /// <summary>
        /// Begränsar vridvinkeln till mellan <paramref name="min"/> och <paramref name="max"/> grader, mätt från
        /// axeln <paramref name="axis"/> i koordinatsystemet som de tre Verlets bildar, se <see cref="TwistGeometry"/>.
        /// </summary>
        public void SetTwist(Verlet origin, Verlet left, Verlet right, BodyAxis axis, float min, float max)
        {
            Verlet[] points = [A, Joint, B, origin, left, right];
            _points = points;
            _first = points.Select(p => Array.FindIndex(points, q => ReferenceEquals(p, q))).ToArray();
            _axis = axis;
            MinTwist = min;
            MaxTwist = max;
        }

        /// <summary>Vridvinkeln i grader, -180 till 180, eller NaN om den saknar gränser eller betydelse (t.ex. en rak led).</summary>
        public float Twist
        {
            get
            {
                if (_points == null || TwistGeometry.Frame(_points[3].Position, _points[4].Position, _points[5].Position) is not { } frame) return float.NaN;
                return TwistGeometry.Twist(A.Position, Joint.Position, B.Position, TwistGeometry.AxisOf(frame, _axis)) * 180f / MathF.PI;
            }
        }

        /// <summary>Hur många grader vridningen ligger utanför intervallet: positivt över, negativt under, annars 0.</summary>
        public float TwistError
        {
            get
            {
                float twist = Twist;
                if (float.IsNaN(twist)) return 0f;
                float half = (MaxTwist - MinTwist) / 2f;
                float fromMiddle = TwistGeometry.Wrap(twist - (MinTwist + half));
                return fromMiddle > half ? fromMiddle - half : fromMiddle < -half ? fromMiddle + half : 0f;
            }
        }

        public override void Solve()
        {
            SolveBend();
            if (_points != null) SolveTwist(_points);
        }

        /// <summary>
        /// Vrider tillbaka A och B till den närmaste gränsen med den minsta förflyttningen, räknat efter
        /// massorna. Leden och kroppens tre Verlets får motkraften, så att kroppen varken knuffar iväg eller
        /// snurrar sig själv: förflyttningarna gånger massan tar ut varandra, och deras moment också.
        /// </summary>
        private void SolveTwist(Verlet[] points)
        {
            float error = TwistError * MathF.PI / 180f;
            if (MathF.Abs(error) < 1e-5f) return;
            error = Math.Clamp(error, -0.5f, 0.5f); // ett stort fel rättas under flera varv

            Vector3 o = points[3].Position, l = points[4].Position, r = points[5].Position;
            Vector3 reference = TwistGeometry.AxisOf(TwistGeometry.Frame(o, l, r)!.Value, _axis);
            Vector3 u = A.Position - Joint.Position, c = B.Position - Joint.Position;
            float lu = u.Length();
            Vector3 axis = u / lu;
            Vector3 cp = c - axis * Vector3.Dot(c, axis), rp = reference - axis * Vector3.Dot(reference, axis);

            // Hur vridningen ändras när B flyttas, när referensen vrids (som ett moment) och när A flyttas.
            // Det sista följer av att vridningen inte ändras när allt vrids tillsammans.
            Vector3 gB = Vector3.Cross(axis, cp) / cp.LengthSquared();
            Vector3 torque = Vector3.Cross(reference, -Vector3.Cross(axis, rp) / rp.LengthSquared());
            Vector3 gA = Vector3.Cross(-(Vector3.Cross(c, gB) + torque), u) / (lu * lu);

            // Momentet på referensen fördelas på kroppens tre Verlets som en stel vridning kring deras mitt.
            Vector3 middle = (o + l + r) / 3f;
            Vector3 dO = o - middle, dL = l - middle, dR = r - middle;
            if (StiffTurn(dO, dL, dR, torque) is not { } turn) return;

            Span<Vector3> g = [gA, -(gA + gB), gB, Vector3.Cross(turn, dO), Vector3.Cross(turn, dL), Vector3.Cross(turn, dR)];
            for (int i = 1; i < 6; i++)
                if (_first[i] != i) { g[_first[i]] += g[i]; g[i] = Vector3.Zero; }

            // rate är hur mycket vridningen ändrats av rörelsen under delsteget.
            float sum = 0f, rate = 0f;
            for (int i = 0; i < 6; i++)
            {
                sum += points[i].InverseMass * g[i].LengthSquared();
                rate += Vector3.Dot(g[i], points[i].Position - points[i].PreviousPosition);
            }
            if (!(sum > 1e-12f)) return;

            // Gränsen får bromsa vridningen till stillastående men inte kasta tillbaka den. Det som återstår av
            // felet rättas genom att även den förra positionen flyttas, vilket inte ger någon fart. Annars skulle
            // en led som kommit långt utanför, t.ex. en rak led som böjts åt fel håll, sprattla av sig själv.
            float braked = error > 0f ? Math.Clamp(rate, 0f, error) : Math.Clamp(rate, error, 0f);
            float unbraked = error - braked;
            for (int i = 0; i < 6; i++)
            {
                if (_first[i] != i) continue;
                Vector3 move = g[i] * (points[i].InverseMass / sum);
                points[i].Position -= move * error;
                if (points[i].InverseMass > 0f) points[i].PreviousPosition -= move * unbraked;
            }
        }

        /// <summary>Vridningen w där summan av d × (w × d) för de tre punkterna är momentet, eller null om de ligger på en linje.</summary>
        private static Vector3? StiffTurn(Vector3 a, Vector3 b, Vector3 c, Vector3 torque)
        {
            float square = a.LengthSquared() + b.LengthSquared() + c.LengthSquared();
            Vector3 Row(Vector3 unit, float ka, float kb, float kc) => unit * square - a * ka - b * kb - c * kc;
            Vector3 r0 = Row(Vector3.UnitX, a.X, b.X, c.X), r1 = Row(Vector3.UnitY, a.Y, b.Y, c.Y), r2 = Row(Vector3.UnitZ, a.Z, b.Z, c.Z);
            float det = Vector3.Dot(r0, Vector3.Cross(r1, r2));
            if (!(MathF.Abs(det) > 1e-9f * square * square * square)) return null;
            return (Vector3.Cross(r1, r2) * torque.X + Vector3.Cross(r2, r0) * torque.Y + Vector3.Cross(r0, r1) * torque.Z) / det;
        }

        private void SolveBend()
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

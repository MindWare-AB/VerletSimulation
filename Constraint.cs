using System.Numerics;

namespace VerletSimulation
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

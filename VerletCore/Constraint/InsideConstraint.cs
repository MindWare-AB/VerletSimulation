using System.Numerics;

namespace VerletCore
{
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
}

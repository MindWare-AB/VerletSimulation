using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// A (Inner) ska ligga helt inuti B (Outer). Är B en fast behållare, som skålen, studsar A mot insidan, se <see cref="Constraint.Bounce"/>.
    /// </summary>
    public class InsideConstraint : Constraint
    {
        public Verlet Inner => A;
        public Verlet Outer => B;

        public InsideConstraint(Verlet inner, Verlet outer) : base(inner, outer) { }

        public override float Error => MathF.Max(0f, Vector3.Distance(A.Position, B.Position) + A.Radius - B.Radius);

        protected override void Move()
        {
            float maxDistance = Outer.Radius - Inner.Radius;
            // Snabbt test utan kvadratrot: redan innanför, inget att göra.
            if (Vector3.DistanceSquared(A.Position, B.Position) <= maxDistance * maxDistance) return;

            var (normal, distance) = Separation();
            ApplyCorrection(normal, maxDistance - distance); // negativt: dra ihop
            Bounce?.Touch(normal, distance - maxDistance, Vector4.UnitX);
            Rub(normal, distance - maxDistance, normal * -Inner.Radius, normal * -Outer.Radius); // de möts på andra sidan om Inner
        }
    }
}

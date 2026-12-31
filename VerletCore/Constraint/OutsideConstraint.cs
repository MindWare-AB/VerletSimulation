using System.Numerics;

namespace VerletCore
{
    /// <summary>A och B får inte överlappa varandra.</summary>
    public class OutsideConstraint : Constraint
    {
        public OutsideConstraint(Verlet a, Verlet b) : base(a, b) { }

        public override float Error => MathF.Max(0f, A.Radius + B.Radius - Vector3.Distance(A.Position, B.Position));

        protected override void Move()
        {
            float minDistance = A.Radius + B.Radius;
            // Snabbt test utan kvadratrot: de flesta par ligger långt isär.
            if (Vector3.DistanceSquared(A.Position, B.Position) >= minDistance * minDistance) return;

            var (normal, distance) = Separation();
            ApplyCorrection(normal, minDistance - distance); // positivt: skjut isär
            Bounce?.Touch(-normal, minDistance - distance, Vector4.UnitX);
            Rub(normal, minDistance - distance, normal * A.Radius, normal * -B.Radius);
        }
    }
}

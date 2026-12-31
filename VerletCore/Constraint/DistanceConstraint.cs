using System.Numerics;

namespace VerletCore
{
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

        public override float Error => MathF.Abs(Vector3.Distance(A.Position, B.Position) - Distance);

        protected override void Move()
        {
            var (normal, distance) = Separation();
            ApplyCorrection(normal, Distance - distance);
        }
    }
}

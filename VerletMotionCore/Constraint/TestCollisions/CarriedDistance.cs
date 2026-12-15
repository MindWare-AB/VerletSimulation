using System.Numerics;
using System.Reflection;

namespace VerletMotionCore
{
    public sealed partial class TestCollisions
    {
        private sealed class CarriedDistance(DistanceConstraint original, List<Composite> carried)
            : DistanceConstraint(original.A, original.B, original.Distance)
        {
            public override void Solve() => Carry(carried, base.Solve);
        }
    }
}

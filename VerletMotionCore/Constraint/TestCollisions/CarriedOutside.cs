using System.Numerics;
using System.Reflection;

namespace VerletMotionCore
{
    public sealed partial class TestCollisions
    {
        private sealed class CarriedOutside(Verlet a, Verlet b, List<Composite> carried) : OutsideConstraint(a, b)
        {
            public override void Solve() => Carry(carried, base.Solve);
        }
    }
}

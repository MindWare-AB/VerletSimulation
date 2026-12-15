using System.Numerics;
using System.Reflection;

namespace VerletMotionCore
{
    public sealed partial class TestCollisions
    {
        private sealed class CarriedInside(Verlet inner, Verlet outer, List<Composite> carried) : InsideConstraint(inner, outer)
        {
            public override void Solve() => Carry(carried, base.Solve);
        }
    }
}

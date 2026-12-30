namespace VerletCore
{
    public sealed partial class TestCollisions
    {
        private sealed class CarriedPlane(PlaneConstraint original, List<Composite> carried)
            : PlaneConstraint(original.A, original.Corners, original.Distance, original.AtLeast)
        {
            public override void Solve() => Carry(carried, base.Solve);
        }
    }
}

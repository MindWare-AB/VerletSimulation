namespace VerletCore
{
    public sealed partial class TestCollisions
    {
        private sealed class CarriedSurface(Verlet a, IReadOnlyList<Verlet> corners, float bounce, List<Composite> carried) : SurfaceConstraint(a, corners, bounce)
        {
            public override void Solve() => Carry(carried, base.Solve);

            // Ringen är tung i simuleringen, och farten finns i det som är inuti den.
            protected override IReadOnlyList<Verlet> PartsOf(Verlet v) =>
                carried.Find(c => c.Ring == v) is { } composite ? composite.PinnedInScene ? [] : composite.Movable : base.PartsOf(v);
        }
    }
}

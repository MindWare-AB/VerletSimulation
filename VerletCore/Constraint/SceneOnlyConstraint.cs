namespace VerletCore
{
    /// <summary>
    /// En constraint som bara finns i scenen och inte gör något i simuleringen: SceneBuilder bygger en rörelse
    /// (SceneConstraintType.Motion) som den, så att simuleringens constraints ligger i samma ordning som scenens.
    /// Testerna lägger till rörelsen själv, som en MotionConstraint i VerletMotionCore.
    /// </summary>
    public sealed class SceneOnlyConstraint : Constraint
    {
        public SceneOnlyConstraint(Verlet a, Verlet b) : base(a, b) { }

        public override void Solve() { }
    }
}

using System.Numerics;
using System.Reflection;

namespace VerletMotionCore
{
    public sealed partial class TestCollisions
    {
        /// <summary>En kropp på översta nivån: dess yttre sfär och de Verlets som kolliderar.</summary>
        private sealed record Body(Verlet Outer, List<Verlet> Leaves, HashSet<Verlet> Members);
    }
}

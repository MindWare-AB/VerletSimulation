using System.Numerics;
using System.Reflection;

namespace VerletCore
{
    public sealed partial class TestCollisions
    {
        /// <summary>
        /// En kropp på översta nivån: dess yttre sfär, de Verlets som kolliderar, och alla dess delar, lederna och det som är
        /// mellan dem, när också de kolliderar.
        /// </summary>
        private sealed record Body(Verlet Outer, List<Verlet> Leaves, HashSet<Verlet> Members, List<Limb> Parts);
    }
}

using System.Numerics;
using System.Reflection;

namespace VerletCore
{
    public sealed partial class TestCollisions
    {
        /// <summary>
        /// Något som krockar: dess yttre sfär, det som ligger närmast inuti den, och för en gubbe alla delar, lederna och det som är mellan
        /// dem. En tom Verlet har inget av det. <paramref name="Leaves"/> är alla tomma Verlets i den, eller den själv om den är tom.
        /// </summary>
        private sealed record Body(Verlet Outer, List<Body> Inner, List<Limb> Parts, List<Verlet> Leaves);
    }
}

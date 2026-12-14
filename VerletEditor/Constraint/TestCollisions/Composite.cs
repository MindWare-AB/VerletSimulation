using System.Numerics;
using System.Reflection;

namespace VerletEditor
{
    public sealed partial class TestCollisions
    {
        /// <summary>
        /// En sammansatt Verlet i simuleringen: ringen, dess närmaste inre, alla inre på alla nivåer, och de
        /// inre som följer med när ringen flyttas: alla som inte är tunga i scenen.
        /// </summary>
        private sealed record Composite(Verlet Ring, List<Verlet> Children, List<Verlet> Descendants, List<Verlet> Movable, bool HeavyInScene);
    }
}

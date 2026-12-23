using System.Numerics;
using System.Reflection;

namespace VerletMotionCore
{
    public sealed partial class TestCollisions
    {
        /// <summary>
        /// En sammansatt Verlet i simuleringen: ringen, dess närmaste inre, alla inre på alla nivåer, de inre som
        /// följer med när ringen flyttas (alla som inte är tunga i scenen), om ringen är tung i scenen och om den
        /// är en omslutande Verlet runt en kropp (<see cref="SceneVerlet.Enclosing"/>), med sin minsta radie (<see cref="SceneVerlet.MinRadius"/>).
        /// </summary>
        private sealed record Composite(Verlet Ring, List<Verlet> Children, List<Verlet> Descendants, List<Verlet> Movable,
                                        bool PinnedInScene, bool Enclosing, float MinRadius);
    }
}

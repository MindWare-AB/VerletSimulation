using System.Numerics;
using System.Reflection;

namespace VerletMotionCore
{
    public sealed partial class TestCollisions
    {
        /// <summary>
        /// En sammansatt Verlet i simuleringen: ringen, dess närmaste inre, alla inre på alla nivåer, de inre som
        /// följer med när ringen flyttas (alla som inte är tunga i scenen), om ringen är tung i scenen och om den
        /// är en omslutande Verlet runt en kropp (<see cref="SceneVerlet.Enclosing"/>), och den radie som valts för den i editorn, som den aldrig blir mindre än (0 om ingen).
        /// </summary>
        private sealed record Composite(Verlet Ring, List<Verlet> Children, List<Verlet> Descendants, List<Verlet> Movable,
                                        bool HeavyInScene, bool Enclosing, float ChosenRadius);
    }
}

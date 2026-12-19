using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>Sorternas constraints mellan Verlets.</summary>
    public enum SceneConstraintType
    {
        /// <summary>Fast avstånd mellan mittpunkterna.</summary>
        Distance,
        /// <summary>A ska ligga helt inuti B.</summary>
        Inside,
        /// <summary>A och B får inte överlappa.</summary>
        Outside,
        /// <summary>Vinkeln vid ledpunkten Joint, mellan riktningarna mot A och B, hålls mellan MinAngle och MaxAngle.</summary>
        Angle,
        /// <summary>
        /// Rörelsen för en kropp: A är kroppens omslutande Verlet och B dess rot-Verlet. Constrainten håller rörelsefilen
        /// (Motion), vilken Verlet varje led är (Joints), skalan, styrkan på dragningen och dämpningen. SceneBuilder bygger
        /// den som en SceneOnlyConstraint, som inte gör något; i testerna blir den en MotionConstraint i VerletMotionCore.
        /// </summary>
        Motion
    }
}

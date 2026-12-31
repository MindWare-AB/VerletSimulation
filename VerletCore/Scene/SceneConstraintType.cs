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
        /// <summary>A stannar mot ytan med hörnen Corners, bara där triangeln är, se <see cref="SurfaceConstraint"/>. B är det första hörnet.</summary>
        Surface,
        /// <summary>A hålls inuti volymen med hörnen Corners och studsar mot insidan, se <see cref="VolumeInsideConstraint"/>. B är det första hörnet.</summary>
        VolumeInside,
        /// <summary>A hålls utanför volymen med hörnen Corners och studsar mot utsidan, se <see cref="VolumeOutsideConstraint"/>. B är det första hörnet.</summary>
        VolumeOutside,
        /// <summary>
        /// Rörelsen för en kropp: A är kroppens omslutande Verlet och B dess rot-Verlet. Constrainten håller rörelsefilen
        /// (Motion), vilken Verlet varje led är (Joints), skalan, styrkan på dragningen och dämpningen. SceneBuilder bygger
        /// den som en SceneOnlyConstraint, som inte gör något; i testerna blir den en MotionConstraint.
        /// </summary>
        Motion
    }
}

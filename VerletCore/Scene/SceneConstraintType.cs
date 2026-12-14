using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>De tre sorternas constraints mellan två Verlets.</summary>
    public enum SceneConstraintType
    {
        /// <summary>Fast avstånd mellan mittpunkterna.</summary>
        Distance,
        /// <summary>A ska ligga helt inuti B.</summary>
        Inside,
        /// <summary>A och B får inte överlappa.</summary>
        Outside,
        /// <summary>Vinkeln vid ledpunkten Joint, mellan riktningarna mot A och B, hålls mellan MinAngle och MaxAngle.</summary>
        Angle
    }
}

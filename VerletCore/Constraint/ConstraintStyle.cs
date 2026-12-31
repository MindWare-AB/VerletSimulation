using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>Färgerna som constraints ritas med, en per typ, i både editorn och simuleringen. De står i <see cref="ColorScheme"/>.</summary>
    public static class ConstraintStyle
    {
        public static Color ColorOf(SceneConstraintType type) => ColorScheme.ColorOf(type);

        public static SceneConstraintType TypeOf(Constraint constraint) => constraint switch
        {
            DistanceConstraint => SceneConstraintType.Distance,
            InsideConstraint => SceneConstraintType.Inside,
            AngleConstraint => SceneConstraintType.Angle,
            SurfaceConstraint => SceneConstraintType.Surface,
            VolumeInsideConstraint => SceneConstraintType.VolumeInside,
            VolumeOutsideConstraint => SceneConstraintType.VolumeOutside,
            SceneOnlyConstraint => SceneConstraintType.Motion,
            _ => SceneConstraintType.Outside
        };
    }
}

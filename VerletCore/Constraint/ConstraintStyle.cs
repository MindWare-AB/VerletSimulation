using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>Färgerna som constraints ritas med, en per typ, i både editorn och simuleringen.</summary>
    public static class ConstraintStyle
    {
        public static Color ColorOf(SceneConstraintType type) => type switch
        {
            SceneConstraintType.Distance => Color.FromArgb(235, 70, 70),   // röd
            SceneConstraintType.Inside => Color.FromArgb(80, 220, 120),    // grön
            SceneConstraintType.Angle => Color.FromArgb(200, 110, 255),    // lila
            SceneConstraintType.Motion => Color.FromArgb(60, 200, 230),    // turkos
            _ => Color.FromArgb(255, 170, 40)                              // orange
        };

        public static SceneConstraintType TypeOf(Constraint constraint) => constraint switch
        {
            DistanceConstraint => SceneConstraintType.Distance,
            InsideConstraint => SceneConstraintType.Inside,
            AngleConstraint => SceneConstraintType.Angle,
            SceneOnlyConstraint => SceneConstraintType.Motion,
            _ => SceneConstraintType.Outside
        };
    }
}

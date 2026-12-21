using System.Drawing;

namespace VerletCore
{
    /// <summary>
    /// Alla färger som Verlets och constraints ritas med, på ett enda ställe: exakta, rena färger, helt ogenomskinliga,
    /// utan blandning eller nyanser. VerletEditor ritar bara med dem, utan kantutjämning, och simuleringens vy tar
    /// constraint-färgerna härifrån via <see cref="ConstraintStyle"/>. Ändra en färg här, inte där den används.
    /// </summary>
    public static class ColorScheme
    {
        /// <summary>Ringen runt en Verlet: blå.</summary>
        public static readonly Color Verlet = Color.FromArgb(0, 0, 255);

        /// <summary>Fyllningen i en Verlet som inte är fäst (Pinned false): ljusare blå. En fäst Verlet fylls inte.</summary>
        public static readonly Color VerletFill = Color.FromArgb(120, 160, 255);

        /// <summary>Det som är markerat, en Verlet eller en constraint, så länge det är markerat: gul.</summary>
        public static readonly Color Selected = Color.FromArgb(255, 255, 0);

        /// <summary>Fast avstånd (fixed, SceneConstraintType.Distance): röd.</summary>
        public static readonly Color Distance = Color.FromArgb(255, 0, 0);

        /// <summary>Utanför (outside): grön.</summary>
        public static readonly Color Outside = Color.FromArgb(0, 255, 0);

        /// <summary>Inuti (inside): magenta.</summary>
        public static readonly Color Inside = Color.FromArgb(255, 0, 255);

        /// <summary>Vinkel (angle), ritad som en båge vid leden mellan de två grannarna: cyan.</summary>
        public static readonly Color Angle = Color.FromArgb(0, 255, 255);

        /// <summary>Rörelsen (MotionConstraint): vit, så att den inte förväxlas med någon av de andra.</summary>
        public static readonly Color Motion = Color.FromArgb(255, 255, 255);

        /// <summary>Hastighetspilen från mitten av en Verlet med inre Verlets, och dess text med x, y och z: svart.</summary>
        public static readonly Color Velocity = Color.FromArgb(0, 0, 0);

        /// <summary>Axlarna x, y och z i editorns hörn: röd, grön och blå.</summary>
        public static readonly Color AxisX = Color.FromArgb(255, 0, 0), AxisY = Color.FromArgb(0, 255, 0), AxisZ = Color.FromArgb(0, 0, 255);

        /// <summary>Bakgrunden i editorns vy: mellangrå, så att den blå färgen syns tydligt utan att de ljusa färgerna försvinner.</summary>
        public static readonly Color Background = Color.FromArgb(140, 140, 140);

        /// <summary>Färgen för en typ av constraint.</summary>
        public static Color ColorOf(SceneConstraintType type) => type switch
        {
            SceneConstraintType.Distance => Distance,
            SceneConstraintType.Outside => Outside,
            SceneConstraintType.Inside => Inside,
            SceneConstraintType.Angle => Angle,
            SceneConstraintType.Motion => Motion,
            _ => Distance
        };
    }
}

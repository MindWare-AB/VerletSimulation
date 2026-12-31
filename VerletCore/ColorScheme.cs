using System.Drawing;

namespace VerletCore
{
    /// <summary>
    /// Alla färger som Verlets och constraints ritas med, på ett enda ställe: exakta, rena färger, helt ogenomskinliga,
    /// utan blandning eller nyanser, utom ringen runt en Verlet, som får en nyans av blått efter djupet. VerletEditor ritar bara med dem, utan kantutjämning, och simuleringens vy tar
    /// constraint-färgerna härifrån via <see cref="ConstraintStyle"/>. Ändra en färg här, inte där den används.
    /// </summary>
    public static class ColorScheme
    {
        /// <summary>Ringen runt en Verlet: blå, på samma djup som origo, se <see cref="VerletAt"/>.</summary>
        public static readonly Color Verlet = Color.FromArgb(0, 0, 255);

        /// <summary>Ringen runt en Verlet långt framför origo, mot betraktaren, mörkblå, och långt bakom, ljusblå.</summary>
        public static readonly Color VerletNear = Color.FromArgb(0, 0, 80), VerletFar = Color.FromArgb(70, 130, 255);

        /// <summary>
        /// Ringens nyans för ett djup från -1, längst bort, till 1, närmast betraktaren: från <see cref="VerletFar"/> via
        /// <see cref="Verlet"/> i mitten till <see cref="VerletNear"/>.
        /// </summary>
        public static Color VerletAt(float depth)
        {
            depth = float.IsFinite(depth) ? Math.Clamp(depth, -1f, 1f) : 0f;
            var to = depth < 0f ? VerletFar : VerletNear;
            float t = MathF.Abs(depth);
            int Mix(int a, int b) => (int)MathF.Round(a + (b - a) * t);
            return Color.FromArgb(Mix(Verlet.R, to.R), Mix(Verlet.G, to.G), Mix(Verlet.B, to.B));
        }

        /// <summary>Fyllningen i en Verlet som inte är fäst (Pinned false) eller som är tom: ljusare blå. En fäst Verlet med något inuti fylls inte.</summary>
        public static readonly Color VerletFill = Color.FromArgb(120, 160, 255);

        /// <summary>Det som är markerat, en Verlet eller en constraint, så länge det är markerat: gul.</summary>
        public static readonly Color Selected = Color.FromArgb(255, 255, 0);

        /// <summary>Fast avstånd (fixed, SceneConstraintType.Distance): röd.</summary>
        public static readonly Color Distance = Color.FromArgb(255, 0, 0);

        /// <summary>Utanför (outside): magenta.</summary>
        public static readonly Color Outside = Color.FromArgb(255, 0, 255);

        /// <summary>Inuti (inside): grön.</summary>
        public static readonly Color Inside = Color.FromArgb(0, 255, 0);

        /// <summary>Vinkel (angle), ritad som en båge vid leden mellan de två grannarna: cyan.</summary>
        public static readonly Color Angle = Color.FromArgb(0, 255, 255);

        /// <summary>Yta (surface), strecket från en Verlet till den närmaste punkten på ytan den stannar mot: orange.</summary>
        public static readonly Color Surface = Color.FromArgb(255, 165, 0);

        /// <summary>Inuti en volym (volume inside), strecket från en Verlet till den närmaste punkten på volymen: mörkgrön, som en mörkare Inside.</summary>
        public static readonly Color VolumeInside = Color.FromArgb(0, 130, 60);

        /// <summary>Utanför en volym (volume outside), strecket från en Verlet till den närmaste punkten på volymen: lila, som en mörkare Outside.</summary>
        public static readonly Color VolumeOutside = Color.FromArgb(150, 0, 200);

        /// <summary>Rörelsen (MotionConstraint): vit, så att den inte förväxlas med någon av de andra.</summary>
        public static readonly Color Motion = Color.FromArgb(255, 255, 255);

        /// <summary>En yta utan textur i 3D, och dess kanter i 2D: ljusblå, ljusare än fyllningen i en Verlet. Gult är bara det som är markerat.</summary>
        public static readonly Color SurfaceFigure = Color.FromArgb(175, 225, 255);

        /// <summary>En volym utan textur i 3D, och dess kanter i 2D: ljusgrön, blekare än strecket för <see cref="Inside"/>.</summary>
        public static readonly Color VolumeFigure = Color.FromArgb(160, 255, 160);

        /// <summary>Färgen på en yta eller volym, eller <see cref="Selected"/> när den är markerad.</summary>
        public static Color ColorOf(SceneFigure figure, bool selected = false) => selected ? Selected : figure.IsVolume ? VolumeFigure : SurfaceFigure;

        /// <summary>
        /// Fyllningen i en yta eller volym i 2D: kanternas färg, halvgenomskinlig så att det bakom syns, eller <see cref="Selected"/> när den är
        /// markerad, tätare så att den är gul också ovanpå en blå Verlet.
        /// </summary>
        public static Color FillOf(SceneFigure figure, bool selected = false) => Color.FromArgb(selected ? 200 : 110, ColorOf(figure, selected));

        /// <summary>Hastighetspilen från mitten av en Verlet med inre Verlets, och dess text med x, y och z: svart.</summary>
        public static readonly Color Velocity = Color.FromArgb(0, 0, 0);

        /// <summary>Axlarna x, y och z i editorns hörn: röd, grön och blå.</summary>
        public static readonly Color AxisX = Color.FromArgb(255, 0, 0), AxisY = Color.FromArgb(0, 255, 0), AxisZ = Color.FromArgb(0, 0, 255);

        /// <summary>Bakgrunden i editorns vy: mellangrå, så att den blå färgen syns tydligt utan att de ljusa färgerna försvinner.</summary>
        public static readonly Color Background = Color.FromArgb(140, 140, 140);

        /// <summary>Rutnätet i View > Show Grid 2D, lite mörkare än bakgrunden, och linjerna genom origo, ännu mörkare.</summary>
        public static readonly Color PlaneGrid = Color.FromArgb(108, 108, 108), PlaneGridAxis = Color.FromArgb(75, 75, 75);

        /// <summary>Insidan av en skål i View > Show 3D: ljusgrå, innan ljuset och rutnätet.</summary>
        public static readonly Color Bowl3D = Color.FromArgb(205, 208, 215);

        /// <summary>Färgen för en typ av constraint.</summary>
        public static Color ColorOf(SceneConstraintType type) => type switch
        {
            SceneConstraintType.Distance => Distance,
            SceneConstraintType.Outside => Outside,
            SceneConstraintType.Inside => Inside,
            SceneConstraintType.Angle => Angle,
            SceneConstraintType.Surface => Surface,
            SceneConstraintType.VolumeInside => VolumeInside,
            SceneConstraintType.VolumeOutside => VolumeOutside,
            SceneConstraintType.Motion => Motion,
            _ => Distance
        };
    }
}

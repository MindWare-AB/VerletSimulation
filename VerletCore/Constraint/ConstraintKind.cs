using System.Drawing;

namespace VerletCore
{
    /// <summary>
    /// Det som skiljer sorternas constraints åt i texter och bilder, i en enda tabell för båda programmen. En ny sort får en rad här, en rad i
    /// editorns menytabell (EditorForm.MenuRows) och en rad i <see cref="SceneBuilder"/>, som bygger den.
    /// </summary>
    /// <param name="Type">Sorten i scenen.</param>
    /// <param name="Heading">Namnet i menyerna och överst i egenskapsfönstret.</param>
    /// <param name="Name">Det svenska namnet i statusraden och i meddelanden.</param>
    /// <param name="Color">Färgen på strecket, ur <see cref="ColorScheme"/>.</param>
    /// <param name="Corners">Hur många hörn den har: 3 mot en yta, 4 mot en volym och annars 0.</param>
    public sealed record ConstraintKind(SceneConstraintType Type, string Heading, string Name, Color Color, int Corners = 0)
    {
        private static readonly Dictionary<SceneConstraintType, ConstraintKind> All = new ConstraintKind[]
        {
            new(SceneConstraintType.Distance, "Distance", "fast avstånd", ColorScheme.Distance),
            new(SceneConstraintType.Inside, "Inside", "inuti", ColorScheme.Inside),
            new(SceneConstraintType.Outside, "Outside", "utanför", ColorScheme.Outside),
            new(SceneConstraintType.Angle, "Angle", "vinkel", ColorScheme.Angle),
            new(SceneConstraintType.Surface, "Constraint Surface", "yta", ColorScheme.Surface, SceneFigure.SurfaceCorners),
            new(SceneConstraintType.VolumeInside, "Volume Inside", "inuti en volym", ColorScheme.VolumeInside, SceneFigure.VolumeCorners),
            new(SceneConstraintType.VolumeOutside, "Volume Outside", "utanför en volym", ColorScheme.VolumeOutside, SceneFigure.VolumeCorners),
            new(SceneConstraintType.Motion, "Motion", "rörelse", ColorScheme.Motion)
        }.ToDictionary(k => k.Type);

        /// <summary>Raden för en sort.</summary>
        public static ConstraintKind Of(SceneConstraintType type) => All[type];
    }
}

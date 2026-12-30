using System.Numerics;

namespace VerletEditor
{
    internal sealed partial class SceneRenderer
    {
        /// <summary>
        /// Linjerna i View > Show Grid 2D, se <see cref="PlaneGrid"/>: xy-planet med z = 0 i From Side och xz-planet med y = 0 i From Top.
        /// </summary>
        internal IReadOnlyList<BackdropLine> PlaneGridLines() =>
            _owner.ShowPlaneGrid ? PlaneGrid.LinesOf(new EditorScene3D(_owner), _owner.View == EditorView.Top ? Vector3.UnitZ : Vector3.UnitY, _owner.Turn.Plane) : [];

        /// <summary>Ritar rutnätet i 2D, bakom allt annat. I 3D ritar Scene3DRenderer samma linjer på bakgrunden.</summary>
        private void DrawPlaneGrid(Graphics g)
        {
            float width = MathF.Max(1f, MathF.Round(_owner.DeviceDpi / 96f));
            using var line = new Pen(ColorScheme.PlaneGrid, width);
            using var axis = new Pen(ColorScheme.PlaneGridAxis, width);
            foreach (var l in PlaneGridLines().OrderBy(l => l.IsAxis)) g.DrawLine(l.IsAxis ? axis : line, l.A, l.B);
        }
    }
}

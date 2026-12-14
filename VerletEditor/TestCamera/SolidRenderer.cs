using System.Numerics;
using VerletSimulation;

namespace VerletEditor
{
    public sealed partial class TestCamera
    {
        /// <summary>Ritar statusraden med en enda fast bakgrundsfärg, utan toning och utan kantlinje.</summary>
        private sealed class SolidRenderer : ToolStripProfessionalRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                using var brush = new SolidBrush(e.ToolStrip.BackColor);
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
        }
    }
}

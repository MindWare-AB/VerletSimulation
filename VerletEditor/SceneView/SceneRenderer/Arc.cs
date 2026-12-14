using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    internal sealed partial class SceneRenderer
    {
        /// <summary>Var en vinkel ritas i vyn: en båge kring ledpunkten, i grader medurs som Graphics.DrawArc.</summary>
        internal readonly record struct Arc(PointF Center, float Radius, float Start, float Sweep);
    }
}

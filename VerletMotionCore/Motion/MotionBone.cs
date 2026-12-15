using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletMotionCore
{
    /// <summary>Ett ben: riktning och längd från föräldern i grundställningen, egna axlar och frihetsgrader.</summary>
    public sealed class MotionBone
    {
        public string Name { get; set; } = "";
        public string Parent { get; set; } = "";
        public double[] Direction { get; set; } = [0, 0, 0];
        public double Length { get; set; }
        public double[] Axis { get; set; } = [0, 0, 0];
        public string AxisOrder { get; set; } = "XYZ";
        public List<string> Dof { get; set; } = [];

        /// <summary>Lägsta och högsta vinkel i grader för varje frihetsgrad, i samma ordning som <see cref="Dof"/>; tom om filen saknar limits.</summary>
        public List<double[]> Limits { get; set; } = [];
    }
}

using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletMotionCore
{
    /// <summary>En led i skelettet och den Verlet som är leden i scenen.</summary>
    public sealed class MotionJoint
    {
        /// <summary>"root", eller namnet på benet som leden är slutet av.</summary>
        public string Name { get; set; } = "";
        public int Verlet { get; set; }
    }
}

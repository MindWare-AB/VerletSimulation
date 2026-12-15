using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletMotionCore
{
    /// <summary>Ett ben i en bildruta och dess frihetsgrader, t.ex. "rx", "rz" eller för roten "TX" … "RZ".</summary>
    public sealed class MotionChannel
    {
        public string Bone { get; set; } = "";
        public List<string> Dof { get; set; } = [];
    }
}

using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    public partial class Scene
    {
        private class LegacyItem
        {
            public int Id { get; set; }
            public float X { get; set; }
            public float Y { get; set; }
            public float Z { get; set; }
            public float? Radius { get; set; }
            public float Mass { get; set; } = 3f;
            public Color? Color { get; set; }
        }
    }
}

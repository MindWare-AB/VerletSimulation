using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    public partial class Scene
    {
        private class VersionOnly
        {
            public int Version { get; set; }
        }
    }
}

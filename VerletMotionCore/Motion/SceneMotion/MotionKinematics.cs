using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletMotionCore
{
    /// <summary>Ledernas positioner i en bildruta av en SceneMotion.</summary>
    internal sealed class MotionKinematics
    {
        private readonly SceneMotion _owner;

        internal MotionKinematics(SceneMotion owner) => _owner = owner;

        // ---- Leder ----

        /// <summary>
        /// Ledernas positioner i filens enheter i en bildruta: roten och slutet av varje ben. Varje ben vrids
        /// i förhållande till sitt föräldraben: först in i benets egna axlar (axis), sedan bildrutans vinklar,
        /// och sedan tillbaka, som i ASF/AMC-formatet.
        /// </summary>
        public Dictionary<string, Vector3> JointPositions(int frameIndex)
        {
            var values = new Dictionary<string, double[]>();
            var frame = _owner.Frames[frameIndex];
            int at = 0;
            foreach (var channel in _owner.Channels)
            {
                values[channel.Bone] = frame[at..(at + channel.Dof.Count)];
                at += channel.Dof.Count;
            }

            var root = values.GetValueOrDefault(SceneMotion.RootName) ?? new double[_owner.Skeleton.RootOrder.Count];
            double Root(string dof) { int i = _owner.Skeleton.RootOrder.IndexOf(dof); return i >= 0 && i < root.Length ? root[i] : 0; }
            var rootPosition = new Vec(_owner.Skeleton.RootPosition[0] + Root("TX"), _owner.Skeleton.RootPosition[1] + Root("TY"), _owner.Skeleton.RootPosition[2] + Root("TZ"));
            var rootAxis = Mat.Euler(_owner.Skeleton.RootOrientation, _owner.Skeleton.RootAxis);
            var rootMatrix = rootAxis * Mat.Euler([Root("RX"), Root("RY"), Root("RZ")], "XYZ") * rootAxis.Transposed;

            var positions = new Dictionary<string, Vec> { [SceneMotion.RootName] = rootPosition };
            var matrices = new Dictionary<string, Mat> { [SceneMotion.RootName] = rootMatrix };
            var queue = new Queue<string>([SceneMotion.RootName]);
            while (queue.Count > 0)
            {
                var parent = queue.Dequeue();
                foreach (var bone in _owner.Skeleton.Bones.Where(b => b.Parent == parent))
                {
                    var axis = Mat.Euler(bone.Axis, bone.AxisOrder);
                    double[] rotation = [0, 0, 0];
                    if (values.TryGetValue(bone.Name, out var v))
                        for (int i = 0; i < bone.Dof.Count && i < v.Length; i++)
                            switch (bone.Dof[i])
                            {
                                case "rx": rotation[0] = v[i]; break;
                                case "ry": rotation[1] = v[i]; break;
                                case "rz": rotation[2] = v[i]; break;
                            }
                    var matrix = matrices[parent] * axis * Mat.Euler(rotation, "XYZ") * axis.Transposed;
                    matrices[bone.Name] = matrix;
                    positions[bone.Name] = positions[parent] + matrix * new Vec(bone.Direction[0], bone.Direction[1], bone.Direction[2]) * bone.Length;
                    queue.Enqueue(bone.Name);
                }
            }
            // Vridningen runt Y-axeln och planet z = 0, se SceneMotion.Heading och Planar: (x, z) vrids så att
            // riktningen (cos h, sin h) hamnar på +x.
            double cos = Math.Cos(_owner.Heading), sin = Math.Sin(_owner.Heading);
            bool planar = _owner.Planar;
            return positions.ToDictionary(kv => kv.Key, kv =>
            {
                var p = kv.Value;
                double x = p.X * cos + p.Z * sin, z = -p.X * sin + p.Z * cos;
                return new Vector3((float)x, (float)p.Y, planar ? 0f : (float)z);
            });
        }
    }
}

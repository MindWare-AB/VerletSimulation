using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletMotionCore
{
    /// <summary>Skelettet ur en asf-fil: roten och alla ben, var och ett med sin förälder.</summary>
    public sealed class MotionSkeleton
    {
        /// <summary>Längdenheten i filen; i CMU-databasen 0,45, där längderna är i tum delat med 0,45.</summary>
        public double LengthUnit { get; set; } = 1;
        public List<string> RootOrder { get; set; } = ["TX", "TY", "TZ", "RX", "RY", "RZ"];
        public string RootAxis { get; set; } = "XYZ";
        public double[] RootPosition { get; set; } = [0, 0, 0];
        public double[] RootOrientation { get; set; } = [0, 0, 0];
        public List<MotionBone> Bones { get; set; } = [];

        public MotionBone? Bone(string name) => Bones.FirstOrDefault(b => b.Name == name);

        public static MotionSkeleton Parse(string text)
        {
            var skeleton = new MotionSkeleton();
            string section = "";
            MotionBone? bone = null;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (line[0] == ':')
                {
                    section = parts[0];
                    continue;
                }
                double N(int i) => SceneMotion.Number(parts[i]);
                switch (section)
                {
                    case ":units":
                        if (parts[0] == "length" && parts.Length > 1) skeleton.LengthUnit = N(1);
                        break;
                    case ":root":
                        switch (parts[0])
                        {
                            case "order": skeleton.RootOrder = [.. parts.Skip(1).Select(p => p.ToUpperInvariant())]; break;
                            case "axis": skeleton.RootAxis = parts[1]; break;
                            case "position": skeleton.RootPosition = [N(1), N(2), N(3)]; break;
                            case "orientation": skeleton.RootOrientation = [N(1), N(2), N(3)]; break;
                        }
                        break;
                    case ":bonedata":
                        switch (parts[0])
                        {
                            case "begin": bone = new MotionBone(); break;
                            case "end": if (bone != null) skeleton.Bones.Add(bone); bone = null; break;
                            case "name": if (bone != null) bone.Name = parts[1]; break;
                            case "direction": if (bone != null) bone.Direction = [N(1), N(2), N(3)]; break;
                            case "length": if (bone != null) bone.Length = N(1); break;
                            case "axis":
                                if (bone != null) { bone.Axis = [N(1), N(2), N(3)]; bone.AxisOrder = parts.Length > 4 ? parts[4] : "XYZ"; }
                                break;
                            case "dof": if (bone != null) bone.Dof = [.. parts.Skip(1).Select(p => p.ToLowerInvariant())]; break;
                            // limits (lägsta högsta), ett par per frihetsgrad, i samma ordning som dof; paren efter
                            // det första står på egna rader.
                            case "limits":
                                if (bone != null) bone.Limits.Add(Limit(parts.Skip(1)));
                                break;
                            default:
                                if (bone != null && parts[0].StartsWith('(')) bone.Limits.Add(Limit(parts));
                                break;
                        }
                        break;
                    case ":hierarchy":
                        if (parts[0] is "begin" or "end") break;
                        foreach (var child in parts.Skip(1))
                            if (skeleton.Bone(child) is { } b) b.Parent = parts[0];
                        break;
                }
            }
            if (skeleton.Bones.Count == 0) throw new InvalidDataException("Skelettfilen innehåller inga ben.");
            var badLimits = skeleton.Bones.FirstOrDefault(b => b.Limits.Count > 0 && b.Limits.Count != b.Dof.Count);
            if (badLimits != null)
                throw new InvalidDataException($"Benet {badLimits.Name} har {badLimits.Limits.Count} gränser (limits) men {badLimits.Dof.Count} frihetsgrader.");
            var orphan = skeleton.Bones.FirstOrDefault(b => b.Parent.Length == 0);
            if (orphan != null) throw new InvalidDataException($"Benet {orphan.Name} saknas i skelettets hierarki.");
            return skeleton;

            static double[] Limit(IEnumerable<string> tokens)
            {
                var numbers = string.Join(" ", tokens).Replace("(", " ").Replace(")", " ")
                    .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(SceneMotion.Number).ToArray();
                if (numbers.Length != 2) throw new InvalidDataException("En gräns (limits) i skelettfilen ska ha ett lägsta och ett högsta värde.");
                return [Math.Min(numbers[0], numbers[1]), Math.Max(numbers[0], numbers[1])];
            }
        }
    }
}

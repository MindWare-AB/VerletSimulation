using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletMotionCore
{
    /// <summary>Läser in en rörelse till SceneMotion: skelettet (asf) och bildrutorna (amc).</summary>
    internal sealed class MotionReader
    {
        private readonly SceneMotion _owner;

        internal MotionReader(SceneMotion owner) => _owner = owner;

        // ---- Inläsning ----

        /// <summary>Läser ett skelett (asf) och en rörelse (amc).</summary>
        public static SceneMotion Load(string asfPath, string amcPath)
        {
            var skeleton = MotionSkeleton.Parse(File.ReadAllText(asfPath));
            var motion = new SceneMotion
            {
                Source = "CMU Graphics Lab Motion Capture Database, mocap.cs.cmu.edu",
                SkeletonFile = Path.GetFileName(asfPath),
                MotionFile = Path.GetFileName(amcPath),
                Skeleton = skeleton
            };
            motion.Reader.ParseFrames(File.ReadAllLines(amcPath));
            if (motion.Frames.Count == 0) throw new InvalidDataException($"{Path.GetFileName(amcPath)} innehåller inga bildrutor.");
            return motion;
        }

        /// <summary>
        /// Läser bara skelettet (asf), i dess viloställning: en enda bildruta utan värden, så att roten står i
        /// skelettfilens utgångsläge och alla vinklar är noll.
        /// </summary>
        public static SceneMotion LoadRestPose(string asfPath) => new()
        {
            SkeletonFile = Path.GetFileName(asfPath),
            Skeleton = MotionSkeleton.Parse(File.ReadAllText(asfPath)),
            Frames = [[]]
        };

        private void ParseFrames(string[] lines)
        {
            var dofCount = _owner.Skeleton.Bones.ToDictionary(b => b.Name, b => b.Dof.Count);
            dofCount[SceneMotion.RootName] = _owner.Skeleton.RootOrder.Count;

            Dictionary<string, double[]>? frame = null;
            var frames = new List<Dictionary<string, double[]>>();
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ':') continue;
                var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 1 && int.TryParse(parts[0], out int number))
                {
                    if (frames.Count == 0) _owner.FirstFrameNumber = number;
                    frame = [];
                    frames.Add(frame);
                    continue;
                }
                if (frame == null) throw new InvalidDataException("Rörelsefilen har värden före första bildrutan.");
                string bone = parts[0];
                if (!dofCount.TryGetValue(bone, out int count))
                    throw new InvalidDataException($"Rörelsefilen har benet {bone}, som inte finns i skelettet.");
                if (parts.Length - 1 != count)
                    throw new InvalidDataException($"Benet {bone} ska ha {count} värden men har {parts.Length - 1}.");
                frame[bone] = parts.Skip(1).Select(Number).ToArray();
            }
            if (frames.Count == 0) return;

            // Kanalerna i den ordning benen står i första bildrutan.
            _owner.Channels = frames[0].Keys
                .Select(b => new MotionChannel { Bone = b, Dof = b == SceneMotion.RootName ? [.. _owner.Skeleton.RootOrder] : [.. _owner.Skeleton.Bone(b)!.Dof] })
                .ToList();
            _owner.Frames = frames.Select(f => _owner.Channels.SelectMany(c => f.TryGetValue(c.Bone, out var v) ? v : new double[c.Dof.Count]).ToArray()).ToList();
        }

        internal static double Number(string s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}

using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletMotionCore
{
    /// <summary>Sparar en SceneMotion i en scenfil och läser den därifrån, i fältet "motion".</summary>
    internal static class MotionSceneFile
    {
        // ---- Spara i och läsa från scenfilen ----

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };

        /// <summary>
        /// Lägger till rörelsen i en scenfil som just har sparats, i fältet "motion". Bildrutorna skrivs
        /// en per rad. VerletSimulation och VerletCore läser inte fältet utan hoppar över det.
        /// </summary>
        public static void AppendTo(string scenePath, SceneMotion motion)
        {
            var text = File.ReadAllText(scenePath).TrimEnd();
            if (!text.EndsWith('}')) throw new InvalidDataException("Scenfilen slutar inte som väntat.");

            var frames = motion.Frames;
            motion.Frames = [];
            string json;
            try { json = JsonSerializer.Serialize(motion, JsonOptions); }
            finally { motion.Frames = frames; }

            var rows = new StringBuilder();
            for (int i = 0; i < frames.Count; i++)
            {
                rows.Append("    [").Append(string.Join(", ", frames[i].Select(v => v.ToString(CultureInfo.InvariantCulture)))).Append(']');
                rows.Append(i < frames.Count - 1 ? ",\n" : "\n");
            }
            json = json.Replace("\"frames\": []", "\"frames\": [\n" + rows + "  ]");
            json = string.Join("\n", json.Split('\n').Select((line, i) => i == 0 ? line : "  " + line));

            var scene = text[..^1].TrimEnd();
            File.WriteAllText(scenePath, $"{scene},\n  \"motion\": {json}\n}}\n");
        }

        /// <summary>Rörelsen i en scenfil, eller null om den inte har någon.</summary>
        public static SceneMotion? ReadFrom(string scenePath)
        {
            var node = JsonNode.Parse(File.ReadAllText(scenePath));
            return node?["motion"] is JsonObject motion ? motion.Deserialize<SceneMotion>(JsonOptions) : null;
        }
    }
}

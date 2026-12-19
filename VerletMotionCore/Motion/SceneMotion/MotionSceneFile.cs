using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletMotionCore
{
    /// <summary>Läser rörelsen i en scenfil: ur en rörelse-constraint, eller i en äldre fil ur fältet "motion".</summary>
    internal static class MotionSceneFile
    {
        // ---- Spara i och läsa från scenfilen ----

        internal static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };

        /// <summary>
        /// Rörelsen i en scenfil, eller null om den inte har någon: den första rörelse-constrainten i scenen, se
        /// MotionConstraints, eller, i en fil som sparades innan rörelsen blev en constraint, fältet "motion".
        /// </summary>
        public static SceneMotion? ReadFrom(string scenePath)
        {
            var text = File.ReadAllText(scenePath);
            var node = JsonNode.Parse(text);
            if (node?["motion"] is JsonObject motion) return motion.Deserialize<SceneMotion>(JsonOptions);
            if (node?["constraints"] is not JsonArray constraints || !constraints.Any(c => (string?)c?["type"] == "motion")) return null;
            var scene = Scene.FromJson(text);
            return MotionConstraints.In(scene).Select(MotionConstraints.MotionOf).FirstOrDefault(m => m != null);
        }
    }
}

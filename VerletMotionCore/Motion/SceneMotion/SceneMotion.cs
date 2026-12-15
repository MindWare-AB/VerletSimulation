using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletMotionCore
{
    /// <summary>
    /// Rörelsedata från en motion capture-inspelning i ASF/AMC-format, som i CMU Graphics Lab Motion
    /// Capture Database (mocap.cs.cmu.edu): ett skelett (asf) och en rörelse (amc), en rad per ben och
    /// bildruta. Sparas i scenfilen i fältet "motion", så att rörelsen kan spelas upp senare.
    ///
    /// Skelettet och alla bildrutor sparas, så att uppspelningen inte behöver de ursprungliga filerna:
    /// lederna beräknas för en bildruta med <see cref="JointPositions"/>, och <see cref="Joints"/> säger
    /// vilken Verlet varje led är. Positionen i scenen är filens position gånger <see cref="Scale"/> plus
    /// <see cref="Offset"/>.
    /// </summary>
    public sealed class SceneMotion
    {
        // ---- Delarna. De är internal och sparas därför inte i scenfilen. ----

        internal MotionReader Reader => _reader ??= new(this);
        private MotionReader? _reader;
        internal MotionKinematics Kinematics => _kinematics ??= new(this);
        private MotionKinematics? _kinematics;
        internal MotionAngleLimits AngleLimits => _angleLimits ??= new(this);
        private MotionAngleLimits? _angleLimits;

        // ---- Vidare till delarna ----

        /// <inheritdoc cref="MotionReader.Load"/>
        public static SceneMotion Load(string asfPath, string amcPath) => MotionReader.Load(asfPath, amcPath);

        /// <inheritdoc cref="MotionReader.LoadRestPose"/>
        public static SceneMotion LoadRestPose(string asfPath) => MotionReader.LoadRestPose(asfPath);

        internal static double Number(string s) => MotionReader.Number(s);

        /// <inheritdoc cref="MotionKinematics.JointPositions"/>
        public Dictionary<string, Vector3> JointPositions(int frameIndex) => Kinematics.JointPositions(frameIndex);

        /// <inheritdoc cref="MotionAngleLimits.JointAngles"/>
        public List<MotionAngle> JointAngles() => AngleLimits.JointAngles();

        /// <inheritdoc cref="MotionSceneFile.AppendTo"/>
        public static void AppendTo(string scenePath, SceneMotion motion) => MotionSceneFile.AppendTo(scenePath, motion);

        /// <inheritdoc cref="MotionSceneFile.ReadFrom"/>
        public static SceneMotion? ReadFrom(string scenePath) => MotionSceneFile.ReadFrom(scenePath);

        /// <summary>Namnet på leden i skelettets rot, t.ex. höften.</summary>
        public const string RootName = "root";

        /// <summary>Var rörelsen kommer ifrån.</summary>
        public string Source { get; set; } = "";

        public string SkeletonFile { get; set; } = "";

        public string MotionFile { get; set; } = "";

        /// <summary>Bildrutor per sekund. CMU-databasen spelades in med 120.</summary>
        public double FrameRate { get; set; } = 120;

        /// <summary>Meter i scenen per längdenhet i filen: 0,0254 / LengthUnit, om det ger en rimlig kroppslängd.</summary>
        public double Scale { get; set; }

        /// <summary>Förskjutning i meter som läggs till efter skalningen, så att skelettet står på y = 0 vid origo.</summary>
        public double[] Offset { get; set; } = [0, 0, 0];

        public MotionSkeleton Skeleton { get; set; } = new();

        /// <summary>Vilken Verlet varje led är: roten och slutet av varje ben.</summary>
        public List<MotionJoint> Joints { get; set; } = [];

        /// <summary>Värdena i varje bildruta, i den här ordningen: ett ben och dess frihetsgrader.</summary>
        public List<MotionChannel> Channels { get; set; } = [];

        /// <summary>Alla bildrutor; varje bildruta har värdena för alla kanaler efter varandra.</summary>
        public List<double[]> Frames { get; set; } = [];

        /// <summary>Numret i rörelsefilen för den första inlästa bildrutan, normalt 1. Sparas inte i scenfilen.</summary>
        [JsonIgnore]
        public int FirstFrameNumber { get; internal set; }
    }
}

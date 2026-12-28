using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletCore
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

        /// <summary>
        /// Vridning runt den lodräta axeln (Y), i radianer, som läggs på ledernas positioner i varje bildruta innan
        /// de skalas: positiv vrider z-axeln mot x-axeln. <see cref="AlignWalkWithX"/> väljer den så att kroppen går
        /// längs x-axeln. 0 i äldre scenfiler.
        /// </summary>
        public double Heading { get; set; }

        /// <summary>
        /// Om ledernas positioner läggs i planet z = 0 efter vridningen, så att kroppen och dragningen mot rörelsen
        /// hålls i 2D. True för kroppar som importerades före den 28 december 2026; därefter behåller de djupet.
        /// </summary>
        public bool Planar { get; set; }

        /// <summary>
        /// Vrider rörelsen runt Y-axeln, med <see cref="Heading"/>, så att rotens väg från första till sista
        /// bildrutan går åt +x, åt höger i editorns 2D-vy. Djupet behålls, om inte <paramref name="planar"/> lägger alla leder i
        /// planet z = 0 (<see cref="Planar"/>), som för gamla scenfiler. Står roten still i filen vrids inget. Görs före <see cref="MotionBody.FromMotion"/>.
        /// </summary>
        public void AlignWalkWithX(bool planar = false)
        {
            Heading = 0;
            Planar = false;
            _align = null;
            int last = Frames.Count - 1;
            if (last >= 1)
            {
                var a = JointPositions(0)[RootName];
                var b = JointPositions(last)[RootName];
                double dx = b.X - a.X, dz = b.Z - a.Z;
                if (Math.Sqrt(dx * dx + dz * dz) > 1e-6) Heading = Math.Atan2(dz, dx);
                _align = (last, a, b, JointPositions(0)[RootName], JointPositions(last)[RootName]);
            }
            Planar = planar;
        }

        // Rotens plats i första och sista bildrutan före och efter vridningen, i filens enheter; se AlignReport.
        private (int Last, Vector3 FirstBefore, Vector3 LastBefore, Vector3 FirstAfter, Vector3 LastAfter)? _align;

        /// <summary>
        /// Vad <see cref="AlignWalkWithX"/> gjorde: rotens x och z i första och sista bildrutan före och efter
        /// vridningen, och vridningen i grader. I meter när <see cref="Scale"/> är känd, annars i
        /// filens enheter. Tom innan den har körts. Sparas inte i scenfilen.
        /// </summary>
        [JsonIgnore]
        public string AlignReport
        {
            get
            {
                if (_align is not { } r) return Frames.Count == 1 ? "Rörelsen har bara en bildruta och vreds inte." : "";
                double unit = Scale > 0 ? Scale : 1;
                string Root(Vector3 a, Vector3 b) => string.Create(CultureInfo.InvariantCulture,
                    $"bildruta 0 x {a.X * unit:0.000} z {a.Z * unit:0.000}, bildruta {r.Last} x {b.X * unit:0.000} z {b.Z * unit:0.000}, förflyttning x {(b.X - a.X) * unit:0.000} z {(b.Z - a.Z) * unit:0.000}");
                return string.Create(CultureInfo.InvariantCulture,
                    $"Roten före vridningen: {Root(r.FirstBefore, r.LastBefore)}. Vriden {Heading * 180 / Math.PI:0.0}° runt Y-axeln. Roten efter vridningen: {Root(r.FirstAfter, r.LastAfter)}{(Scale > 0 ? " (meter)" : " (filens enheter)")}.");
            }
        }

        public MotionSkeleton Skeleton { get; set; } = new();

        /// <summary>Vilken Verlet varje led är: roten och slutet av varje ben.</summary>
        public List<MotionJoint> Joints { get; set; } = [];

        /// <summary>Värdena i varje bildruta, i den här ordningen: ett ben och dess frihetsgrader.</summary>
        public List<MotionChannel> Channels { get; set; } = [];

        /// <summary>Alla bildrutor; varje bildruta har värdena för alla kanaler efter varandra.</summary>
        public List<double[]> Frames { get; set; } = [];

        /// <summary>
        /// En kopia med en annan skala och andra leder, som delar skelettet, kanalerna och bildrutorna med den här; de
        /// ändras inte efter inläsningen. Används för en rörelse i scenen, se <see cref="MotionConstraints"/>.
        /// </summary>
        public SceneMotion CopyWith(double scale, List<MotionJoint> joints) => new()
        {
            Source = Source,
            SkeletonFile = SkeletonFile,
            MotionFile = MotionFile,
            FrameRate = FrameRate,
            Scale = scale,
            Offset = Offset,
            Heading = Heading,
            Planar = Planar,
            Skeleton = Skeleton,
            Joints = joints,
            Channels = Channels,
            Frames = Frames,
            FirstFrameNumber = FirstFrameNumber,
        };

        /// <summary>Numret i rörelsefilen för den första inlästa bildrutan, normalt 1. Sparas inte i scenfilen.</summary>
        [JsonIgnore]
        public int FirstFrameNumber { get; internal set; }
    }
}

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletEditor
{
    /// <summary>
    /// Gör <see cref="TestSnapshot"/> av testfönster, sparar dem i en scenfil, i fältet "tests", och läser dem därifrån.
    /// </summary>
    internal static class TestSnapshotFile
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            // En simulering som har exploderat kan ha NaN eller oändligt; det ska ändå gå att spara.
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        };

        private const double Degrees = 180.0 / Math.PI;

        /// <summary>
        /// Ett testfönsters tillstånd: rörelsen och var i den simuleringen är, kroppens leder, position och
        /// riktning, alla Verlets i simuleringen, skålen, kameran och inställningarna. Sökvägarna, scenen som
        /// testfönstret byggdes av och om det har startats fyller den som anropar i.
        /// </summary>
        public static TestSnapshot Create(VerletSimulation.Simulation simulation, MotionDrive drive, SceneMotion motion,
                                          VerletSimulation.Camera camera, Vector3 bowlCenter, float bowlRadius,
                                          float strength, bool lockRoot, bool running, bool stepping)
        {
            var joints = drive.Body.ToList();
            Vector3 Of(string name) => joints.FirstOrDefault(j => j.Name == name).Verlet?.Position ?? Vector3.Zero;

            // Framåt är vinkelrätt mot linjen från höger till vänster höft, i vågplanet.
            var across = Of("lhipjoint") - Of("rhipjoint");
            var forward = Vector3.Cross(new Vector3(across.X, 0f, across.Z), Vector3.UnitY);
            forward = forward.LengthSquared() > 1e-12f ? Vector3.Normalize(forward) : Vector3.UnitZ;

            bool rest = drive.FrameCount <= 1;
            return new TestSnapshot
            {
                SkeletonFile = motion.SkeletonFile,
                MotionFile = rest ? "" : motion.MotionFile,
                RestPose = rest,
                FrameRate = motion.FrameRate,
                FrameCount = drive.FrameCount,
                Scale = motion.Scale,
                Time = simulation.Time,
                LastSubStep = simulation.LastSubStep,
                PlayedFrames = drive.PlayedFrames,
                Frame = drive.FrameIndex + 1,
                FrameNumber = motion.FirstFrameNumber + drive.FrameIndex,
                Loop = drive.Loop + 1,
                TurnPerLoopDegrees = drive.TurnPerLoop * Degrees,
                RootPosition = A(drive.RootPosition),
                HeadingDegrees = Math.Atan2(forward.X, forward.Z) * Degrees,
                Forward = A(forward),
                Joints = [.. joints.Select(j => new TestSnapshotJoint
                {
                    Name = j.Name,
                    Position = A(j.Verlet.Position),
                    PreviousPosition = A(j.Verlet.PreviousPosition),
                    Heavy = j.Verlet.IsHeavy,
                })],
                Verlets = [.. simulation.Verlets.SelectMany(v => v.SelfAndDescendants()).Select(v => new TestSnapshotVerlet
                {
                    Position = A(v.Position),
                    PreviousPosition = A(v.PreviousPosition),
                    Velocity = A(v.Velocity),
                    Heavy = v.IsHeavy,
                })],
                BowlCenter = A(bowlCenter),
                BowlRadius = bowlRadius,
                Camera = new TestSnapshotCamera
                {
                    Target = A(camera.Target),
                    Eye = A(camera.Eye),
                    Yaw = camera.Yaw * Degrees,
                    Pitch = camera.Pitch * Degrees,
                    Distance = camera.Distance,
                    MinDistance = camera.MinDistance,
                    MaxDistance = camera.MaxDistance,
                    FieldOfViewDegrees = camera.FieldOfView * Degrees,
                },
                Gravity = A(simulation.Gravity),
                SubSteps = simulation.SubSteps,
                SolverIterations = simulation.SolverIterations,
                MotionStrength = strength,
                LockRoot = lockRoot,
                Running = running,
                Stepping = stepping,
            };
        }

        /// <summary>Ställer en kamera som i ett sparat testfönster.</summary>
        public static void Apply(TestSnapshotCamera saved, VerletSimulation.Camera camera)
        {
            if (saved.MaxDistance > 0f && saved.MinDistance <= saved.MaxDistance)
            {
                camera.MinDistance = saved.MinDistance;
                camera.MaxDistance = saved.MaxDistance;
            }
            if (saved.FieldOfViewDegrees > 0) camera.FieldOfView = (float)(saved.FieldOfViewDegrees / Degrees);
            camera.Target = V(saved.Target);
            camera.Yaw = (float)(saved.Yaw / Degrees);
            camera.Pitch = (float)(saved.Pitch / Degrees);
            camera.MinDistance = MathF.Min(camera.MinDistance, saved.Distance);
            camera.MaxDistance = MathF.Max(camera.MaxDistance, saved.Distance);
            camera.Distance = saved.Distance;
        }

        /// <summary>En vektor som tre tal, x, y och z.</summary>
        public static float[] A(Vector3 v) => [v.X, v.Y, v.Z];

        /// <summary>Tre tal, x, y och z, som en vektor; noll om det är färre.</summary>
        public static Vector3 V(float[]? a) => a is { Length: >= 3 } ? new(a[0], a[1], a[2]) : Vector3.Zero;

        /// <summary>
        /// Lägger till testfönstrens tillstånd i en scenfil som just har sparats, i fältet "tests". VerletSimulation
        /// och VerletCore läser inte fältet utan hoppar över det.
        /// </summary>
        public static void AppendTo(string scenePath, IReadOnlyList<TestSnapshot> tests)
        {
            if (tests.Count == 0) return;
            var text = File.ReadAllText(scenePath).TrimEnd();
            if (!text.EndsWith('}')) throw new InvalidDataException("Scenfilen slutar inte som väntat.");
            string json = JsonSerializer.Serialize(tests, JsonOptions);
            json = string.Join("\n", json.Split('\n').Select((line, i) => i == 0 ? line : "  " + line));
            var scene = text[..^1].TrimEnd();
            File.WriteAllText(scenePath, $"{scene},\n  \"tests\": {json}\n}}\n");
        }

        /// <summary>Testfönstren i en scenfil, i fältet "tests"; tom om den inte har några.</summary>
        public static List<TestSnapshot> ReadFrom(string scenePath)
        {
            var node = JsonNode.Parse(File.ReadAllText(scenePath));
            return node?["tests"] is JsonArray tests ? tests.Deserialize<List<TestSnapshot>>(JsonOptions) ?? [] : [];
        }
    }
}

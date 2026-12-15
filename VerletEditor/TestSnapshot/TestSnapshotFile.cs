using System.Numerics;
using System.Text.Json;

namespace VerletEditor
{
    /// <summary>Gör <see cref="TestSnapshot"/> av testfönster och sparar dem i en scenfil, i fältet "tests".</summary>
    internal static class TestSnapshotFile
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };

        /// <summary>
        /// Ett testfönsters tillstånd: rörelsen och var i den simuleringen är, kroppens leder, position och
        /// riktning, skålen och inställningarna.
        /// </summary>
        public static TestSnapshot Create(VerletSimulation.Simulation simulation, MotionDrive drive, SceneMotion motion,
                                          Vector3 bowlCenter, float bowlRadius, float strength, bool lockRoot,
                                          bool running, bool stepping)
        {
            var joints = drive.Body.ToList();
            Vector3 Of(string name) => joints.FirstOrDefault(j => j.Name == name).Verlet?.Position ?? Vector3.Zero;

            // Framåt är vinkelrätt mot linjen från höger till vänster höft, i vågplanet.
            var across = Of("lhipjoint") - Of("rhipjoint");
            var forward = Vector3.Cross(new Vector3(across.X, 0f, across.Z), Vector3.UnitY);
            forward = forward.LengthSquared() > 1e-12f ? Vector3.Normalize(forward) : Vector3.UnitZ;

            static float[] A(Vector3 v) => [v.X, v.Y, v.Z];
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
                PlayedFrames = drive.PlayedFrames,
                Frame = drive.FrameIndex + 1,
                FrameNumber = motion.FirstFrameNumber + drive.FrameIndex,
                Loop = drive.Loop + 1,
                TurnPerLoopDegrees = drive.TurnPerLoop * 180.0 / Math.PI,
                RootPosition = A(drive.RootPosition),
                HeadingDegrees = Math.Atan2(forward.X, forward.Z) * 180.0 / Math.PI,
                Forward = A(forward),
                Joints = [.. joints.Select(j => new TestSnapshotJoint
                {
                    Name = j.Name,
                    Position = A(j.Verlet.Position),
                    PreviousPosition = A(j.Verlet.PreviousPosition),
                    Heavy = j.Verlet.IsHeavy,
                })],
                BowlCenter = A(bowlCenter),
                BowlRadius = bowlRadius,
                Gravity = A(simulation.Gravity),
                SubSteps = simulation.SubSteps,
                SolverIterations = simulation.SolverIterations,
                MotionStrength = strength,
                LockRoot = lockRoot,
                Running = running,
                Stepping = stepping,
            };
        }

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
    }
}

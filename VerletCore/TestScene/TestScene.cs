using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Kroppar ur en rörelse: skelettet som Verlets och constraints, den omslutande Verleten runt det, och dragningen mot rörelsen i
    /// simuleringen. Används av båda programmen, så att en kropp byggs och rör sig likadant i dem.
    /// </summary>
    public static class TestScene
    {
        /// <summary>Hur långt isär, i meter, två omslutande Verlets minst är när en kropp ställs bredvid en annan.</summary>
        public const float BodyGap = 0.2f;

        /// <summary>
        /// Lägger en omslutande Verlet runt en inläst kropp: den minsta ringen som helt omsluter kroppens Verlets,
        /// med radierna medräknade, så att hela kroppen ligger inuti den. Den får massan <paramref name="mass"/>,
        /// kroppens Verlets pekar på den med Parent och har en constraint inuti mot den, och den markeras som
        /// omslutande (<see cref="SceneVerlet.Enclosing"/>), så att den i testfönstret kolliderar med andra
        /// omslutande Verlets och ritas som en ring. Den läggs sist i scenen.
        /// </summary>
        public static SceneVerlet AddEnclosing(Scene scene, IEnumerable<int> ids, float mass)
        {
            var inner = ids.Select(id => scene.Find(id)!).ToList();
            var (center, radius) = SceneRoot.Enclosing(inner);
            var enclosing = new SceneVerlet
            {
                Id = scene.NextId(),
                Position = center,
                Radius = radius,
                Mass = mass,
                Color = SceneRoot.CompositeColor,
                Enclosing = true
            };
            scene.Verlets.Add(enclosing);
            foreach (var verlet in inner)
            {
                verlet.Parent = enclosing.Id;
                scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Inside, A = verlet.Id, B = enclosing.Id });
            }
            return enclosing;
        }

        /// <summary>
        /// Lägger till ett skelett i <paramref name="scene"/>, utan omslutande Verlet. Varje led blir en Verlet, och
        /// varje ben och stag en constraint för fast avstånd med avståndet mellan lederna som det är nu. Varje vinkel
        /// blir en constraint för vinkeln vid leden. Returnerar vilken Verlet varje led blev, med ledens namn.
        /// </summary>
        public static Dictionary<string, int> AddSkeletonTo(Scene scene,
                                                            IReadOnlyList<(string name, Vector3 position, System.Drawing.Color color)> joints,
                                                            IReadOnlyList<(string a, string b)> bones,
                                                            IReadOnlyList<(string a, string b)> braces,
                                                            IReadOnlyList<MotionAngle> angles,
                                                            float radius, float mass)
        {
            var ids = new Dictionary<string, int>();
            foreach (var (name, position, color) in joints)
            {
                var verlet = new SceneVerlet { Id = scene.NextId(), Position = position, Radius = radius, Mass = mass, Color = color };
                scene.Verlets.Add(verlet);
                ids[name] = verlet.Id;
            }
            foreach (var (a, b) in bones.Concat(braces))
            {
                var va = scene.Find(ids[a])!;
                var vb = scene.Find(ids[b])!;
                scene.Constraints.Add(new SceneConstraint
                {
                    Type = SceneConstraintType.Distance,
                    A = va.Id,
                    B = vb.Id,
                    Distance = MathF.Max(0.001f, Vector3.Distance(va.Position, vb.Position))
                });
            }
            AddAnglesTo(scene, angles, ids);
            return ids;
        }

        /// <summary>
        /// En vinkel vid varje led som har två ben, med ledpunkten i mitten, som constraints i scenen. <paramref name="ids"/>
        /// säger vilken Verlet varje led i rörelsen är.
        /// </summary>
        public static void AddAnglesTo(Scene scene, IReadOnlyList<MotionAngle> angles, IReadOnlyDictionary<string, int> ids)
        {
            foreach (var angle in angles)
                scene.Constraints.Add(new SceneConstraint
                {
                    Type = SceneConstraintType.Angle,
                    A = ids[angle.A],
                    B = ids[angle.B],
                    Joint = ids[angle.Joint],
                    MinAngle = Math.Clamp((float)angle.Min, 0f, 180f),
                    MaxAngle = Math.Clamp((float)angle.Max, 0f, 180f),
                    Twist = angle.Twist is { } t
                        ? new SceneTwist { Min = (float)t.Min, Max = (float)t.Max, Axis = t.Axis, Origin = ids[t.Origin], Left = ids[t.Left], Right = ids[t.Right] }
                        : null
                });
        }

        /// <summary>
        /// Simuleringens Verlet för ett id i scenen, eller null. Simuleringens Verlets ligger i samma ordning som
        /// scenens, eftersom simuleringen byggs ur scenen med SceneBuilder.
        /// </summary>
        public static Verlet? Find(Simulation simulation, Scene scene, int id)
        {
            int index = scene.Verlets.FindIndex(v => v.Id == id);
            return index >= 0 && index < simulation.Verlets.Count ? simulation.Verlets[index] : null;
        }

        /// <summary>
        /// Lägger till en <see cref="MotionConstraint"/> i simuleringen, som drar varje led utom roten mot sin plats i
        /// rörelsens aktuella bildruta, räknat från roten. Den löses före alla andra constraints i varje varv, så att
        /// ben, stag, vinklar och kollisioner har sista ordet. Null om roten inte finns i simuleringen.
        /// </summary>
        public static MotionConstraint? DriveTowardsMotion(Simulation simulation, Scene scene, Dictionary<string, int> joints,
                                                      SceneMotion motion, float strength, bool free = false)
        {
            if (Find(simulation, scene, joints[SceneMotion.RootName]) is not { } root) return null;
            var driven = joints.Where(kv => kv.Key != SceneMotion.RootName)
                .Select(kv => (name: kv.Key, verlet: Find(simulation, scene, kv.Value)))
                .Where(j => j.verlet != null)
                .Select(j => (j.name, j.verlet!))
                .ToList();
            var drive = new MotionConstraint(simulation, motion, root, driven) { Strength = strength };
            drive.AlignAtStart(scene.Constraints.Where(c => c.Type == SceneConstraintType.Angle && c.Joint != null)
                .Select(c => (Find(simulation, scene, c.A), Find(simulation, scene, c.Joint!.Value), Find(simulation, scene, c.B)))
                .Where(c => c.Item1 != null && c.Item2 != null && c.Item3 != null).Select(c => (c.Item1!, c.Item2!, c.Item3!)));
            simulation.Constraints.Insert(0, drive);
            // En rörelse i 2D hålls i planet där kroppen står, med en constraint sist i varje varv; se KeepInPlane. En fri
            // kropp hålls inte: då kan kollisioner vrida den, och gången följer den, se MotionConstraint.FollowBody.
            drive.FollowBody = free;
            if (motion.Planar && !free) simulation.Constraints.Add(new KeepInPlane([.. drive.Body.Select(b => b.Verlet)], root.Position.Z));
            // Sist: tar bort hastigheten som ett hopp till ett nytt varv annars ger lederna; se MotionConstraint.SettleAfterJump.
            simulation.Constraints.Add(drive.CreateSettle());
            return drive;
        }

        /// <summary>
        /// Bygger varje rörelse i scenen (<see cref="SceneConstraintType.Motion"/>, se <see cref="MotionConstraints"/>) till
        /// en <see cref="MotionConstraint"/> i en simulering som har byggts ur scenen med SceneBuilder, med constraintens
        /// rörelse och skala; styrkan och dämpningen läses från constrainten i varje delsteg (MotionConstraint.Settings). En rörelse vars rot inte finns hoppas över, och leder som inte finns dras
        /// inte. Returnerar de som byggdes, var och en med rörelsen i scenen som den byggdes ur.
        /// </summary>
        public static List<(SceneConstraint Source, MotionConstraint Drive)> AddMotionConstraints(Simulation simulation, Scene scene)
        {
            var built = new List<(SceneConstraint, MotionConstraint)>();
            foreach (var constraint in MotionConstraints.In(scene).ToList())
            {
                if (MotionConstraints.MotionOf(constraint) is not { } motion || constraint.Joints is not { } joints
                    || !joints.TryGetValue(SceneMotion.RootName, out int root) || scene.Find(root) == null) continue;
                var present = joints.Where(kv => scene.Find(kv.Value) != null).ToDictionary(kv => kv.Key, kv => kv.Value);
                if (DriveTowardsMotion(simulation, scene, present, motion, MotionConstraints.StrengthOf(constraint), free: true) is not { } drive) continue;
                // Styrkan och dämpningen läses från rörelsen i scenen i varje delsteg, så att en ändring gäller direkt.
                drive.Settings = constraint;
                foreach (var angle in MotionConstraints.SteeringOf(scene, constraint))
                    if (Find(simulation, scene, angle.A) is { } a && Find(simulation, scene, angle.Joint ?? 0) is { } joint && Find(simulation, scene, angle.B) is { } b)
                        foreach (var c in simulation.Constraints.OfType<AngleConstraint>().Where(c => c.A == a && c.Joint == joint && c.B == b)) c.Steers = drive;
                built.Add((constraint, drive));
            }
            KeepObstaclesInPlane(simulation, scene, built);
            return built;
        }

        /// <summary>
        /// En vanlig, rörlig Verlet med en constraint utanför mot en kropp som hålls i sitt plan, se <see cref="KeepInPlane"/>,
        /// hålls också kvar på det djup, z, där den står. Annars rullade den undan på djupet när kroppen knuffade den, och
        /// från sidan såg det ut som att kroppen gick rakt igenom den. Den flyttas inte till kroppens djup, och gäller inte
        /// om den står så långt ifrån på djupet att de aldrig möts, eller om den har egna inre Verlets.
        /// </summary>
        private static void KeepObstaclesInPlane(Simulation simulation, Scene scene,
                                                 List<(SceneConstraint Source, MotionConstraint Drive)> built)
        {
            var kept = new HashSet<int>();
            foreach (var (source, drive) in built)
            {
                if (MotionConstraints.MotionOf(source) is not { Planar: true }) continue;
                var body = source.Joints!.Values.Append(source.A).ToHashSet();
                var joints = drive.Body.Select(b => b.Verlet).ToList();
                foreach (var c in scene.Constraints.Where(c => c.Type == SceneConstraintType.Outside && body.Contains(c.A) != body.Contains(c.B)))
                {
                    int id = body.Contains(c.A) ? c.B : c.A;
                    if (scene.Find(id) is not { Enclosing: false, Pinned: false } || scene.Verlets.Any(v => v.Parent == id)) continue;
                    if (Find(simulation, scene, id) is not { } verlet) continue;
                    // En led i en annan kropp hålls redan i den kroppens plan.
                    if (built.Any(b => b.Drive.Body.Any(j => ReferenceEquals(j.Verlet, verlet)))) continue;
                    float depth = MathF.Abs(verlet.Position.Z - joints[0].Position.Z);
                    if (depth < verlet.Radius + joints.Max(j => j.Radius) && kept.Add(id))
                        simulation.Constraints.Add(new KeepInPlane([verlet], verlet.Position.Z));
                }
            }
        }
    }
}

using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Scenen som en kropp ur en rörelse testas i: skålen, kroppen i sin omslutande Verlet på skålens botten,
    /// lyftet in i skålen när simuleringen startar och dragningen mot rörelsen. Används av testfönstren i
    /// VerletEditor och av VerletSimulation, så att kroppen byggs och rör sig likadant i båda.
    /// </summary>
    public static class TestScene
    {
        /// <summary>
        /// Radien på skålen: fem gånger gubben Human, som är 1,66 meter lång, så att han är en tiondel av skålens bredd och syns
        /// tydligt när hela skålen visas. Till och med version 4.14 var den 32 meter.
        /// </summary>
        public const float BowlRadius = 8.3f;

        /// <summary>Mitten på den skålen: rakt ovanför origo, så att botten ligger vid y = 0, där kroppen står.</summary>
        public static readonly Vector3 BowlCenter = new(0f, BowlRadius, 0f);

        /// <summary>Hur långt från skålen, i meter, den närmaste leden är när simuleringen startar.</summary>
        public const float BowlClearance = 0.001f;

        /// <summary>Hur långt isär, i meter, två omslutande Verlets minst är när en kropp ställs bredvid en annan.</summary>
        public const float BodyGap = 0.2f;

        /// <summary>
        /// Scenens skål: den största tunga Verlet som kroppen får plats i och som inte är en sammansatt
        /// Verlets ring, eller null.
        /// </summary>
        public static SceneVerlet? FindBowl(Scene scene, MotionBody body)
        {
            var rings = scene.Verlets.Where(v => v.Parent != null).Select(v => v.Parent!.Value).ToHashSet();
            return scene.Verlets
                .Where(v => v.Pinned && !rings.Contains(v.Id) && ShiftIntoBowl(body, v) != null)
                .MaxBy(v => v.Radius);
        }

        /// <summary>
        /// Lägger till en tung skål med radien <see cref="BowlRadius"/>, större bara om kroppen annars inte får plats.
        /// Verlets på översta nivån som redan ligger inuti den får en constraint inuti, så att de inte skjuts ut ur den
        /// eller faller igenom den. En sammansatt Verlet, till exempel en kropp i sin omslutande Verlet, räknas efter
        /// sina innersta Verlets, de som stöter i skålen i testfönstret: ringen runt en kropp som står på botten
        /// sticker ut under den, fast hela kroppen är inuti. Den ställs runt det som redan finns i scenen, så att det lägsta står
        /// vid botten; är scenen tom, eller får innehållet inte plats, ligger den vid <see cref="BowlCenter"/>.
        /// </summary>
        public static SceneVerlet AddBowl(Scene scene, MotionBody body)
        {
            float bodyRadius = SceneRoot.Enclosing(body.Joints.Select(j => (j.position, body.RadiusOf(j.name)))).radius;
            var bowl = new SceneVerlet
            {
                Id = scene.NextId(),
                Position = BowlCenter,
                Radius = MathF.Max(BowlRadius, bodyRadius * 1.2f),
                Pinned = true
            };
            // En liten marginal, så att en led som står precis på botten räknas som inuti.
            float reach = bowl.Radius + BowlClearance;
            var children = scene.Verlets.Where(v => v.Parent != null).ToLookup(v => v.Parent!.Value);
            IEnumerable<SceneVerlet> Leaves(SceneVerlet v) =>
                children[v.Id].Any() ? children[v.Id].SelectMany(Leaves) : [v];
            var contents = scene.Verlets.Where(v => v.Parent == null).SelectMany(Leaves).Where(v => !v.Pinned).ToList();
            if (contents.Count > 0)
            {
                var (middle, _) = SceneRoot.Enclosing(contents.Select(v => (v.Position, v.Radius)));
                // Så högt upp som skålens mitt högst kan ligga med varje Verlet inuti den.
                float height = contents.Min(v =>
                {
                    float free = bowl.Radius - v.Radius, dx = v.X - middle.X, dz = v.Z - middle.Z;
                    return free <= 0f ? float.NaN : v.Y + MathF.Sqrt(free * free - dx * dx - dz * dz);
                });
                if (float.IsFinite(height) && height >= contents.Max(v => v.Y)) bowl.Position = new Vector3(middle.X, height, middle.Z);
            }
            var enclosed = scene.Verlets
                .Where(v => v.Parent == null && Leaves(v).All(l => Vector3.Distance(l.Position, bowl.Position) + l.Radius <= reach))
                .ToList();
            scene.Verlets.Add(bowl);
            foreach (var v in enclosed)
                scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Inside, A = v.Id, B = bowl.Id });
            return bowl;
        }

        /// <summary>
        /// Hur kroppen ska flyttas för att stå mitt i skålen, så långt ner att den led som är närmast skålen
        /// har <see cref="BowlClearance"/> kvar till den. Null om kroppen inte får plats.
        /// </summary>
        public static Vector3? ShiftIntoBowl(MotionBody body, SceneVerlet bowl)
        {
            var (center, _) = SceneRoot.Enclosing(body.Joints.Select(j => (j.position, body.RadiusOf(j.name))));
            float lowest = float.MinValue, highest = float.MaxValue;
            foreach (var (name, p, _) in body.Joints)
            {
                float reach = bowl.Radius - body.RadiusOf(name) - BowlClearance; // så långt från skålens mitt får leden vara
                float dx = p.X - center.X, dz = p.Z - center.Z;
                float squared = reach * reach - dx * dx - dz * dz;
                if (reach <= 0f || squared < 0f) return null;
                float half = MathF.Sqrt(squared);
                lowest = MathF.Max(lowest, bowl.Y - half - p.Y);
                highest = MathF.Min(highest, bowl.Y + half - p.Y);
            }
            return lowest <= highest ? new(bowl.X - center.X, lowest, bowl.Z - center.Z) : null;
        }

        /// <summary>
        /// Lägger till kroppen i scenen i en omslutande Verlet, se <see cref="AddEnclosing"/>: en ring runt
        /// lederna, som de har en constraint inuti mot. Då stöter kroppen i andra Verlets men inte i sig själv.
        /// Kroppen ställs med den lägsta leden på golvet vid skålens botten, och ringen får en constraint inuti mot skålen.
        /// I simuleringen gör TestCollisions om den till en för varje led, så att fötterna når botten. Finns det redan
        /// en omslutande Verlet där, till exempel en kropp som tidigare har lästs in i scenen, flyttas den nya kroppen
        /// åt sidan längs x, åt höger i startvyn, tills ringarna har <see cref="BodyGap"/> mellan sig.
        /// Axlarna är desamma hela vägen: filens X, Y (uppåt) och Z blir Verletens x, y och z, skalade och
        /// flyttade men aldrig vridna eller speglade. Returnerar vilken Verlet varje led blev.
        /// </summary>
        public static Dictionary<string, int> AddBodyAsComposite(Scene scene, MotionBody body, SceneVerlet bowl)
        {
            var shift = ShiftIntoBowl(body, bowl) ?? throw new InvalidDataException("Kroppen får inte plats i skålen.");
            // Golvet är vid skålens botten. Skålen buktar uppåt, så en fot vid sidan av mitten sticker då ut några
            // centimeter; LiftIntoBowl lyfter in kroppen när simuleringen startar.
            shift.Y = bowl.Y - bowl.Radius - body.Joints.Min(j => j.position.Y - body.RadiusOf(j.name));

            // Åt sidan, förbi de omslutande Verlets som ringen annars skulle överlappa.
            var others = scene.Verlets.Where(v => v.Enclosing && v.Parent == null).ToList();
            var (center, radius) = SceneRoot.Enclosing(body.Joints.Select(j => (j.position + shift, body.RadiusOf(j.name))));
            for (int attempt = 0; attempt <= others.Count; attempt++)
            {
                var blocking = others.FirstOrDefault(o => Vector3.Distance(o.Position, center) < o.Radius + radius + BodyGap);
                if (blocking == null) break;
                float dx = blocking.X + blocking.Radius + radius + BodyGap - center.X;
                shift.X += dx;
                center.X += dx;
            }

            var placed = body.Joints.Select(j => (j.name, j.position + shift, j.color)).ToList();
            var ids = AddSkeletonTo(scene, placed, body.Bones, body.Braces, body.Angles, MotionBody.JointRadius, body.JointMass);
            body.Look?.ApplyTo(scene, ids);
            var ring = AddEnclosing(scene, ids.Values, MotionBody.TotalMass);
            scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Inside, A = ring.Id, B = bowl.Id });
            return ids;
        }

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
        /// Lyfter kroppens leder, <paramref name="body"/>, så mycket som behövs för att alla ska vara inuti skålen,
        /// precis när simuleringen startar. Annars skulle skålens constraints trycka in fötterna på ett enda delsteg
        /// och skjuta iväg kroppen. Förra positionen lyfts lika mycket, så att kroppen fortfarande är stillastående.
        /// Lyftet räknas från var lederna står nu. Ringen följer lederna av sig själv.
        /// </summary>
        public static void LiftIntoBowl(IReadOnlyList<Verlet> body, Vector3 bowlCenter, float bowlRadius)
        {
            float lift = 0f;
            foreach (var v in body)
            {
                var d = v.Position - bowlCenter;
                float reach = bowlRadius - v.Radius - BowlClearance;
                lift = MathF.Max(lift, -MathF.Sqrt(MathF.Max(0f, reach * reach - d.X * d.X - d.Z * d.Z)) - d.Y);
            }
            var up = new Vector3(0f, lift, 0f);
            foreach (var v in body)
            {
                v.Position += up;
                v.PreviousPosition += up;
            }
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

        /// <summary>
        /// Riktar en kamera mot skålens botten, där kroppen står, i sidvyn: vågrätt längs z-axeln med x åt höger, dit en kropp i 2D går, och
        /// y uppåt, med punkten en halv kroppshöjd över botten mitt i bilden och så nära att kroppens höjd
        /// <paramref name="bodyHeight"/> tar upp <paramref name="shareOfHeight"/> av bildens höjd.
        /// <paramref name="fieldOfViewDegrees"/> är synfältet i grader.
        /// </summary>
        public static void FrameBowlBottom(Camera camera, Vector3 bowlCenter, float bowlRadius, float bodyHeight,
                                           float shareOfHeight, float fieldOfViewDegrees)
        {
            if (!(bodyHeight > 0f)) return;
            camera.Yaw = 0f;
            camera.Pitch = 0f;
            camera.FieldOfView = fieldOfViewDegrees * MathF.PI / 180f;
            camera.Target = bowlCenter - Vector3.UnitY * bowlRadius + Vector3.UnitY * (bodyHeight / 2f);
            // Det synliga på avståndet d är 2·d·tan(synfält/2) högt; kroppen ska vara shareOfHeight av det.
            camera.Distance = bodyHeight / shareOfHeight / 2f / MathF.Tan(camera.FieldOfView / 2f);
        }

        /// <summary>
        /// Flyttar kroppen, <paramref name="body"/>, alla dess leder och dess omslutande Verlet, lika mycket som
        /// muspekaren har rört sig från strålen <paramref name="from"/> till strålen <paramref name="to"/>, i det
        /// lodräta plan genom kroppens mitt som är vänt mot kameran. Kroppen följer alltså muspekaren åt sidan och upp
        /// och ner på skärmen men kommer inte närmare eller längre bort. Förra positionen flyttas lika mycket, så att
        /// farten inte ändras. Gör ingenting om kameran tittar rakt upp eller ner. Används för Shift + drag med musen.
        /// </summary>
        public static void DragInViewPlane(Camera camera, IReadOnlyList<Verlet> body,
                                           (Vector3 Origin, Vector3 Direction) from, (Vector3 Origin, Vector3 Direction) to)
        {
            if (body.Count == 0) return;
            // Planets normal: kamerans blickriktning, vågrät, så att kroppen bara flyttas åt sidan och i höjdled.
            var forward = camera.Forward;
            var normal = new Vector3(forward.X, 0f, forward.Z);
            if (normal.LengthSquared() < 1e-6f) return;
            normal = Vector3.Normalize(normal);
            var center = body.Aggregate(Vector3.Zero, (s, v) => s + v.Position) / body.Count;
            Vector3? Hit((Vector3 Origin, Vector3 Direction) ray)
            {
                float along = Vector3.Dot(ray.Direction, normal);
                if (MathF.Abs(along) < 1e-4f) return null;
                float t = Vector3.Dot(center - ray.Origin, normal) / along;
                return t > 0f ? ray.Origin + ray.Direction * t : null;
            }
            if (Hit(from) is not { } a || Hit(to) is not { } b) return;
            var move = b - a;
            foreach (var v in body)
            {
                v.Position += move;
                v.PreviousPosition += move;
            }
        }

        /// <summary>Kroppens höjd, från den lägsta ledens underkant till den högstas överkant.</summary>
        public static float Height(IEnumerable<Verlet> body) =>
            body.Max(v => v.Position.Y + v.Radius) - body.Min(v => v.Position.Y - v.Radius);
    }
}

using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletEditor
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
        public int FirstFrameNumber { get; private set; }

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
            motion.ParseFrames(File.ReadAllLines(amcPath));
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
            var dofCount = Skeleton.Bones.ToDictionary(b => b.Name, b => b.Dof.Count);
            dofCount[RootName] = Skeleton.RootOrder.Count;

            Dictionary<string, double[]>? frame = null;
            var frames = new List<Dictionary<string, double[]>>();
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ':') continue;
                var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 1 && int.TryParse(parts[0], out int number))
                {
                    if (frames.Count == 0) FirstFrameNumber = number;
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
            Channels = frames[0].Keys
                .Select(b => new MotionChannel { Bone = b, Dof = b == RootName ? [.. Skeleton.RootOrder] : [.. Skeleton.Bone(b)!.Dof] })
                .ToList();
            Frames = frames.Select(f => Channels.SelectMany(c => f.TryGetValue(c.Bone, out var v) ? v : new double[c.Dof.Count]).ToArray()).ToList();
        }

        internal static double Number(string s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        // ---- Leder ----

        /// <summary>
        /// Ledernas positioner i filens enheter i en bildruta: roten och slutet av varje ben. Varje ben vrids
        /// i förhållande till sitt föräldraben: först in i benets egna axlar (axis), sedan bildrutans vinklar,
        /// och sedan tillbaka, som i ASF/AMC-formatet.
        /// </summary>
        public Dictionary<string, Vector3> JointPositions(int frameIndex)
        {
            var values = new Dictionary<string, double[]>();
            var frame = Frames[frameIndex];
            int at = 0;
            foreach (var channel in Channels)
            {
                values[channel.Bone] = frame[at..(at + channel.Dof.Count)];
                at += channel.Dof.Count;
            }

            var root = values.GetValueOrDefault(RootName) ?? new double[Skeleton.RootOrder.Count];
            double Root(string dof) { int i = Skeleton.RootOrder.IndexOf(dof); return i >= 0 && i < root.Length ? root[i] : 0; }
            var rootPosition = new Vec(Skeleton.RootPosition[0] + Root("TX"), Skeleton.RootPosition[1] + Root("TY"), Skeleton.RootPosition[2] + Root("TZ"));
            var rootAxis = Mat.Euler(Skeleton.RootOrientation, Skeleton.RootAxis);
            var rootMatrix = rootAxis * Mat.Euler([Root("RX"), Root("RY"), Root("RZ")], "XYZ") * rootAxis.Transposed;

            var positions = new Dictionary<string, Vec> { [RootName] = rootPosition };
            var matrices = new Dictionary<string, Mat> { [RootName] = rootMatrix };
            var queue = new Queue<string>([RootName]);
            while (queue.Count > 0)
            {
                var parent = queue.Dequeue();
                foreach (var bone in Skeleton.Bones.Where(b => b.Parent == parent))
                {
                    var axis = Mat.Euler(bone.Axis, bone.AxisOrder);
                    double[] rotation = [0, 0, 0];
                    if (values.TryGetValue(bone.Name, out var v))
                        for (int i = 0; i < bone.Dof.Count && i < v.Length; i++)
                            switch (bone.Dof[i])
                            {
                                case "rx": rotation[0] = v[i]; break;
                                case "ry": rotation[1] = v[i]; break;
                                case "rz": rotation[2] = v[i]; break;
                            }
                    var matrix = matrices[parent] * axis * Mat.Euler(rotation, "XYZ") * axis.Transposed;
                    matrices[bone.Name] = matrix;
                    positions[bone.Name] = positions[parent] + matrix * new Vec(bone.Direction[0], bone.Direction[1], bone.Direction[2]) * bone.Length;
                    queue.Enqueue(bone.Name);
                }
            }
            return positions.ToDictionary(kv => kv.Key, kv => new Vector3((float)kv.Value.X, (float)kv.Value.Y, (float)kv.Value.Z));
        }

        // ---- Vinklar vid lederna ----

        /// <summary>
        /// En vinkel för varje par av ben som möts i en led: benet in till leden och varje ben ut från den,
        /// och benen ut från samma led parvis, alltså varje par av grannar till leden. Böjvinkeln är den vid
        /// leden mellan riktningarna mot benens andra ändar, 0–180 grader, där 180 är rakt. Vridvinkeln är
        /// riktningen mot det andra benet kring det första, mätt från en axel i bäckenets koordinatsystem,
        /// se <see cref="VerletCore.TwistGeometry"/>. Gränserna är det minsta och största värdet i rörelsens alla bildrutor.
        ///
        /// Utan rörelse, i viloställningen, finns inga bildrutor att mäta. Då räknas böjningens gränser ut från
        /// ledernas limits i skelettfilen, för ett rutnät av vridningar inom dem, och vridningen är fri.
        /// </summary>
        public List<MotionAngle> JointAngles()
        {
            var result = new List<MotionAngle>();
            var framePositions = Channels.Count > 0 ? Enumerable.Range(0, Frames.Count).Select(JointPositions).ToList() : null;
            var pelvis = framePositions != null ? PelvisBones(framePositions[0]) : null;
            var joints = new[] { RootName }.Concat(Skeleton.Bones.Select(b => b.Name));
            foreach (var joint in joints)
            {
                // Ändarna sedda från leden: benet in (fast riktning i ledens ram) och varje ben ut (vrids av sina frihetsgrader).
                var ends = new List<(string name, MotionBone? rotating, Vec fixedDirection)>();
                if (Skeleton.Bone(joint) is { } incoming)
                    ends.Add((incoming.Parent, null, new Vec(-incoming.Direction[0], -incoming.Direction[1], -incoming.Direction[2])));
                foreach (var outgoing in Skeleton.Bones.Where(b => b.Parent == joint))
                    ends.Add((outgoing.Name, outgoing, default));

                for (int i = 0; i < ends.Count; i++)
                    for (int k = i + 1; k < ends.Count; k++)
                    {
                        var (first, second) = (ends[i], ends[k]);
                        var rotating = new[] { first.rotating, second.rotating }.OfType<MotionBone>().ToList();
                        double min = double.MaxValue, max = double.MinValue;
                        bool fromLimits = framePositions == null && rotating.All(b => b.Limits.Count == b.Dof.Count);
                        if (fromLimits)
                        {
                            int steps = rotating.Count > 1 ? 7 : 13;
                            var firstSamples = Directions(first, steps);
                            var secondSamples = Directions(second, steps);
                            foreach (var u in firstSamples)
                                foreach (var v in secondSamples)
                                {
                                    double angle = AngleBetween(u, v);
                                    if (double.IsNaN(angle)) continue;
                                    min = Math.Min(min, angle);
                                    max = Math.Max(max, angle);
                                }
                        }
                        else
                        {
                            framePositions ??= Enumerable.Range(0, Frames.Count).Select(JointPositions).ToList();
                            foreach (var at in framePositions)
                            {
                                double angle = VerletCore.AngleConstraint.AngleAt(at[first.name], at[joint], at[second.name]);
                                if (double.IsNaN(angle)) continue;
                                min = Math.Min(min, angle);
                                max = Math.Max(max, angle);
                            }
                        }
                        if (min > max) continue;
                        // Avrundat utåt till en tiondels grad, så att en rak led (180°) inte hamnar en avrundning utanför.
                        min = Math.Max(0, Math.Floor(min * 10 - 1e-6) / 10);
                        max = Math.Min(180, Math.Ceiling(max * 10 + 1e-6) / 10);
                        var twist = pelvis is { } p ? TwistRange(framePositions!, first.name, joint, second.name, p.left, p.right) : null;
                        result.Add(new MotionAngle(first.name, joint, second.name, min, max, twist));
                    }
            }
            return result;

            // Riktningen från leden mot benets andra ände, i ledens ram, för ett rutnät av vridningar inom benets limits.
            static List<Vec> Directions((string name, MotionBone? rotating, Vec fixedDirection) end, int steps)
            {
                if (end.rotating is not { } bone) return [end.fixedDirection];
                var axis = Mat.Euler(bone.Axis, bone.AxisOrder);
                var direction = new Vec(bone.Direction[0], bone.Direction[1], bone.Direction[2]);
                var list = new List<Vec>();
                // Jämnt fördelat inom varje gräns, och dessutom 0, ±90 och ±180 grader där de ligger inom den:
                // där ligger benet ofta rakt eller vinkelrätt, och vinkeln kan vara störst eller minst mitt i intervallet.
                var values = bone.Limits.Select(l => Enumerable.Range(0, steps).Select(s => l[0] + (l[1] - l[0]) * s / (steps - 1))
                    .Concat(new double[] { -180, -90, 0, 90, 180 }.Where(v => v > l[0] && v < l[1]))
                    .Distinct().ToArray()).ToList();
                var index = new int[bone.Dof.Count];
                while (true)
                {
                    double[] rotation = [0, 0, 0];
                    for (int d = 0; d < bone.Dof.Count; d++)
                        rotation[bone.Dof[d] switch { "rx" => 0, "ry" => 1, _ => 2 }] = values[d][index[d]];
                    list.Add(axis * Mat.Euler(rotation, "XYZ") * axis.Transposed * direction);
                    int pos = 0;
                    while (pos < index.Length && ++index[pos] == values[pos].Length) index[pos++] = 0;
                    if (pos == index.Length) break;
                }
                return list;
            }

            static double AngleBetween(Vec u, Vec v)
            {
                double lu = Math.Sqrt(u.X * u.X + u.Y * u.Y + u.Z * u.Z), lv = Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
                if (lu < 1e-12 || lv < 1e-12) return double.NaN;
                double cos = Math.Clamp((u.X * v.X + u.Y * v.Y + u.Z * v.Z) / (lu * lv), -1, 1);
                return Math.Acos(cos) * 180 / Math.PI;
            }
        }

        /// <summary>
        /// De två ben från roten som tillsammans med den bildar kroppens koordinatsystem, helst två som sitter
        /// stelt i roten, som höfterna. Null om inga två ben duger.
        /// </summary>
        private (string left, string right)? PelvisBones(Dictionary<string, Vector3> positions)
        {
            var bones = Skeleton.Bones.Where(b => b.Parent == RootName).OrderBy(b => b.Dof.Count).Select(b => b.Name).ToList();
            for (int i = 0; i < bones.Count; i++)
                for (int k = i + 1; k < bones.Count; k++)
                    if (VerletCore.TwistGeometry.Frame(positions[RootName], positions[bones[i]], positions[bones[k]]) != null)
                        return (bones[i], bones[k]);
            return null;
        }

        /// <summary>
        /// Minsta och största vridvinkel i bildrutorna. Referensaxeln är den av bäckenets tre som håller sig längst
        /// från vridningens axel. Vridningen går runt, så intervallet är den kortaste bågen som rymmer alla värden.
        /// Bildrutor där leden är rak hoppas över, och är den alltid rak returneras null: den har ingen vridning.
        /// </summary>
        private static MotionTwist? TwistRange(List<Dictionary<string, Vector3>> positions, string a, string joint, string b, string left, string right)
        {
            var frames = positions
                .Select(p => (p, body: VerletCore.TwistGeometry.Frame(p[RootName], p[left], p[right])))
                .Where(f => f.body != null).Select(f => (f.p, body: f.body!.Value)).ToList();
            if (frames.Count == 0) return null;
            var best = Enum.GetValues<VerletCore.BodyAxis>().MaxBy(axis => frames.Min(f =>
                Vector3.Cross(Vector3.Normalize(f.p[a] - f.p[joint]), VerletCore.TwistGeometry.AxisOf(f.body, axis)).Length()));

            var values = frames
                .Select(f => VerletCore.TwistGeometry.Twist(f.p[a], f.p[joint], f.p[b], VerletCore.TwistGeometry.AxisOf(f.body, best)) * 180 / Math.PI)
                .Where(v => !double.IsNaN(v)).Order().ToList();
            if (values.Count == 0) return null;

            // Den största luckan mellan två värden efter varandra runt varvet är det som inte behöver tillåtas.
            int start = 0;
            double gap = values[0] + 360 - values[^1];
            for (int i = 1; i < values.Count; i++)
                if (values[i] - values[i - 1] > gap) { gap = values[i] - values[i - 1]; start = i; }
            double min = values[start], max = start == 0 ? values[^1] : values[start - 1] + 360;
            // Avrundat utåt till en tiondels grad, som böjningen.
            min = Math.Max(-180, Math.Floor(min * 10 - 0.1) / 10);
            max = Math.Min(min + 360, Math.Ceiling(max * 10 + 0.1) / 10);
            return new MotionTwist(min, max, best, RootName, left, right);
        }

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

        // ---- Matematik med double, så att långa kedjor av ben inte tappar precision ----

        private readonly record struct Vec(double X, double Y, double Z)
        {
            public static Vec operator +(Vec a, Vec b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
            public static Vec operator *(Vec a, double s) => new(a.X * s, a.Y * s, a.Z * s);
        }

        /// <summary>3×3-matris som verkar på kolumnvektorer.</summary>
        private readonly struct Mat
        {
            private readonly double[] _m; // radvis

            private Mat(double[] m) => _m = m;

            public static Mat Identity => new([1, 0, 0, 0, 1, 0, 0, 0, 1]);

            private static Mat Rotation(char axis, double degrees)
            {
                double a = degrees * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
                return axis switch
                {
                    'X' => new([1, 0, 0, 0, c, -s, 0, s, c]),
                    'Y' => new([c, 0, s, 0, 1, 0, -s, 0, c]),
                    _ => new([c, -s, 0, s, c, 0, 0, 0, 1])
                };
            }

            /// <summary>
            /// Vridningar kring x, y och z (vinklarna i den ordningen), utförda i <paramref name="order"/>:
            /// för "XYZ" först kring x, sedan y och sist z, som i ASF/AMC-formatet.
            /// </summary>
            public static Mat Euler(IReadOnlyList<double> xyz, string order)
            {
                var result = Identity;
                foreach (char axis in order.ToUpperInvariant())
                {
                    int i = axis - 'X';
                    if (i is < 0 or > 2) continue;
                    result = Rotation(axis, xyz[i]) * result;
                }
                return result;
            }

            public Mat Transposed => new([_m[0], _m[3], _m[6], _m[1], _m[4], _m[7], _m[2], _m[5], _m[8]]);

            public static Mat operator *(Mat a, Mat b)
            {
                var r = new double[9];
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 3; j++)
                        r[i * 3 + j] = a._m[i * 3] * b._m[j] + a._m[i * 3 + 1] * b._m[3 + j] + a._m[i * 3 + 2] * b._m[6 + j];
                return new(r);
            }

            public static Vec operator *(Mat a, Vec v) => new(
                a._m[0] * v.X + a._m[1] * v.Y + a._m[2] * v.Z,
                a._m[3] * v.X + a._m[4] * v.Y + a._m[5] * v.Z,
                a._m[6] * v.X + a._m[7] * v.Y + a._m[8] * v.Z);
        }
    }

    /// <summary>En led i skelettet och den Verlet som är leden i scenen.</summary>
    public sealed class MotionJoint
    {
        /// <summary>"root", eller namnet på benet som leden är slutet av.</summary>
        public string Name { get; set; } = "";
        public int Verlet { get; set; }
    }

    /// <summary>Ett ben i en bildruta och dess frihetsgrader, t.ex. "rx", "rz" eller för roten "TX" … "RZ".</summary>
    public sealed class MotionChannel
    {
        public string Bone { get; set; } = "";
        public List<string> Dof { get; set; } = [];
    }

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

    /// <summary>Ett ben: riktning och längd från föräldern i grundställningen, egna axlar och frihetsgrader.</summary>
    public sealed class MotionBone
    {
        public string Name { get; set; } = "";
        public string Parent { get; set; } = "";
        public double[] Direction { get; set; } = [0, 0, 0];
        public double Length { get; set; }
        public double[] Axis { get; set; } = [0, 0, 0];
        public string AxisOrder { get; set; } = "XYZ";
        public List<string> Dof { get; set; } = [];

        /// <summary>Lägsta och högsta vinkel i grader för varje frihetsgrad, i samma ordning som <see cref="Dof"/>; tom om filen saknar limits.</summary>
        public List<double[]> Limits { get; set; } = [];
    }

    /// <summary>
    /// En vinkel vid en led mellan två ben: ändpunkterna A och B och ledpunkten Joint, med namn som i
    /// <see cref="MotionJoint"/>, gränserna för böjningen i grader och för vridningen, om den har några.
    /// </summary>
    public sealed record MotionAngle(string A, string Joint, string B, double Min, double Max, MotionTwist? Twist);

    /// <summary>Gränserna för vridningen i grader, referensaxeln och de tre leder som kroppens koordinatsystem byggs av.</summary>
    public sealed record MotionTwist(double Min, double Max, VerletCore.BodyAxis Axis, string Origin, string Left, string Right);
}

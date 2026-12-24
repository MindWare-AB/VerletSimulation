using System.Numerics;

namespace VerletMotionCore
{
    /// <summary>
    /// File > Retargeting: gör om en kropp i scenen så att den ser ut som en förebild, till exempel Human.json, men behåller
    /// sin egen rörelse. Benens riktningar i varje bildruta kommer från rörelsen, och deras längder från förebilden.
    /// </summary>
    public static class MotionRetargeting
    {
        // Benen från höft till fotled; hur långa de är avgör hur långt kroppen kommer med samma steg.
        private static readonly string[] LegBones = ["lfemur", "ltibia", "rfemur", "rtibia"];

        /// <summary>
        /// Gör om kroppen med rörelsen <paramref name="body"/> i <paramref name="scene"/> efter den första kroppen i
        /// <paramref name="model"/>. Lederna får förebildens radie, massa, färg och textur, och de fasta avstånden dess längder
        /// och texturer. Kroppen byggs om i rörelsens första bildruta, med ringens underkant där den var. Alla Verlets behåller
        /// sina id, och constraints mot det som är utanför kroppen, som skålen, är kvar. Returnerar varför det inte gick, eller
        /// null när kroppen är omgjord. Scenen ändras bara om det går.
        /// </summary>
        public static string? Apply(Scene scene, SceneConstraint body, Scene model)
        {
            if (MotionConstraints.MotionOf(body) is not { } source) return "Kroppen har ingen rörelse.";
            var modelBody = MotionConstraints.In(model).FirstOrDefault();
            if (modelBody == null || model.Find(modelBody.A) is not { } modelRing) return "Förebilden har ingen kropp med en rörelse.";
            if (scene.Find(body.A) is not { } ring) return "Kroppens omslutande Verlet finns inte längre.";
            var joints = body.Joints ?? [];
            var missing = source.Skeleton.Bones.Select(b => b.Name).Prepend(SceneMotion.RootName)
                .Where(name => !joints.TryGetValue(name, out int id) || scene.Find(id) == null).ToList();
            if (missing.Count > 0) return $"Kroppen saknar leder som rörelsen använder: {string.Join(", ", missing)}.";

            var motion = WithBoneLengths(source, BoneLengths(model, modelBody));
            MotionBody shape;
            try { shape = MotionBody.FromMotion(motion, (float)motion.Scale); }
            catch (InvalidDataException ex) { return ex.Message; }

            // Den nya kroppen byggs för sig, med förebildens utseende, och flyttas sedan över till kroppens egna id.
            var built = new Scene();
            var ids = TestScene.AddSkeletonTo(built, shape.Joints, shape.Bones, shape.Braces, shape.Angles, MotionBody.JointRadius, shape.JointMass);
            var modelJoints = modelBody.Joints ?? [];
            foreach (var (name, id) in ids)
                if (modelJoints.TryGetValue(name, out int modelId) && model.Find(modelId) is { } look)
                    built.Verlets[built.Verlets.FindIndex(v => v.Id == id)] = Like(look, built.Find(id)!);
            var newRing = TestScene.AddEnclosing(built, ids.Values, modelRing.Mass);

            var textures = new Dictionary<(string, string), string?>();
            var modelNames = modelJoints.GroupBy(kv => kv.Value).ToDictionary(g => g.Key, g => g.First().Key);
            foreach (var c in model.Constraints.Where(c => c.Type == SceneConstraintType.Distance))
                if (modelNames.TryGetValue(c.A, out var a) && modelNames.TryGetValue(c.B, out var b))
                    textures[(a, b)] = textures[(b, a)] = c.Texture;
            var names = ids.ToDictionary(kv => kv.Value, kv => kv.Key);
            foreach (var c in built.Constraints.Where(c => c.Type == SceneConstraintType.Distance))
                c.Texture = textures.GetValueOrDefault((names[c.A], names[c.B]));

            var idMap = ids.ToDictionary(kv => kv.Value, kv => joints[kv.Key]);
            idMap[newRing.Id] = ring.Id;
            var shift = ring.Position - newRing.Position + new Vector3(0f, newRing.Radius - ring.Radius, 0f);
            var own = idMap.Values.ToHashSet();
            foreach (var v in built.Verlets)
            {
                var target = scene.Find(idMap[v.Id])!;
                var copy = v.Id == newRing.Id ? Like(modelRing, v) : v.CopyProperties();
                copy.Radius = v.Radius;
                copy.Id = target.Id;
                copy.Parent = target.Parent;
                copy.Position = v.Position + shift;
                scene.Verlets[scene.Verlets.IndexOf(target)] = copy;
            }
            bool Own(SceneConstraint c) => own.Contains(c.A) && own.Contains(c.B) && (c.Joint is not int j || own.Contains(j));
            int at = scene.Constraints.FindIndex(Own);
            scene.Constraints.RemoveAll(Own);
            scene.Constraints.InsertRange(at,
            [
                .. built.Constraints.Select(c => c.CopyFor(id => idMap[id])),
                MotionConstraints.Create(motion, ring.Id, ids.ToDictionary(kv => kv.Key, kv => idMap[kv.Value]),
                                         MotionConstraints.StrengthOf(body), MotionConstraints.DampingOf(body)),
            ]);
            scene.DropBrokenTwists();
            return null;

            static SceneVerlet Like(SceneVerlet look, SceneVerlet place)
            {
                var v = look.CopyProperties();
                v.Id = place.Id;
                v.Parent = place.Parent;
                v.Position = place.Position;
                return v;
            }
        }

        /// <summary>
        /// Längden i meter på varje ben i en kropp, ur dess skelett. Har ett fast avstånd ändrats efter importen räknas det med:
        /// avståndet jämförs med hur långt benet var i rörelsens första bildruta, som constrainten skapades ur.
        /// </summary>
        public static Dictionary<string, double> BoneLengths(Scene scene, SceneConstraint body)
        {
            var motion = MotionConstraints.MotionOf(body) ?? throw new ArgumentException("Inte en rörelse.", nameof(body));
            var first = motion.JointPositions(0);
            var joints = body.Joints ?? [];
            return motion.Skeleton.Bones.GroupBy(b => b.Name).ToDictionary(g => g.Key, g =>
            {
                var bone = g.First();
                double length = bone.Length * motion.Scale;
                double imported = Vector3.Distance(first[bone.Name], first[bone.Parent]) * motion.Scale;
                if (imported < 0.01 || !joints.TryGetValue(bone.Name, out int a) || !joints.TryGetValue(bone.Parent, out int b)) return length;
                var distance = scene.Constraints.FirstOrDefault(c => c.Type == SceneConstraintType.Distance && c.Connects(a, b))?.Distance;
                return distance is float d ? length * d / imported : length;
            });
        }

        /// <summary>
        /// Samma rörelse med andra benlängder, i meter. Vinklarna är oförändrade. Rotens väg görs kortare eller längre i samma
        /// förhållande som benen, så att fötterna når marken och stegen stämmer. Ett ben som saknas i
        /// <paramref name="lengths"/> ändras lika mycket.
        /// </summary>
        public static SceneMotion WithBoneLengths(SceneMotion source, IReadOnlyDictionary<string, double> lengths)
        {
            double scale = source.Scale;
            var shared = source.Skeleton.Bones.Where(b => lengths.ContainsKey(b.Name)).ToList();
            var legs = shared.Where(b => LegBones.Contains(b.Name)).ToList();
            if (legs.Count == 0) legs = shared;
            double before = legs.Sum(b => b.Length) * scale;
            double ratio = before > 0 ? legs.Sum(b => lengths[b.Name]) / before : 1;

            var from = source.Skeleton;
            var skeleton = new MotionSkeleton
            {
                LengthUnit = from.LengthUnit,
                RootOrder = from.RootOrder,
                RootAxis = from.RootAxis,
                RootPosition = [.. from.RootPosition.Select(p => p * ratio)],
                RootOrientation = from.RootOrientation,
                Bones = [.. from.Bones.Select(b => new MotionBone
                {
                    Name = b.Name,
                    Parent = b.Parent,
                    Direction = b.Direction,
                    Length = lengths.TryGetValue(b.Name, out double length) ? length / scale : b.Length * ratio,
                    Axis = b.Axis,
                    AxisOrder = b.AxisOrder,
                    Dof = b.Dof,
                    Limits = b.Limits,
                })],
            };

            // Rotens läge (TX, TY och TZ) i varje bildruta; allt annat är vinklar.
            var places = new List<int>();
            int at = 0;
            foreach (var channel in source.Channels)
            {
                if (channel.Bone == SceneMotion.RootName)
                    places.AddRange(Enumerable.Range(0, Math.Min(channel.Dof.Count, from.RootOrder.Count)).Where(i => from.RootOrder[i].StartsWith('T')).Select(i => at + i));
                at += channel.Dof.Count;
            }
            var frames = source.Frames.Select(f =>
            {
                var frame = (double[])f.Clone();
                foreach (int i in places) frame[i] *= ratio;
                return frame;
            }).ToList();

            return new SceneMotion
            {
                Source = source.Source,
                SkeletonFile = source.SkeletonFile,
                MotionFile = source.MotionFile,
                FrameRate = source.FrameRate,
                Scale = scale,
                Offset = source.Offset,
                Heading = source.Heading,
                Planar = source.Planar,
                Skeleton = skeleton,
                Channels = source.Channels,
                Frames = frames,
                FirstFrameNumber = source.FirstFrameNumber,
            };
        }
    }
}

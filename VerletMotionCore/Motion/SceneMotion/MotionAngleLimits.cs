using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletMotionCore
{
    /// <summary>Vinklarna vid lederna i en SceneMotion och deras gränser, från rörelsens alla bildrutor.</summary>
    internal sealed class MotionAngleLimits
    {
        private readonly SceneMotion _owner;

        internal MotionAngleLimits(SceneMotion owner) => _owner = owner;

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
            var framePositions = _owner.Channels.Count > 0 ? Enumerable.Range(0, _owner.Frames.Count).Select(_owner.Kinematics.JointPositions).ToList() : null;
            var pelvis = framePositions != null ? PelvisBones(framePositions[0]) : null;
            var joints = new[] { SceneMotion.RootName }.Concat(_owner.Skeleton.Bones.Select(b => b.Name));
            foreach (var joint in joints)
            {
                // Ändarna sedda från leden: benet in (fast riktning i ledens ram) och varje ben ut (vrids av sina frihetsgrader).
                var ends = new List<(string name, MotionBone? rotating, Vec fixedDirection)>();
                if (_owner.Skeleton.Bone(joint) is { } incoming)
                    ends.Add((incoming.Parent, null, new Vec(-incoming.Direction[0], -incoming.Direction[1], -incoming.Direction[2])));
                foreach (var outgoing in _owner.Skeleton.Bones.Where(b => b.Parent == joint))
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
                            framePositions ??= Enumerable.Range(0, _owner.Frames.Count).Select(_owner.Kinematics.JointPositions).ToList();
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
            var bones = _owner.Skeleton.Bones.Where(b => b.Parent == SceneMotion.RootName).OrderBy(b => b.Dof.Count).Select(b => b.Name).ToList();
            for (int i = 0; i < bones.Count; i++)
                for (int k = i + 1; k < bones.Count; k++)
                    if (VerletCore.TwistGeometry.Frame(positions[SceneMotion.RootName], positions[bones[i]], positions[bones[k]]) != null)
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
                .Select(p => (p, body: VerletCore.TwistGeometry.Frame(p[SceneMotion.RootName], p[left], p[right])))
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
            return new MotionTwist(min, max, best, SceneMotion.RootName, left, right);
        }
    }
}

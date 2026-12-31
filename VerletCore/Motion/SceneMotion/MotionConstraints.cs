using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace VerletCore
{
    /// <summary>
    /// Rörelser i scenen: en constraint av typen <see cref="SceneConstraintType.Motion"/>, kopplad till en kropps
    /// omslutande Verlet (A) och rot-Verlet (B). Den håller allt som har med rörelsefilen att göra: rörelsedatan
    /// (<see cref="SceneConstraint.Motion"/>, skelettet och bildrutorna som en SceneMotion), vilken Verlet varje led är
    /// (<see cref="SceneConstraint.Joints"/>), skalan, styrkan på dragningen och dämpningen. Allt sparas med scenen.
    /// I testerna blir den en <see cref="MotionConstraint"/>, se <see cref="TestScene.AddMotionConstraints"/>.
    /// </summary>
    public static class MotionConstraints
    {
        // Rörelsedatan läst som en SceneMotion, en gång per JsonObject; den ändras aldrig efter att constrainten skapats.
        private static readonly ConditionalWeakTable<JsonObject, SceneMotion> Parsed = new();

        /// <summary>
        /// En ny rörelse för en kropp: <paramref name="ring"/> är dess omslutande Verlet, och <paramref name="joints"/>
        /// säger vilken Verlet varje led är, efter namn, med roten bland dem. Rörelsens skala blir constraintens.
        /// </summary>
        public static SceneConstraint Create(SceneMotion motion, int ring, IReadOnlyDictionary<string, int> joints,
                                             float strength = MotionConstraint.DefaultStrength,
                                             float damping = MotionConstraint.DefaultDamping)
        {
            if (!joints.TryGetValue(SceneMotion.RootName, out int root))
                throw new ArgumentException("Kroppen har ingen rot.", nameof(joints));
            // Lederna och skalan står bara i constraintens egna fält, så att de kan ändras utan att rörelsedatan ändras.
            var data = motion.CopyWith(motion.Scale, []);
            var json = JsonSerializer.SerializeToNode(data, MotionSceneFile.JsonOptions)!.AsObject();
            json.Remove("joints");
            json.Remove("scale");
            return new SceneConstraint
            {
                Type = SceneConstraintType.Motion,
                A = ring,
                B = root,
                Motion = json,
                Joints = joints.ToDictionary(kv => kv.Key, kv => kv.Value),
                Scale = motion.Scale,
                Strength = strength,
                Damping = damping,
            };
        }

        /// <summary>
        /// Lägger till rörelsen för en kropp som en constraint i scenen, kopplad till kroppens omslutande Verlet, rot-Verletens
        /// förälder. Returnerar null om roten inte ligger i en omslutande Verlet.
        /// </summary>
        public static SceneConstraint? AddTo(Scene scene, SceneMotion motion, IReadOnlyDictionary<string, int> joints)
        {
            if (!joints.TryGetValue(SceneMotion.RootName, out int root) || scene.Find(root)?.Parent is not int ring) return null;
            var constraint = Create(motion, ring, joints);
            scene.Constraints.Add(constraint);
            return constraint;
        }

        /// <summary>
        /// Rörelsen i en rörelse-constraint, med constraintens skala och leder, eller null om det inte är en rörelse. Varje
        /// anrop ger en ny SceneMotion, som delar skelettet och bildrutorna med de andra, så att en simulering som byggts
        /// med den inte ändras när constrainten ändras efteråt.
        /// </summary>
        public static SceneMotion? MotionOf(SceneConstraint constraint)
        {
            if (constraint.Type != SceneConstraintType.Motion || constraint.Motion is not { } json) return null;
            var template = Parsed.GetValue(json, j => j.Deserialize<SceneMotion>(MotionSceneFile.JsonOptions)
                                                      ?? throw new InvalidDataException("Rörelsedatan kunde inte läsas."));
            var joints = (constraint.Joints ?? []).Select(kv => new MotionJoint { Name = kv.Key, Verlet = kv.Value }).ToList();
            return template.CopyWith(constraint.Scale ?? template.Scale, joints);
        }

        /// <summary>Styrkan i en rörelse-constraint, eller standardvärdet om den inte är satt.</summary>
        public static float StrengthOf(SceneConstraint constraint) => constraint.Strength ?? MotionConstraint.DefaultStrength;

        /// <summary>Dämpningen i en rörelse-constraint, eller standardvärdet om den inte är satt.</summary>
        public static float DampingOf(SceneConstraint constraint) => constraint.Damping ?? MotionConstraint.DefaultDamping;

        /// <summary>Alla rörelser i scenen.</summary>
        public static IEnumerable<SceneConstraint> In(Scene scene) => scene.Constraints.Where(c => c.Type == SceneConstraintType.Motion);

        /// <summary>
        /// Vinklarna som styr gången för en rörelse: de mellan kroppen och något utanför den, som en Verlet att gå runt. Stängs rörelsen av
        /// släpper de också, annars höll de kvar kroppen när den faller ihop.
        /// </summary>
        public static IEnumerable<SceneConstraint> SteeringOf(Scene scene, SceneConstraint motion)
        {
            var body = scene.ContentsOf([motion.A]);
            body.Add(motion.A);
            if (motion.Joints != null) body.UnionWith(motion.Joints.Values);
            return scene.Constraints.Where(c => c is { Type: SceneConstraintType.Angle, Joint: int joint } && new[] { c.A, joint, c.B }.Select(body.Contains).Distinct().Count() == 2);
        }
    }
}

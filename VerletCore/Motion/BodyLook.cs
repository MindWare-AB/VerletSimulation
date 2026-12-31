namespace VerletCore
{
    /// <summary>
    /// Hur en kropp i en scen ser ut: varje leds radie, färg och textur, och texturen på de fasta avstånden mellan lederna.
    /// Används för att bygga en likadan kropp ur samma rörelse, se <see cref="MotionBody.Look"/>.
    /// </summary>
    public sealed class BodyLook
    {
        private readonly Dictionary<string, SceneVerlet> _joints = [];
        private readonly Dictionary<(string, string), string?> _textures = [];

        /// <summary>Utseendet på kroppen vars led med ett visst namn är Verleten med det id som <paramref name="joints"/> säger.</summary>
        public BodyLook(Scene scene, IReadOnlyDictionary<string, int> joints)
        {
            var names = new Dictionary<int, string>();
            foreach (var (name, id) in joints)
            {
                if (scene.Find(id) is not { } verlet) continue;
                _joints[name] = verlet;
                names.TryAdd(id, name);
            }
            foreach (var c in scene.Constraints.Where(c => c.Type == SceneConstraintType.Distance))
                if (names.TryGetValue(c.A, out var a) && names.TryGetValue(c.B, out var b))
                    _textures[(a, b)] = _textures[(b, a)] = c.Texture;
        }

        /// <summary>Utseendet på den första kroppen med en rörelse i en scenfil, eller null om den inte har någon.</summary>
        public static BodyLook? ReadFrom(string scenePath)
        {
            var scene = Scene.Load(scenePath);
            return MotionConstraints.In(scene).FirstOrDefault(c => MotionConstraints.MotionOf(c) != null)?.Joints is { } joints
                ? new BodyLook(scene, joints) : null;
        }

        /// <summary>Ledens radie, eller <see cref="MotionBody.JointRadius"/> om den inte finns.</summary>
        public float RadiusOf(string joint) => _joints.TryGetValue(joint, out var verlet) ? verlet.Radius : MotionBody.JointRadius;

        /// <summary>Ger lederna <paramref name="ids"/> i <paramref name="scene"/>, och de fasta avstånden mellan dem, det här utseendet. Massorna ändras inte.</summary>
        public void ApplyTo(Scene scene, IReadOnlyDictionary<string, int> ids)
        {
            foreach (var (name, id) in ids)
            {
                if (!_joints.TryGetValue(name, out var look) || scene.Find(id) is not { } verlet) continue;
                verlet.Radius = look.Radius;
                verlet.Color = look.Color;
                verlet.Texture = look.Texture;
                verlet.TextureScale = look.TextureScale;
                verlet.Transparent = look.Transparent;
            }
            var names = ids.ToDictionary(kv => kv.Value, kv => kv.Key);
            foreach (var c in scene.Constraints.Where(c => c.Type == SceneConstraintType.Distance))
                if (names.TryGetValue(c.A, out var a) && names.TryGetValue(c.B, out var b) && _textures.TryGetValue((a, b), out var texture))
                    c.Texture = texture;
        }
    }
}

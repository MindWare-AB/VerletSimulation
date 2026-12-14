using System.Numerics;

namespace VerletEditor
{
    /// <summary>
    /// Drar mjukt varje led i en kropp mot sin plats i rörelsefilens aktuella bildruta, räknat från rot-Verleten.
    /// Bildrutan följer simuleringens tid med rörelsens bildfrekvens och börjar om när filen är slut, så att
    /// kroppen gör rörelsen om och om igen. Målet för en led är rotens position plus ledens avstånd från roten
    /// i bildrutan, skalat till meter; rörelsens förflyttning och vridning av hela kroppen följer alltså inte med,
    /// bara ställningen.
    ///
    /// Dragningen är mjuk: <see cref="Strength"/> är hur stor del av avståndet till målet som tas bort i varje
    /// delsteg, fördelad på delstegets varv så att den inte beror på hur många varv simuleringen löser. Leden och
    /// roten flyttas mot varandra efter sina inversa massor, så att dragningen inte flyttar kroppen som helhet.
    /// En låst (tung) rot flyttas inte, och då tas hela korrektionen av leden.
    /// </summary>
    public sealed class MotionDrive : Constraint
    {
        /// <summary>Styrkan som gäller om inget annat väljs: 5 % av avståndet per delsteg.</summary>
        public const float DefaultStrength = 0.05f;

        private readonly VerletSimulation.Simulation _simulation;
        private readonly Verlet _root;
        private readonly Verlet[] _joints;
        private readonly string[] _names;
        private readonly SceneMotion _motion;
        private readonly Vector3[]?[] _offsets; // per bildruta: varje leds avstånd från roten i meter, räknat när det behövs

        /// <summary>Hur stor del av avståndet till målet som tas bort i varje delsteg, från 0 (av) till 1.</summary>
        public float Strength { get; set; } = DefaultStrength;

        /// <param name="joints">Kroppens leder utom roten, med sina namn i rörelsen.</param>
        public MotionDrive(VerletSimulation.Simulation simulation, SceneMotion motion, Verlet root,
                           IReadOnlyList<(string name, Verlet verlet)> joints) : base(root, root)
        {
            _simulation = simulation;
            _motion = motion;
            _root = root;
            _names = [.. joints.Select(j => j.name)];
            _joints = [.. joints.Select(j => j.verlet)];
            _offsets = new Vector3[]?[Math.Max(1, motion.Frames.Count)];
        }

        /// <summary>Bildrutan som gäller vid simuleringens nuvarande tid, räknad från 0 och om igen när filen är slut.</summary>
        public int CurrentFrame
        {
            get
            {
                int count = _offsets.Length;
                if (count <= 1 || !(_motion.FrameRate > 0)) return 0;
                return (int)((long)(_simulation.Time * _motion.FrameRate) % count);
            }
        }

        public override void Solve()
        {
            float strength = Math.Clamp(Strength, 0f, 1f);
            if (strength <= 0f) return;
            // Samma andel per delsteg oavsett antal varv: (1 − a)^varv = 1 − Strength.
            int rounds = Math.Max(1, _simulation.SolverIterations);
            float alpha = strength >= 1f ? 1f : 1f - MathF.Pow(1f - strength, 1f / rounds);

            var offsets = Offsets(CurrentFrame);
            float wRoot = _root.InverseMass;
            for (int i = 0; i < _joints.Length; i++)
            {
                var joint = _joints[i];
                float wJoint = joint.InverseMass;
                float wSum = wJoint + wRoot;
                if (wSum <= 0f) continue;
                Vector3 error = offsets[i] - (joint.Position - _root.Position);
                Vector3 correction = error * (alpha / wSum);
                joint.Position += correction * wJoint;
                _root.Position -= correction * wRoot;
            }
        }

        private Vector3[] Offsets(int frame)
        {
            if (_offsets[frame] is { } known) return known;
            var positions = _motion.JointPositions(frame);
            var root = positions[SceneMotion.RootName];
            float scale = (float)_motion.Scale;
            var offsets = new Vector3[_names.Length];
            for (int i = 0; i < _names.Length; i++)
                offsets[i] = positions.TryGetValue(_names[i], out var p) ? (p - root) * scale : _joints[i].Position - _root.Position;
            return _offsets[frame] = offsets;
        }
    }
}

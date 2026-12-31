using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Friktionen där två Verlets, eller en Verlet och en yta, rör vid varandra. Den tar bort glidningen mellan dem, men är högst friktionstalet
    /// gånger trycket. Bara de som har en textur har friktion, se TestCollisions.Install, och det största talet av de två gäller.
    ///
    /// En ensam Verlet får snurra av den, så att den rullar i stället för att bromsas. En som sitter ihop med andra med fasta avstånd kan inte
    /// snurra för sig själv, och då är det i stället det hela som vrids.
    /// </summary>
    public sealed class Friction(Simulation simulation)
    {
        /// <summary>Friktionstalet för en Verlet med textur när inget annat är valt i <see cref="SceneVerlet.Friction"/>, samma som för fotbollen i skriptet Bodies, se <see cref="RollingBall.Friction"/>.</summary>
        public const float Textured = 0.5f;

        /// <summary>Tröghetsmomentet delat med massan och radien i kvadrat, för ett klot.</summary>
        private const float Inertia = 0.4f;

        // Trycket och friktionen hittills i delsteget. Inget minns från ett delsteg till nästa.
        private long _subStep = -1;
        private float _pressed;
        private Vector3 _rubbed;

        /// <summary>Den ena av de två: hur långt den har flyttats i delsteget där de möts, hur mycket den ger efter, och armen från dess mitt dit.</summary>
        /// <param name="Verlet">Verleten, eller null för något som inte kan snurra, som en yta.</param>
        internal readonly record struct Side(Verlet? Verlet, Vector3 Moved, float Give, Vector3 Arm)
        {
            internal Side(Verlet verlet, Vector3 arm) : this(verlet, verlet.InverseMass == 0f ? Vector3.Zero : verlet.Position - verlet.PreviousPosition, verlet.InverseMass, arm) { }

            private bool Rolls => Verlet is { Rolls: true } && Give > 0f && Arm != Vector3.Zero;

            internal Vector3 MovedAt(float h) => Rolls ? Moved + Vector3.Cross(Verlet!.Spin, Arm) * h : Moved;

            internal float GiveAt => Rolls ? Give * (1f + 1f / Inertia) : Give;

            internal void Turn(Vector3 push, float h)
            {
                if (Rolls) Verlet!.Spin += Vector3.Cross(Arm, push * Give) / (Inertia * Arm.LengthSquared() * h);
            }
        }

        /// <summary>
        /// De två har just knuffats isär längs <paramref name="normal"/> med <paramref name="pressed"/>. Ger knuffen som <paramref name="a"/>
        /// ska flyttas med, gånger sin inversa massa, och <paramref name="b"/> lika mycket åt andra hållet. Snurren ändras här.
        /// </summary>
        internal Vector3 Rub(in Side a, in Side b, Vector3 normal, float pressed)
        {
            float coefficient = MathF.Max(a.Verlet?.Friction ?? 0f, b.Verlet?.Friction ?? 0f);
            // En RollingBall räknar sin egen friktion.
            if (coefficient <= 0f || a.Verlet is { IsRollingBall: true } || b.Verlet is { IsRollingBall: true }) return Vector3.Zero;
            if (_subStep != simulation.SubStepNumber) (_subStep, _pressed, _rubbed) = (simulation.SubStepNumber, 0f, Vector3.Zero);
            _pressed += pressed;

            float h = simulation.SubStepLength, give = a.GiveAt + b.GiveAt;
            if (give <= 0f) return Vector3.Zero;
            var slip = a.MovedAt(h) - b.MovedAt(h);
            slip -= normal * Vector3.Dot(slip, normal);
            var total = _rubbed - slip / give;
            float length = total.Length(), most = coefficient * _pressed;
            if (length > most) total *= most / length;
            var push = total - _rubbed;
            _rubbed = total;
            a.Turn(push, h);
            b.Turn(-push, h);
            return push;
        }
    }
}

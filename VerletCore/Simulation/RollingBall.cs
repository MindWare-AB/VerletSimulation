using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Får en Verlet att röra sig som en ihålig boll: den studsar, friktionen får den att snurra och rulla, och rullmotståndet och
    /// luften bromsar den. Utan det här stannar en Verlet mot det den träffar och glider längs det utan motstånd.
    ///
    /// Constraints håller bollen utanför det den träffar, som vanligt. Efter varje delsteg får bollen här den fart som stöten ger,
    /// räknad från farten den kom med. Det den träffar räknas som orubbligt i stöten, men dess egen fart räknas med.
    /// </summary>
    public sealed class RollingBall
    {
        /// <summary>Hur stor del av farten mot en yta som är kvar åt andra hållet efter en studs, 0–1.</summary>
        public float Bounce { get; init; } = 0.65f;

        /// <summary>Friktionstalet: den största friktionen, som del av kraften mot ytan.</summary>
        public float Friction { get; init; } = 0.5f;

        /// <summary>Rullmotståndet, som del av kraften mot ytan.</summary>
        public float RollingResistance { get; init; } = 0.03f;

        /// <summary>Luftmotståndet: inbromsningen är det här talet gånger farten i kvadrat, per meter.</summary>
        public float Drag { get; init; } = 0.013f;

        /// <summary>Under den här farten mot ytan, i m/s, studsar bollen inte, så att den kan ligga still och rulla.</summary>
        private const float MinBounceSpeed = 0.3f;

        /// <summary>Så nära, i meter, räknas som att bollen rör vid något.</summary>
        private const float Touching = 0.001f;

        /// <summary>Tröghetsmomentet delat med massan och radien i kvadrat, för ett tunt skal.</summary>
        private const float Inertia = 2f / 3f;

        public Verlet Ball { get; }

        /// <summary>Hur bollen är vriden sedan start.</summary>
        public Quaternion Rotation { get; private set; } = Quaternion.Identity;

        /// <summary>Hur den snurrar: axeln, och farten i radianer per sekund som längd.</summary>
        public Vector3 Spin { get; private set; }

        private readonly Verlet[] _others;   // det bollen kan stöta i
        private readonly bool[] _isOuter;    // om bollen ligger inuti den, som i skålen
        private readonly Vector3[] _before;  // var de var före delsteget
        private readonly TouchConstraint[] _touches; // ytorna och volymerna den kan stöta i
        private readonly Vector3[][] _cornersBefore; // var deras hörn var före delsteget
        private Vector3 _velocity;           // bollens fart i delsteget, innan constraints löses

        /// <summary>Bollen stöter i det som den har en constraint för inuti, utanför, yta eller volym mot bland <paramref name="constraints"/>.</summary>
        public RollingBall(Verlet ball, IEnumerable<Constraint> constraints)
        {
            Ball = ball;
            ball.IsRollingBall = true;
            var touched = constraints.Where(c => (c is OutsideConstraint && (c.A == ball || c.B == ball)) || (c is InsideConstraint && c.A == ball)).ToList();
            _others = [.. touched.Select(c => c.A == ball ? c.B : c.A)];
            _isOuter = [.. touched.Select(c => c is InsideConstraint)];
            _before = new Vector3[_others.Length];
            _touches = [.. constraints.OfType<TouchConstraint>().Where(c => c.A == ball)];
            _cornersBefore = [.. _touches.Select(c => new Vector3[c.Corners.Count])];
        }

        /// <summary>Vrider bollen, och det den snurrar runt, när det den ligger i vrids.</summary>
        internal void Turn(Quaternion turn)
        {
            Rotation = Quaternion.Normalize(turn * Rotation);
            Spin = Vector3.Transform(Spin, turn);
        }

        /// <summary>Före delsteget, innan något har flyttats.</summary>
        internal void Begin()
        {
            for (int i = 0; i < _others.Length; i++) _before[i] = _others[i].Position;
            for (int i = 0; i < _touches.Length; i++)
                for (int k = 0; k < _cornersBefore[i].Length; k++) _cornersBefore[i][k] = _touches[i].Corners[k].Position;
        }

        /// <summary>När Verlets har flyttats efter sin fart, och innan constraints löses.</summary>
        internal void Moved(float h) => _velocity = (Ball.Position - Ball.PreviousPosition) / h;

        /// <summary>När constraints är lösta: ger bollen farten och snurren efter stötarna.</summary>
        internal void End(float h)
        {
            if (Ball.InverseMass == 0f) return;
            float radius = Ball.Radius;
            var velocity = _velocity / (1f + Drag * _velocity.Length() * h);
            var spin = Spin;
            for (int i = 0; i < _others.Length; i++)
            {
                var other = _others[i];
                float reach = _isOuter[i] ? other.Radius - radius : other.Radius + radius;
                Vector3 away = Ball.Position - other.Position;
                float distance = away.Length();
                if (distance < 1e-6f || (_isOuter[i] ? distance < reach - Touching : distance > reach + Touching)) continue;
                Hit(away / (_isOuter[i] ? -distance : distance), (other.Position - _before[i]) / h);
            }
            for (int i = 0; i < _touches.Length; i++)
                for (int face = 0; face < _touches[i].Faces; face++)
                {
                    var (normal, distance, shares) = _touches[i].Contact(face);
                    if (distance > radius + Touching || normal == Vector3.Zero) continue;
                    var moved = Vector3.Zero;
                    for (int k = 0; k < _cornersBefore[i].Length; k++) moved += shares[k] * (_touches[i].Corners[k].Position - _cornersBefore[i][k]);
                    Hit(normal, moved / h);
                }
            if (!float.IsFinite(velocity.LengthSquared()) || !float.IsFinite(spin.LengthSquared())) return;
            Spin = spin;
            Ball.PreviousPosition = Ball.Position - velocity * h;
            float angle = spin.Length() * h;
            if (angle > 1e-9f)
                Rotation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Normalize(spin), angle) * Rotation);

            // En stöt mot något som rör sig med farten surface. normal är från det mot bollens mitt.
            void Hit(Vector3 normal, Vector3 surface)
            {
                Vector3 toSurface = -radius * normal;

                // Farten där bollen rör vid ytan, sedd från ytan.
                Vector3 slip = velocity + Vector3.Cross(spin, toSurface) - surface;
                float into = -Vector3.Dot(slip, normal);
                if (into <= 0f) return;
                float push = into > MinBounceSpeed ? into * (1f + Bounce) : into;
                velocity += normal * push;

                // Friktionen är så stor att glidningen upphör, men högst Friction gånger stöten.
                slip += normal * into;
                float sliding = slip.Length();
                if (sliding > 1e-6f)
                {
                    Vector3 rub = slip * (-MathF.Min(sliding / (1f + 1f / Inertia), Friction * push) / sliding);
                    velocity += rub;
                    spin += Vector3.Cross(toSurface, rub) / (Inertia * radius * radius);
                }

                float turning = spin.Length();
                if (turning > 1e-6f) spin *= MathF.Max(0f, 1f - RollingResistance * push / (Inertia * radius * turning));
            }
        }
    }
}

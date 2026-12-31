using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Studsen där en Verlet möter något: en annan Verlet, insidan av en skål, en yta eller en volym. Allt räknas på samma sätt. Constrainten eller
    /// krocken håller dem bara isär och säger till med <see cref="Touch"/> att de möts. När alla constraints är lösta i ett delsteg ger Simulation
    /// dem farten efter stöten med <see cref="End"/>, räknad från farten de kom med, eftersom lösningen tar bort den.
    ///
    /// Den första av <paramref name="members"/> är på den ena sidan, och resten tillsammans på den andra: den andra Verleten, eller hörnen i ytan.
    /// Hur mycket den studsar avgör den av dem som studsar minst, se <see cref="Verlet.Bounce"/>. <paramref name="contentsOf"/> ger de Verlets som
    /// har farten för en Verlet med andra inuti sig, eller null för en utan.
    /// </summary>
    internal sealed class Bounce(Simulation simulation, Verlet[] members, Func<Verlet, IReadOnlyList<Verlet>?>? contentsOf = null)
    {
        /// <summary>Hur stor del av farten som är kvar åt andra hållet efter en studs, samma som för fotbollen, se <see cref="RollingBall.Bounce"/>.</summary>
        public const float Default = 0.65f;

        /// <summary>Detsamma för en fast behållare, som skålen. Lägre, så att det som faller i den bara studsar upp lite.</summary>
        public const float Container = 0.5f;

        /// <summary>Under den här farten mot varandra, i m/s, studsar de inte, så att de kan ligga still.</summary>
        public const float MinSpeed = 0.3f;

        /// <summary>Så långt inne i varandra, i meter, räknas de som inne redan från början och inte som en stöt.</summary>
        private const float Overlap = 0.001f;

        private readonly float[] _weights = new float[members.Length]; // 1 för den första, och de andras andelar i punkten där de möts, negativa
        private Vector3 _normal;
        private float _depth; // hur långt inne i varandra de var när de möttes i delsteget
        private long _subStep = -1;

        /// <summary>Verletarna i <paramref name="members"/>, eller null om någon av dem inte studsar, som lederna i en gubbe.</summary>
        public static Bounce? Between(Simulation simulation, Verlet[] members, Func<Verlet, IReadOnlyList<Verlet>?>? contentsOf = null) =>
            members.All(v => v.Bounce > 0f) ? new Bounce(simulation, members, contentsOf) : null;

        /// <summary>
        /// De möts, <paramref name="depth"/> meter inne i varandra. <paramref name="normal"/> är riktningen från de andra mot den första, och
        /// <paramref name="shares"/> de andras andelar i punkten där de möts, som tillsammans är 1.
        /// </summary>
        public void Touch(Vector3 normal, float depth, Vector4 shares)
        {
            _normal = normal;
            _weights[0] = 1f;
            for (int i = 1; i < _weights.Length; i++) _weights[i] = -shares[i - 1];
            if (_subStep == simulation.SubStepNumber) return;
            _subStep = simulation.SubStepNumber;
            _depth = depth;
            simulation.Bounces.Add(this);
        }

        /// <summary>
        /// Ger dem farten efter studsen. Rörelsemängden är densamma före och efter. Låg de i varandra redan före delsteget, som när de har
        /// placerats så i editorn, är flytten isär ingen fart, så att de inte skjuts iväg.
        /// </summary>
        public void End(float h)
        {
            float into = 0f, away = 0f, give = 0f, bounce = float.MaxValue;
            for (int i = 0; i < members.Length; i++)
            {
                if (members[i].IsRollingBall) return; // räknar sina egna studsar
                var (arriving, moved, inverseMass) = MotionOf(members[i], contentsOf);
                into -= _weights[i] * Vector3.Dot(arriving, _normal);
                away += _weights[i] * Vector3.Dot(moved, _normal);
                give += _weights[i] * _weights[i] * inverseMass;
                bounce = MathF.Min(bounce, members[i].Bounce);
            }
            if (give <= 0f) return;
            bool bounces = into > MinSpeed * h, overlapping = _depth - MathF.Max(0f, into) > Overlap;
            float missing = (bounces ? bounce * into : 0f) - away;
            if (!(bounces && missing > 0f || overlapping && missing < 0f)) return;
            for (int i = 0; i < members.Length; i++)
            {
                float inverseMass = MotionOf(members[i], contentsOf).inverseMass;
                if (inverseMass == 0f) continue;
                var change = _normal * (missing / give * _weights[i] * inverseMass);
                if (contentsOf?.Invoke(members[i]) is not { } parts) members[i].PreviousPosition -= change;
                else
                    foreach (var part in parts)
                        if (part.InverseMass > 0f) part.PreviousPosition -= change;
            }
        }

        /// <summary>
        /// Hur långt en Verlet flyttades av sin fart i delsteget innan constraints löstes, hur långt den har flyttats nu, och dess inversa massa. För
        /// en med andra inuti sig medeltalet för dem, efter massan. En tung flyttas inte.
        /// </summary>
        public static (Vector3 arriving, Vector3 moved, float inverseMass) MotionOf(Verlet v, Func<Verlet, IReadOnlyList<Verlet>?>? contentsOf)
        {
            if (contentsOf?.Invoke(v) is not { } parts)
                return v.InverseMass == 0f ? default : (v.Arriving, v.Position - v.PreviousPosition, v.InverseMass);
            float mass = 0f;
            Vector3 arriving = Vector3.Zero, moved = Vector3.Zero;
            foreach (var part in parts)
            {
                if (part.InverseMass == 0f) continue;
                mass += part.Mass;
                arriving += part.Arriving * part.Mass;
                moved += (part.Position - part.PreviousPosition) * part.Mass;
            }
            return mass > 0f ? (arriving / mass, moved / mass, 1f / mass) : default;
        }
    }
}

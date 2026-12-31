using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Basklass för en constraint mellan två Verlets. Solve() flyttar Verlets
    /// direkt (positionsbaserad dynamik) så att villkoret uppfylls.
    /// Korrektionen fördelas efter invers massa, så tyngre Verlets flyttas mindre.
    /// </summary>
    public abstract class Constraint
    {
        public Verlet A { get; }
        public Verlet B { get; }

        /// <summary>Friktionen mellan A och B när de rör vid varandra, eller null när ingen av dem har någon.</summary>
        internal Friction? Friction { get; set; }

        /// <summary>Studsen när A och B möts, eller null när de inte studsar.</summary>
        internal Bounce? Bounce { get; set; }

        /// <summary>
        /// A och B har just knuffats <paramref name="overlap"/> meter längs <paramref name="normal"/>, riktningen från A mot B: friktionen
        /// mellan dem. Armarna går från deras mitt till där de möts.
        /// </summary>
        protected void Rub(Vector3 normal, float overlap, Vector3 armA, Vector3 armB)
        {
            float give = A.InverseMass + B.InverseMass;
            if (Friction == null || give <= 0f) return;
            var push = Friction.Rub(new Friction.Side(A, armA), new Friction.Side(B, armB), normal, overlap / give);
            A.Position += push * A.InverseMass;
            B.Position -= push * B.InverseMass;
        }

        protected Constraint(Verlet a, Verlet b)
        {
            A = a;
            B = b;
        }

        /// <summary>
        /// Hur en knuff löses när A, B eller ett hörn har andra Verlets inuti sig, som ska följa med, eller null när ingen har det. Lika för alla
        /// sorters constraints. TestCollisions sätter den i simuleringen, och Constraint > Iterate i editorn.
        /// </summary>
        public Action<Action>? Carrying { get; set; }

        /// <summary>Flyttar Verlets så att villkoret uppfylls, tillsammans med det som ligger inuti dem, se <see cref="Carrying"/>.</summary>
        public void Solve()
        {
            if (Carrying != null) Carrying(Move);
            else Move();
        }

        /// <summary>Flyttar de Verlets som villkoret gäller så att det uppfylls.</summary>
        protected abstract void Move();

        /// <summary>Hur långt från uppfyllt villkoret är just nu, i meter, eller 0. Constraint > Iterate i editorn slutar när det är litet nog för alla.</summary>
        public virtual float Error => 0f;

        /// <summary>
        /// Flyttar A och B längs normalen (riktning från A mot B) så att avståndet ändras med <paramref name="error"/>.
        /// Positivt error = avståndet ska öka.
        /// </summary>
        protected void ApplyCorrection(Vector3 normal, float error)
        {
            float wA = A.InverseMass;
            float wB = B.InverseMass;
            float wSum = wA + wB;
            if (wSum <= 0f) return;

            Vector3 correction = normal * (error / wSum);
            A.Position -= correction * wA;
            B.Position += correction * wB;
        }

        /// <summary>Riktning och avstånd från A till B. Ger en godtycklig riktning om de ligger exakt på varandra.</summary>
        protected (Vector3 normal, float distance) Separation()
        {
            Vector3 delta = B.Position - A.Position;
            float distance = delta.Length();
            Vector3 normal = distance > 1e-6f ? delta / distance : Vector3.UnitY;
            return (normal, distance);
        }
    }
}

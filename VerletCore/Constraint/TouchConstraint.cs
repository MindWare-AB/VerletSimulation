using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// A stannar mot en yta eller en volym mellan hörnen <paramref name="corners"/>, med sin egen yta mot den, och studsar. Var de möts säger
    /// <see cref="Contact"/>, i <see cref="SurfaceConstraint"/>, <see cref="VolumeInsideConstraint"/> och <see cref="VolumeOutsideConstraint"/>.
    /// B är det första hörnet.
    ///
    /// Constrainten håller bara A på rätt sida. Studsen räknas som alla andra, se <see cref="VerletCore.Bounce"/>.
    /// </summary>
    public abstract class TouchConstraint(Verlet a, IReadOnlyList<Verlet> corners) : Constraint(a, corners[0])
    {
        public IReadOnlyList<Verlet> Corners { get; } = corners;

        /// <summary>Hur många ytor A kan röra vid på en gång.</summary>
        public virtual int Faces => 1;

        /// <summary>
        /// Var A är mot en av ytorna: riktningen från ytan dit A ska vara, avståndet från ytan till A:s mitt åt det hållet, negativt om mitten är
        /// på fel sida, och hörnens andelar i punkten där de möts, som tillsammans är 1. Riktningen är noll om det inte finns någon yta.
        /// </summary>
        public abstract (Vector3 normal, float distance, Vector4 shares) Contact(int face);

        /// <summary>Samma constraint för en annan Verlet.</summary>
        internal abstract TouchConstraint For(Verlet a);

        /// <summary>De Verlets som har farten för en Verlet med andra inuti sig, eller null för en utan, se TestCollisions.</summary>
        internal Func<Verlet, IReadOnlyList<Verlet>?>? ContentsOf { get; set; }

        /// <summary>Hur mycket A är på fel sida, i meter, eller noll.</summary>
        public override float Error
        {
            get
            {
                float worst = 0f;
                for (int face = 0; face < Faces; face++)
                    if (Contact(face) is var (normal, distance, _) && normal != Vector3.Zero) worst = MathF.Max(worst, A.Radius - distance);
                return worst;
            }
        }

        /// <summary>Friktionen mot varje yta, eller null när A inte har någon.</summary>
        internal Friction[]? Frictions { get; set; }

        /// <summary>Studsen mot varje yta, eller null när A inte studsar.</summary>
        internal Bounce[]? Bounces { get; set; }

        /// <summary>Var en Verlet var före delsteget. En tung flyttas inte av simuleringen, och har ingen förra position att räkna med.</summary>
        protected static Vector3 Before(Verlet v) => v.InverseMass == 0f ? v.Position : v.PreviousPosition;

        /// <summary>Knuffar A och hörnen åt var sitt håll. Hörnen delar på knuffen efter hur nära A de är, så att de börjar rotera när de träffas långt från mitten.</summary>
        protected override void Move()
        {
            for (int face = 0; face < Faces; face++)
            {
                var (normal, distance, shares) = Contact(face);
                float error = A.Radius - distance;
                if (error <= 0f || normal == Vector3.Zero) continue;
                float sum = A.InverseMass;
                for (int i = 0; i < Corners.Count; i++) sum += shares[i] * shares[i] * Corners[i].InverseMass;
                if (sum <= 0f) continue;
                Bounces?[face].Touch(normal, error, shares);
                var push = normal * (error / sum);
                A.Position += push * A.InverseMass;
                for (int i = 0; i < Corners.Count; i++) Corners[i].Position -= push * (shares[i] * Corners[i].InverseMass);
                if (Frictions == null) continue;

                var surface = Vector3.Zero;
                for (int i = 0; i < Corners.Count; i++) surface += shares[i] * Bounce.MotionOf(Corners[i], ContentsOf).moved;
                var rub = Frictions[face].Rub(new Friction.Side(A, normal * -A.Radius), new Friction.Side(null, surface, sum - A.InverseMass, Vector3.Zero), normal, error / sum);
                A.Position += rub * A.InverseMass;
                for (int i = 0; i < Corners.Count; i++) Corners[i].Position -= rub * (shares[i] * Corners[i].InverseMass);
            }
        }
    }
}

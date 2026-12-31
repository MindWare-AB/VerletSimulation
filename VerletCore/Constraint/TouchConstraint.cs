using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// A stannar mot en yta eller en volym mellan hörnen <paramref name="corners"/>, med sin egen yta mot den, och studsar. Var de möts säger
    /// <see cref="Contact"/>, i <see cref="SurfaceConstraint"/>, <see cref="VolumeInsideConstraint"/> och <see cref="VolumeOutsideConstraint"/>.
    /// B är det första hörnet.
    ///
    /// Solve håller bara A på rätt sida. Studsen ger Simulation efter varje delsteg, med <see cref="Begin"/> och <see cref="End"/>, räknad från
    /// farten A kom med, eftersom Solve tar bort den.
    /// </summary>
    public abstract class TouchConstraint(Verlet a, IReadOnlyList<Verlet> corners, float bounce) : Constraint(a, corners[0])
    {
        /// <summary>Studsen hos en vanlig Verlet, samma som för fotbollen, se <see cref="RollingBall.Bounce"/>.</summary>
        public const float DefaultBounce = 0.65f;

        /// <summary>Under den här farten mot ytan, i m/s, studsar A inte, så att den kan ligga still.</summary>
        private const float MinBounceSpeed = 0.3f;

        /// <summary>Så långt inne i en yta, i meter, räknas A som inne redan från början och inte som en stöt.</summary>
        private const float Overlap = 0.001f;

        public IReadOnlyList<Verlet> Corners { get; } = corners;

        /// <summary>Hur stor del av farten mot ytan som är kvar åt andra hållet efter en studs, 0–1.</summary>
        public float Bounce { get; } = bounce;

        /// <summary>Hur många ytor A kan röra vid på en gång.</summary>
        public virtual int Faces => 1;

        /// <summary>
        /// Var A är mot en av ytorna: riktningen från ytan dit A ska vara, avståndet från ytan till A:s mitt åt det hållet, negativt om mitten är
        /// på fel sida, och hörnens andelar i punkten där de möts, som tillsammans är 1. Riktningen är noll om det inte finns någon yta.
        /// </summary>
        public abstract (Vector3 normal, float distance, Vector4 shares) Contact(int face);

        /// <summary>Samma constraint för en annan Verlet, med en annan studs.</summary>
        internal abstract TouchConstraint For(Verlet a, float bounce);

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

        // A och hörnen: hur långt de flyttades av sin fart i delsteget, och stöten mot varje yta i det, om det blev någon.
        private readonly Vector3[] _moved = new Vector3[1 + corners.Count];
        private (Vector3 normal, Vector4 shares)[]? _hits;
        private readonly HashSet<int> _overlapping = []; // ytorna som A redan låg inne i före delsteget

        /// <summary>Var en Verlet var före delsteget. En tung flyttas inte av simuleringen, och har ingen förra position att räkna med.</summary>
        protected static Vector3 Before(Verlet v) => v.InverseMass == 0f ? v.Position : v.PreviousPosition;

        /// <summary>Knuffar A och hörnen åt var sitt håll. Hörnen delar på knuffen efter hur nära A de är, så att de börjar rotera när de träffas långt från mitten.</summary>
        protected override void Move()
        {
            _hits ??= new (Vector3, Vector4)[Faces];
            for (int face = 0; face < _hits.Length; face++)
            {
                var (normal, distance, shares) = Contact(face);
                float error = A.Radius - distance;
                if (error <= 0f || normal == Vector3.Zero) continue;
                float sum = A.InverseMass;
                for (int i = 0; i < Corners.Count; i++) sum += shares[i] * shares[i] * Corners[i].InverseMass;
                if (sum <= 0f) continue;
                _hits[face] = (normal, shares);
                var push = normal * (error / sum);
                A.Position += push * A.InverseMass;
                for (int i = 0; i < Corners.Count; i++) Corners[i].Position -= push * (shares[i] * Corners[i].InverseMass);
                if (Frictions == null) continue;

                var surface = Vector3.Zero;
                for (int i = 0; i < Corners.Count; i++) surface += shares[i] * Motion(Corners[i]).moved;
                var rub = Frictions[face].Rub(new Friction.Side(A, normal * -A.Radius), new Friction.Side(null, surface, sum - A.InverseMass, Vector3.Zero), normal, error / sum);
                A.Position += rub * A.InverseMass;
                for (int i = 0; i < Corners.Count; i++) Corners[i].Position -= rub * (shares[i] * Corners[i].InverseMass);
            }
        }

        /// <summary>De Verlets som får farten när <paramref name="v"/> studsar: den själv, eller allt som rör sig inuti en sammansatt.</summary>
        private IReadOnlyList<Verlet> PartsOf(Verlet v) => ContentsOf?.Invoke(v) ?? [v];

        private Verlet Member(int i) => i == 0 ? A : Corners[i - 1];

        /// <summary>Hur långt en Verlet har flyttats i delsteget, för en sammansatt i medeltal efter massan, och dess inversa massa.</summary>
        private (Vector3 moved, float inverseMass) Motion(Verlet v)
        {
            float mass = 0f;
            var total = Vector3.Zero;
            foreach (var part in PartsOf(v))
            {
                if (part.InverseMass == 0f) continue;
                mass += part.Mass;
                total += (part.Position - part.PreviousPosition) * part.Mass;
            }
            return mass > 0f ? (total / mass, 1f / mass) : (Vector3.Zero, 0f);
        }

        /// <summary>När Verlets har flyttats efter sin fart, och innan constraints löses.</summary>
        internal void Begin()
        {
            if (_hits != null) Array.Clear(_hits);
            for (int i = 0; i < _moved.Length; i++) _moved[i] = Motion(Member(i)).moved;
            _overlapping.Clear();
            for (int face = 0; face < Faces; face++)
            {
                var (normal, distance, shares) = Contact(face);
                if (A.Radius - distance <= Overlap || normal == Vector3.Zero) continue;
                var closing = -_moved[0];
                for (int i = 0; i < Corners.Count; i++) closing += shares[i] * _moved[i + 1];
                if (A.Radius - distance - MathF.Max(0f, Vector3.Dot(closing, normal)) > Overlap) _overlapping.Add(face);
            }
        }

        /// <summary>
        /// När constraints är lösta: ger A och hörnen farten efter studsen. Rörelsemängden är densamma före och efter. Låg A inne i ytan redan
        /// före delsteget, som när den har placerats där i editorn, är flytten ut ingen fart, så att den inte skjuts iväg.
        /// </summary>
        internal void End(float h)
        {
            if (_hits == null) return;
            Span<float> weights = stackalloc float[_moved.Length], inverse = stackalloc float[_moved.Length];
            for (int face = 0; face < _hits.Length; face++)
            {
                var (normal, shares) = _hits[face];
                if (normal == Vector3.Zero) continue;
                float into = 0f, away = 0f, sum = 0f;
                for (int i = 0; i < weights.Length; i++)
                {
                    weights[i] = i == 0 ? 1f : -shares[i - 1];
                    var (moved, inverseMass) = Motion(Member(i));
                    into -= weights[i] * Vector3.Dot(_moved[i], normal);
                    away += weights[i] * Vector3.Dot(moved, normal);
                    sum += weights[i] * weights[i] * inverseMass;
                    inverse[i] = inverseMass;
                }
                bool bounces = into > MinBounceSpeed * h;
                float missing = (bounces ? Bounce * into : 0f) - away;
                if (sum <= 0f || !(bounces && missing > 0f || _overlapping.Contains(face) && missing < 0f)) continue;
                for (int i = 0; i < weights.Length; i++)
                {
                    if (inverse[i] == 0f) continue;
                    var change = normal * (missing / sum * weights[i] * inverse[i]);
                    foreach (var part in PartsOf(Member(i)))
                        if (part.InverseMass > 0f) part.PreviousPosition -= change;
                }
            }
        }
    }
}

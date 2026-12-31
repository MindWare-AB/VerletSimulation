using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// A (Inner) ska ligga helt inuti B (Outer). Med en <see cref="Bounce"/> studsar den mot insidan av en fast behållare, som skålen: Solve
    /// håller bara A på plats, och Simulation ger den farten efter varje delsteg, med <see cref="Begin"/> och <see cref="End"/>.
    /// </summary>
    public class InsideConstraint : Constraint
    {
        public Verlet Inner => A;
        public Verlet Outer => B;

        /// <summary>Studsen mot en fast behållare, som skålen. Lägre än mot en yta (TouchConstraint.DefaultBounce), så att det som faller bara studsar upp lite.</summary>
        public const float ContainerBounce = 0.5f;

        /// <summary>Under den här farten mot insidan, i m/s, studsar A inte, så att den kan ligga still.</summary>
        private const float MinBounceSpeed = 0.3f;

        /// <summary>Hur stor del av farten mot insidan som är kvar åt andra hållet efter en studs, 0–1. B ska vara fast.</summary>
        public float Bounce { get; set; }

        private Vector3 _arriving; // förflyttningen i delsteget innan constraints löstes
        private bool _touched;

        public InsideConstraint(Verlet inner, Verlet outer) : base(inner, outer) { }

        /// <summary>Innan constraints löses i ett delsteg: minns farten som A kommer med.</summary>
        internal void Begin()
        {
            _arriving = A.Position - A.PreviousPosition;
            _touched = false;
        }

        /// <summary>När constraints är lösta i ett delsteg med längden <paramref name="h"/>: ger A farten efter studsen, om den nådde insidan.</summary>
        internal void End(float h)
        {
            if (!_touched || A.InverseMass == 0f) return;
            var offset = A.Position - B.Position;
            float distance = offset.Length();
            if (distance < 1e-6f) return;
            var outward = offset / distance;
            float into = Vector3.Dot(_arriving, outward);
            if (into <= MinBounceSpeed * h) return;
            float missing = Bounce * into + Vector3.Dot(A.Position - A.PreviousPosition, outward);
            if (missing > 0f) A.PreviousPosition += outward * missing;
        }

        public override float Error => MathF.Max(0f, Vector3.Distance(A.Position, B.Position) + A.Radius - B.Radius);

        protected override void Move()
        {
            float maxDistance = Outer.Radius - Inner.Radius;
            // Snabbt test utan kvadratrot: redan innanför, inget att göra.
            if (Vector3.DistanceSquared(A.Position, B.Position) <= maxDistance * maxDistance) return;

            _touched = true;
            var (normal, distance) = Separation();
            ApplyCorrection(normal, maxDistance - distance); // negativt: dra ihop
            Rub(normal, distance - maxDistance, normal * -Inner.Radius, normal * -Outer.Radius); // de möts på andra sidan om Inner
        }
    }
}

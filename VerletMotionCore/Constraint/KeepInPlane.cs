using System.Numerics;

namespace VerletMotionCore
{
    /// <summary>
    /// Håller en kropps Verlets i planet z = 0, så att simuleringen sker i 2D: varje gång den löses sätts z till 0,
    /// både i positionen och i förra positionen, så att ingen hastighet i z-led finns kvar. Används för en kropp vars
    /// rörelse ligger i planet (<see cref="SceneMotion.Planar"/>); vinklar, kollisioner och avrundning skulle annars
    /// långsamt föra ut den ur planet. Den löses sist i varje varv, så att den har sista ordet. A och B är bara den
    /// första Verleten; constrainten gäller alla i <see cref="Verlets"/>. Tunga Verlets flyttas inte.
    /// </summary>
    public sealed class KeepInPlane : Constraint
    {
        /// <summary>Verlets som hålls i planet.</summary>
        public IReadOnlyList<Verlet> Verlets { get; }

        public KeepInPlane(IReadOnlyList<Verlet> verlets) : base(verlets[0], verlets[0]) => Verlets = verlets;

        public override void Solve()
        {
            foreach (var v in Verlets)
            {
                if (v.IsPinned) continue;
                if (v.Position.Z != 0f) v.Position = v.Position with { Z = 0f };
                if (v.PreviousPosition.Z != 0f) v.PreviousPosition = v.PreviousPosition with { Z = 0f };
            }
        }
    }
}

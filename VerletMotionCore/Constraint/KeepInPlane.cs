using System.Numerics;

namespace VerletMotionCore
{
    /// <summary>
    /// Håller en kropps Verlets i ett plan med samma z (<see cref="Z"/>), så att simuleringen sker i 2D: varje gång den
    /// löses sätts z till planets, både i positionen och i förra positionen, så att ingen hastighet i z-led finns kvar. Används för en kropp vars
    /// rörelse ligger i planet (<see cref="SceneMotion.Planar"/>); vinklar, kollisioner och avrundning skulle annars
    /// långsamt föra ut den ur planet. Den löses sist i varje varv, så att den har sista ordet. A och B är bara den
    /// första Verleten; constrainten gäller alla i <see cref="Verlets"/>. Tunga Verlets flyttas inte.
    /// </summary>
    public sealed class KeepInPlane : Constraint
    {
        /// <summary>Verlets som hålls i planet.</summary>
        public IReadOnlyList<Verlet> Verlets { get; }

        /// <summary>
        /// Planets z: där kroppen står när simuleringen byggs. Förut var det alltid 0, och en kropp som stod på ett annat
        /// djup flyttades dit när testet startade och gick förbi det den stod framför i stället för att stöta i det.
        /// </summary>
        public float Z { get; }

        public KeepInPlane(IReadOnlyList<Verlet> verlets, float z) : base(verlets[0], verlets[0])
        {
            Verlets = verlets;
            Z = z;
        }

        public override void Solve()
        {
            foreach (var v in Verlets)
            {
                if (v.IsPinned) continue;
                if (v.Position.Z != Z) v.Position = v.Position with { Z = Z };
                if (v.PreviousPosition.Z != Z) v.PreviousPosition = v.PreviousPosition with { Z = Z };
            }
        }
    }
}

using System.Numerics;

namespace VerletMotionCore
{
    /// <summary>
    /// Låser alla Verlets i en simulering till planet x = 0, så att den och kollisionerna sker helt i 2D, i
    /// planet som sidvyn visar: z åt höger och y uppåt. Kameran i sidvyn tittar längs x-axeln, så x är djupled, det
    /// som inte syns. Position, förra position och hastighet får x = 0, så att ingen Verlet får fart in i bilden.
    /// Som constraint läggs den efter dragningen mot rörelsen och före kollisionerna, så att kollisionerna räknas i
    /// planet; <see cref="Flatten"/> används också efter varje steg och när en kropp läses in.
    /// </summary>
    public sealed class DepthLock : Constraint
    {
        private readonly Verlet[] _verlets;

        /// <param name="verlets">Verlets som låses, normalt alla i simuleringen med sina inre.</param>
        public DepthLock(IReadOnlyList<Verlet> verlets) : base(verlets[0], verlets[0])
        {
            _verlets = [.. verlets];
        }

        public override void Solve()
        {
            foreach (var verlet in _verlets) Flatten(verlet);
        }

        /// <summary>Ställer en Verlet i planet x = 0: position, förra position och hastighet.</summary>
        public static void Flatten(Verlet verlet)
        {
            verlet.Position = Flat(verlet.Position);
            verlet.PreviousPosition = Flat(verlet.PreviousPosition);
            verlet.Velocity = Flat(verlet.Velocity);
        }

        /// <summary>En punkt eller riktning i planet x = 0.</summary>
        public static Vector3 Flat(Vector3 v) => new(0f, v.Y, v.Z);
    }
}

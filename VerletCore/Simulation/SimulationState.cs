using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Ett sparat tillstånd för en <see cref="Simulation"/>: tiden, längden på senaste delsteget och varje Verlets
    /// position, förra position, hastighet, snurr och om den är tung. Det räcker för att fortsätta exakt därifrån, eftersom
    /// constraints inte sparar något mellan stegen. Skapas med <see cref="Simulation.SaveState"/> och används med
    /// <see cref="Simulation.RestoreState"/>.
    /// </summary>
    public sealed class SimulationState
    {
        internal SimulationState(double time, float lastSubStep, Verlet[] verlets)
        {
            Time = time;
            LastSubStep = lastSubStep;
            Verlets = verlets;
            Positions = [.. verlets.Select(v => v.Position)];
            PreviousPositions = [.. verlets.Select(v => v.PreviousPosition)];
            Velocities = [.. verlets.Select(v => v.Velocity)];
            Pinned = [.. verlets.Select(v => v.IsPinned)];
            Spins = [.. verlets.Select(v => v.Spin)];
        }

        /// <summary>Simuleringens tid i sekunder.</summary>
        public double Time { get; }

        internal float LastSubStep { get; }
        internal Verlet[] Verlets { get; }
        internal Vector3[] Positions { get; }
        internal Vector3[] PreviousPositions { get; }
        internal Vector3[] Velocities { get; }
        internal bool[] Pinned { get; }
        internal Vector3[] Spins { get; }
    }
}

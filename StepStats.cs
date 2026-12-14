using System.Diagnostics;
using System.Numerics;

namespace VerletSimulation
{
    /// <summary>
    /// Vad ett fysiksteg kostade. Kollisioner är constraints för utanför, och övriga constraints är resten.
    /// Integrering är att flytta Verlets med hastighet och gravitation och räkna fram hastigheten efteråt.
    /// </summary>
    public sealed class StepStats
    {
        public double TotalMs { get; init; }
        public double IntegrationMs { get; init; }
        public double CollisionMs { get; init; }
        public double ConstraintMs { get; init; }
        public int VerletCount { get; init; }

        /// <summary>Constraints som inte är kollisioner, t.ex. fast avstånd, inuti och vinkel.</summary>
        public int ConstraintCount { get; init; }

        /// <summary>Kollisionspar: constraints för utanför.</summary>
        public int CollisionCount { get; init; }

        /// <summary>Test mellan två kroppars yttre ringar i steget, för kroppar i samma eller angränsande rutor i rutnätet.</summary>
        public long RingTests { get; init; }

        /// <summary>Kollisionstester mellan två Verlets i steget: bara för kroppar vars yttre ringar överlappar.</summary>
        public long CollisionTests { get; init; }
    }
}

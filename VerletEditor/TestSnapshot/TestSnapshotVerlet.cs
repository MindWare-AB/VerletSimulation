namespace VerletEditor
{
    /// <summary>En Verlet i ett sparat testfönsters simulering: position, förra position och hastighet i meter, och om den är tung.</summary>
    public sealed class TestSnapshotVerlet
    {
        /// <summary>Positionen, x, y och z.</summary>
        public float[] Position { get; set; } = [0, 0, 0];

        /// <summary>Positionen i början av senaste delsteget.</summary>
        public float[] PreviousPosition { get; set; } = [0, 0, 0];

        /// <summary>Hastigheten i m/s, som simuleringen räknade fram efter senaste delsteget.</summary>
        public float[] Velocity { get; set; } = [0, 0, 0];

        /// <summary>Om Verleten är tung, alltså aldrig flyttas.</summary>
        public bool Heavy { get; set; }
    }
}

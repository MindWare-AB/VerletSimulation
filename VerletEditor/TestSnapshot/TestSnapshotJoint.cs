namespace VerletEditor
{
    /// <summary>En led i ett sparat testfönster: namnet i rörelsen, positionen och förra positionen i meter.</summary>
    public sealed class TestSnapshotJoint
    {
        public string Name { get; set; } = "";

        /// <summary>Positionen, x, y och z.</summary>
        public float[] Position { get; set; } = [0, 0, 0];

        /// <summary>
        /// Positionen i början av senaste delsteget. Skillnaden mot <see cref="Position"/> är ledens hastighet,
        /// så att simuleringen kan fortsätta exakt därifrån.
        /// </summary>
        public float[] PreviousPosition { get; set; } = [0, 0, 0];

        /// <summary>Om leden är låst (tung), som roten med Test > Lock Root.</summary>
        public bool Heavy { get; set; }
    }
}

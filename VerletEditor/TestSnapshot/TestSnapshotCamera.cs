namespace VerletEditor
{
    /// <summary>
    /// Kameran i ett sparat testfönster. Den kretsar kring fokuspunkten: <see cref="Yaw"/> och <see cref="Pitch"/>
    /// i grader och <see cref="Distance"/> i meter. <see cref="Eye"/> är där den står, bara för den som läser filen.
    /// </summary>
    public sealed class TestSnapshotCamera
    {
        /// <summary>Fokuspunkten, x, y och z.</summary>
        public float[] Target { get; set; } = [0, 0, 0];

        /// <summary>Där kameran står, x, y och z. Räknas fram ur de andra och läses inte in.</summary>
        public float[] Eye { get; set; } = [0, 0, 0];

        /// <summary>Vridningen kring den lodräta axeln.</summary>
        public double Yaw { get; set; }

        /// <summary>Vinkeln ovanför vågplanet.</summary>
        public double Pitch { get; set; }

        /// <summary>Avståndet till fokuspunkten.</summary>
        public float Distance { get; set; }

        /// <summary>Det minsta och största avstånd som zoomningen tillåter.</summary>
        public float MinDistance { get; set; }

        public float MaxDistance { get; set; }

        /// <summary>Det lodräta synfältet.</summary>
        public double FieldOfViewDegrees { get; set; }
    }
}

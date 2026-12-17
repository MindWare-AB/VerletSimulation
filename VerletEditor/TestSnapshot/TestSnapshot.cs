namespace VerletEditor
{
    /// <summary>
    /// Allt som behövs för att återskapa rörelsen i ett testfönster: rörelsefilerna, var i rörelsen den är,
    /// kroppens position, riktning och leder, skålen, kameran och simuleringens inställningar. Sparas i scenfilen med
    /// File > Save Body och Save As, i fältet "tests", ett för varje öppet testfönster, och File > Open öppnar ett
    /// testfönster för vart och ett, i exakt samma tillstånd. Längder i meter och vinklar i grader.
    /// </summary>
    public sealed class TestSnapshot
    {
        // ---- Rörelsen ----

        /// <summary>Skelettfilen (asf).</summary>
        public string SkeletonFile { get; set; } = "";

        /// <summary>Rörelsefilen (amc), tom i viloställningen.</summary>
        public string MotionFile { get; set; } = "";

        /// <summary>Skelettfilens fullständiga sökväg, som File > Open läser den från.</summary>
        public string SkeletonPath { get; set; } = "";

        /// <summary>Rörelsefilens fullständiga sökväg, tom i viloställningen.</summary>
        public string MotionPath { get; set; } = "";

        /// <summary>True för Test > Rest Pose, där kroppen dras mot skelettets viloställning.</summary>
        public bool RestPose { get; set; }

        /// <summary>Bildrutor per sekund i rörelsefilen.</summary>
        public double FrameRate { get; set; }

        /// <summary>Antalet bildrutor i filen, alltså i varje varv.</summary>
        public int FrameCount { get; set; }

        /// <summary>Skalan från filens enhet till meter.</summary>
        public double Scale { get; set; }

        // ---- Var i rörelsen ----

        /// <summary>Simuleringens tid i sekunder.</summary>
        public double Time { get; set; }

        /// <summary>Längden på simuleringens senaste delsteg, i sekunder, så att hastigheten behålls i nästa steg.</summary>
        public float LastSubStep { get; set; }

        /// <summary>
        /// Om testet hade startats, med Test > Iterate Body, Next eller Previous. Annars har kroppen inte lyfts in i skålen
        /// än, och det görs när det startas.
        /// </summary>
        public bool Started { get; set; }

        /// <summary>Hur många bildrutor som har spelats sedan start; negativt om Previous har backat förbi starten.</summary>
        public long PlayedFrames { get; set; }

        /// <summary>Bildrutan i varvet, räknad från 1, som i testfönstret.</summary>
        public int Frame { get; set; }

        /// <summary>Bildrutans nummer i rörelsefilen.</summary>
        public int FrameNumber { get; set; }

        /// <summary>Varvet, räknat från 1, som i testfönstret.</summary>
        public long Loop { get; set; }

        /// <summary>Hur mycket varje varv vrids kring den lodräta axeln.</summary>
        public double TurnPerLoopDegrees { get; set; }

        // ---- Kroppen ----

        /// <summary>Rot-Verletens position, x, y och z.</summary>
        public float[] RootPosition { get; set; } = [0, 0, 0];

        /// <summary>
        /// Kroppens riktning kring den lodräta axeln: vinkeln från z-axeln mot x-axeln för riktningen framåt,
        /// vinkelrätt mot linjen från höger till vänster höft. 0 är rakt mot +z och 90 rakt mot +x.
        /// </summary>
        public double HeadingDegrees { get; set; }

        /// <summary>Riktningen framåt som en vågrät enhetsvektor, x, y och z.</summary>
        public float[] Forward { get; set; } = [0, 0, 1];

        /// <summary>Varje led, roten först.</summary>
        public List<TestSnapshotJoint> Joints { get; set; } = [];

        /// <summary>
        /// Alla Verlets i simuleringen, i dess ordning, inre efter sin yttre: lederna, ringen runt kroppen, skålen
        /// och scenens övriga, så att allt fortsätter exakt därifrån.
        /// </summary>
        public List<TestSnapshotVerlet> Verlets { get; set; } = [];

        /// <summary>
        /// Scenen som testfönstret byggdes av, före skålen och kroppen, i editorns format. File > Open bygger
        /// testfönstret av den, så att det får samma Verlets i samma ordning.
        /// </summary>
        public System.Text.Json.Nodes.JsonNode? Scene { get; set; }

        // ---- Kameran ----

        /// <summary>
        /// Kamerans läge i testfönstret när det sparades. File > Open använder det inte, utan riktar kameran mot
        /// kroppen; det finns kvar för den som läser filen.
        /// </summary>
        public TestSnapshotCamera? Camera { get; set; }

        // ---- Skålen ----

        /// <summary>Skålens mitt, x, y och z.</summary>
        public float[] BowlCenter { get; set; } = [0, 0, 0];

        /// <summary>Skålens radie.</summary>
        public float BowlRadius { get; set; }

        // ---- Inställningar ----

        /// <summary>Gravitationen, x, y och z, i m/s².</summary>
        public float[] Gravity { get; set; } = [0, 0, 0];

        /// <summary>Delsteg per steg.</summary>
        public int SubSteps { get; set; }

        /// <summary>Hur många varv alla constraints löses i varje delsteg.</summary>
        public int SolverIterations { get; set; }

        /// <summary>Test > Motion Strength: andel av avståndet till målet per delsteg, från 0 till 1.</summary>
        public float MotionStrength { get; set; }

        /// <summary>Test > Lock Root: om roten är låst.</summary>
        public bool LockRoot { get; set; }

        /// <summary>Om simuleringen gick när scenen sparades.</summary>
        public bool Running { get; set; }

        /// <summary>Om Test > Step var aktivt när scenen sparades.</summary>
        public bool Stepping { get; set; }
    }
}

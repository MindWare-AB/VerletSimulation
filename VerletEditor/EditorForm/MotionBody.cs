namespace VerletEditor
{
    public partial class EditorForm
    {
        /// <summary>
        /// En kropp ur en rörelse, i ställningen i första bildrutan: lederna, benen, stagen och vinklarna vid lederna.
        /// Stagen är fasta avstånd utöver benen, som gör bålen och bäckenet stela; se <see cref="BracesFor"/>.
        /// </summary>
        private sealed record MotionBody(SceneMotion Motion,
                                         List<(string name, System.Numerics.Vector3 position, Color color)> Joints,
                                         List<(string a, string b)> Bones,
                                         List<(string a, string b)> Braces,
                                         List<MotionAngle> Angles)
        {
            /// <summary>Massan för varje led, så att hela kroppen väger <see cref="MotionTotalMass"/>.</summary>
            public float JointMass => MotionTotalMass / Joints.Count;

            /// <summary>Skelettfilen (asf) som kroppen lästes från, med fullständig sökväg.</summary>
            public string SkeletonPath { get; init; } = "";

            /// <summary>Rörelsefilen (amc) som kroppen lästes från, med fullständig sökväg, eller null i viloställningen.</summary>
            public string? MotionPath { get; init; }
        }

        // Bålens fyrkant, med hörnen i ordning runt den: vänster höft, höger höft, höger axel och vänster axel.
        private static readonly string[] TorsoCorners = ["lhipjoint", "rhipjoint", "rclavicle", "lclavicle"];

        // Trianglar som låses: bäckenet (roten och höfterna) och skuldrorna (bröstkorgen och axlarna).
        private static readonly string[][] BracedTriangles =
        [
            [SceneMotion.RootName, "lhipjoint", "rhipjoint"],
            ["thorax", "lclavicle", "rclavicle"],
        ];

        /// <summary>
        /// Stagen i en kropp: fasta avstånd som inte är ben. Bålens fyrkant får sina fyra sidor och båda
        /// diagonalerna mellan motstående hörn, och bäckenet och skuldrorna låses som trianglar. Ett par som
        /// redan är ett ben, eller som redan finns, läggs inte till igen. En fyrkant eller triangel vars leder
        /// inte alla finns i skelettet hoppas över, så att andra skelett än CMU:s fortfarande går att läsa.
        /// </summary>
        private static List<(string a, string b)> BracesFor(IEnumerable<string> jointNames, IEnumerable<(string a, string b)> bones)
        {
            var names = jointNames.ToHashSet();
            var taken = new HashSet<(string, string)>();
            static (string, string) Key(string a, string b) => string.CompareOrdinal(a, b) < 0 ? (a, b) : (b, a);
            foreach (var (a, b) in bones) taken.Add(Key(a, b));

            var braces = new List<(string a, string b)>();
            void Add(string a, string b)
            {
                if (taken.Add(Key(a, b))) braces.Add((a, b));
            }

            if (TorsoCorners.All(names.Contains))
            {
                for (int i = 0; i < 4; i++) Add(TorsoCorners[i], TorsoCorners[(i + 1) % 4]);
                Add(TorsoCorners[0], TorsoCorners[2]);
                Add(TorsoCorners[1], TorsoCorners[3]);
            }
            foreach (var triangle in BracedTriangles.Where(t => t.All(names.Contains)))
                for (int i = 0; i < 3; i++) Add(triangle[i], triangle[(i + 1) % 3]);
            return braces;
        }
    }
}

using System.Drawing;
using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// En kropp ur en rörelse, i ställningen i första bildrutan: lederna, benen, stagen och vinklarna vid lederna.
    /// Stagen är fasta avstånd utöver benen, som gör bålen och bäckenet stela; se <see cref="BracesFor"/>.
    /// Byggs av <see cref="FromMotion"/>, både när VerletEditor läser en rörelse och när VerletSimulation läser
    /// rörelsen i en scenfil.
    /// </summary>
    public sealed record MotionBody(SceneMotion Motion,
                                    List<(string name, Vector3 position, Color color)> Joints,
                                    List<(string a, string b)> Bones,
                                    List<(string a, string b)> Braces,
                                    List<MotionAngle> Angles)
    {
        /// <summary>Kroppslängd i meter när skelettfilens längdenhet inte ger en rimlig längd.</summary>
        public const float PersonHeight = 1.8f;

        /// <summary>Radien på en led.</summary>
        public const float JointRadius = 0.04f;

        /// <summary>Den sammanlagda massan för hela skelettet, i kg.</summary>
        public const float TotalMass = 70f;

        /// <summary>Massan för varje led, så att hela kroppen väger <see cref="TotalMass"/>.</summary>
        public float JointMass => TotalMass / Joints.Count;

        /// <summary>Skelettfilen (asf) som kroppen lästes från, med fullständig sökväg, eller tom om den inte är känd.</summary>
        public string SkeletonPath { get; init; } = "";

        /// <summary>Rörelsefilen (amc) som kroppen lästes från, med fullständig sökväg, eller null i viloställningen.</summary>
        public string? MotionPath { get; init; }

        /// <summary>Hur kroppen ska se ut, eller null för enfärgade leder som alla har radien <see cref="JointRadius"/>.</summary>
        public BodyLook? Look { get; init; }

        /// <summary>Radien på leden <paramref name="joint"/>.</summary>
        public float RadiusOf(string joint) => Look?.RadiusOf(joint) ?? JointRadius;

        /// <summary>
        /// Kroppen ur rörelsen i en scenfil, som Human.verlet, med utseendet som den har där, eller null om filen inte har någon rörelse.
        /// </summary>
        public static MotionBody? ReadFrom(string scenePath) =>
            SceneMotion.ReadFrom(scenePath) is { } motion ? FromMotion(motion) with { Look = BodyLook.ReadFrom(scenePath) } : null;

        /// <summary>
        /// Bygger kroppen ur rörelsens första bildruta, skalad till meter och ställd på y = 0 vid origo. Rörelsens
        /// Scale och Offset sätts så att de stämmer med kroppen. Ger InvalidDataException om skelettet inte har
        /// någon höjd i första bildrutan. Är skalan redan känd, <paramref name="knownScale"/>, används den.
        /// </summary>
        public static MotionBody FromMotion(SceneMotion motion, float? knownScale = null)
        {
            var positions = motion.JointPositions(0);
            float minY = positions.Values.Min(p => p.Y), maxY = positions.Values.Max(p => p.Y);
            float height = maxY - minY;
            if (!(height > 0f)) throw new InvalidDataException("Skelettet har ingen höjd i första bildrutan.");
            // Skalan ur filens enhet: en längd delad med LengthUnit är tum. Blir kroppen då orimligt stor eller
            // liten har filen en annan enhet, och den skalas i stället till en vanlig kroppslängd.
            float scale = knownScale ?? (float)(0.0254 / motion.Skeleton.LengthUnit);
            if (knownScale == null && !(height * scale is > 0.5f and < 2.5f)) scale = PersonHeight / height;
            var root = positions[SceneMotion.RootName];
            var offset = new Vector3(-root.X * scale, JointRadius - minY * scale, -root.Z * scale);
            motion.Scale = scale;
            motion.Offset = [offset.X, offset.Y, offset.Z];

            // Vänster sida blå och höger sida orange, så att det går att se vilken som är vilken.
            static Color ColorOf(string name) =>
                name.StartsWith('l') && name != "lowerback" && name != "lowerneck" ? Color.FromArgb(70, 150, 230)
                : name.StartsWith('r') && name != SceneMotion.RootName ? Color.FromArgb(235, 130, 60)
                : Color.FromArgb(200, 200, 210);
            var joints = positions.Select(kv => (kv.Key, kv.Value * scale + offset, ColorOf(kv.Key))).ToList();
            var bones = motion.Skeleton.Bones.Select(b => (b.Parent, b.Name)).ToList();
            // Stag som gör bålen och bäckenet stela: fyrkantens sidor och diagonaler, och trianglarna.
            var braces = BracesFor(joints.Select(j => j.Key), bones);
            // En vinkel för varje par av grannar till en led, med gränser från rörelsens alla bildrutor.
            var angles = motion.JointAngles();
            return new MotionBody(motion, joints, bones, braces, angles);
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
        public static List<(string a, string b)> BracesFor(IEnumerable<string> jointNames, IEnumerable<(string a, string b)> bones)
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

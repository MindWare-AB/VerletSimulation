using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>
    /// En yta (Surface) eller en volym (Volume) mellan Verlets i scenen, utpekade med deras Id, med en textur eller en vanlig färg. Den fortsätter
    /// raden från Verleten, som är en punkt, och det fasta avståndet, som är ett streck: tre hörn ger en triangel och fyra en tetraeder. Så många
    /// hörn har alltid en entydig form, hur de än ligger. Den följer med när Verletarna rör sig, och har ingen egen plats eller massa. Den
    /// påverkar simuleringen bara genom constraints mot den, se <see cref="TouchConstraint"/>. Var den ligger räknas ut av <see cref="FigureShape"/>.
    /// </summary>
    public class SceneFigure : ITextured
    {
        /// <summary>Så många hörn har en yta, en triangel.</summary>
        public const int SurfaceCorners = 3;

        /// <summary>Så många hörn har en volym, en tetraeder.</summary>
        public const int VolumeCorners = 4;

        /// <summary>Numret bland ytorna eller bland volymerna, som VerletEditor visar, eller 0 om den inte har fått något än; se <see cref="Scene.NumberFigures"/>.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Id { get; set; }

        /// <summary>
        /// Verletarna i hörnen. För en yta, sedda medurs från utsidan: mitt på bildens överkant, bildens nedre högra hörn och det nedre vänstra. För
        /// en volym är de tre första i samma ordning runt en av dess trianglar, och den sista är hörnet bakom den.
        /// </summary>
        public List<int> Corners { get; set; } = [];

        /// <summary>Bilden på ytan, eller på var och en av volymens fyra trianglar, som i <see cref="ITextured.Texture"/>, eller null för den vanliga färgen.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Texture { get; set; }

        [JsonIgnore]
        public bool IsVolume => Corners.Count == VolumeCorners;

        /// <summary>Sorten och numret, som i menyerna och trädet, till exempel "Surface 2".</summary>
        [JsonIgnore]
        public string Name => $"{(IsVolume ? "Volume" : "Surface")} {Id}";

        /// <summary>En kopia som pekar på andra Verlets, som <see cref="SceneConstraint.CopyFor"/>. Den har inget eget nummer än.</summary>
        public SceneFigure CopyFor(Func<int, int> map) => new() { Corners = [.. Corners.Select(map)], Texture = Texture };

        /// <summary>Byter id för varje hörn mot det som <paramref name="map"/> ger.</summary>
        internal void PointTo(Func<int, int> map) => Corners = [.. Corners.Select(map)];

        public bool Involves(int id) => Corners.Contains(id);

        /// <summary>Om den har precis de här hörnen, i vilken ordning som helst.</summary>
        public bool Connects(IEnumerable<int> ids) => Corners.ToHashSet().SetEquals(ids);

        /// <summary>Hur många ytor och volymer det är, till exempel "2 Surfaces och 1 Volume", eller tomt om det inte är några.</summary>
        public static string Count(IReadOnlyCollection<SceneFigure> figures)
        {
            int volumes = figures.Count(f => f.IsVolume), surfaces = figures.Count - volumes;
            return string.Join(" och ", new[] { (surfaces, "Surface"), (volumes, "Volume") }.Where(p => p.Item1 > 0).Select(p => $"{p.Item1} {p.Item2}{(p.Item1 > 1 ? "s" : "")}"));
        }
    }
}

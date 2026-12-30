using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>
    /// En sida: en yta mellan fyra Verlets i scenen, utpekade med deras Id, med en textur eller en vanlig färg. Den följer med när
    /// Verletarna rör sig, och har ingen egen plats eller massa. Den påverkar inte simuleringen. Var ytan ligger räknas ut av <see cref="SideShape"/>.
    /// </summary>
    public class SceneSide : ITextured
    {
        /// <summary>Så många hörn har en sida.</summary>
        public const int CornerCount = 4;

        /// <summary>Sidans nummer, som VerletEditor visar, eller 0 om den inte har fått något än; se <see cref="Scene.NumberSides"/>.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Id { get; set; }

        /// <summary>
        /// Verletarna i hörnen, sedda från utsidan: bildens övre vänstra hörn, det övre högra, det nedre högra och det nedre vänstra.
        /// </summary>
        public List<int> Corners { get; set; } = [];

        /// <summary>Bilden på sidan, som i <see cref="ITextured.Texture"/>, eller null för den vanliga färgen.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Texture { get; set; }

        /// <summary>En kopia som pekar på andra Verlets, som <see cref="SceneConstraint.CopyFor"/>. Den har inget eget nummer än.</summary>
        public SceneSide CopyFor(Func<int, int> map) => new() { Corners = [.. Corners.Select(map)], Texture = Texture };

        /// <summary>Byter id för varje hörn mot det som <paramref name="map"/> ger.</summary>
        internal void PointTo(Func<int, int> map) => Corners = [.. Corners.Select(map)];

        public bool Involves(int id) => Corners.Contains(id);

        /// <summary>Om sidan har precis de här hörnen, i vilken ordning som helst.</summary>
        public bool Connects(IEnumerable<int> ids) => Corners.ToHashSet().SetEquals(ids);
    }
}

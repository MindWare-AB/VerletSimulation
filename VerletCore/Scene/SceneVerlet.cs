using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>
    /// En Verlet i en scen: ett klot med position i meter (Y uppåt), radie, massa och färg,
    /// som är tung (Pinned) eller rörlig. Det finns inga andra sorters saker i en scen.
    /// </summary>
    public class SceneVerlet : ITextured
    {
        /// <summary>
        /// Verletens nummer i scenen, större än 0 och unikt. Constraints pekar ut Verlets med det,
        /// så att de fortsätter peka rätt när andra Verlets tas bort.
        /// </summary>
        public int Id { get; set; }

        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public float Radius { get; set; } = 0.4f;

        /// <summary>Massa i kg. Används inte för en tung Verlet, men måste ändå vara större än 0.</summary>
        public float Mass { get; set; } = 3f;

        public Color Color { get; set; } = Scene.DefaultVerletColor;

        /// <summary>
        /// En fäst (pinned) Verlet påverkas varken av gravitation, kollisioner eller constraints och rör sig därför
        /// aldrig. Sparas som "pinned". Egenskapen hette förut Heavy, och en äldre scenfil med "heavy": true läses
        /// in som fäst, se <see cref="PinnedFromHeavy"/>; en Verlet som var markerad som fast ("fixed": true) likaså.
        /// Saknas fältet är det false.
        /// </summary>
        public bool Pinned { get; set; }

        /// <summary>
        /// Läser "heavy" ur äldre scenfiler, från innan egenskapen bytte namn till <see cref="Pinned"/>: true gör
        /// Verleten fäst. Skrivs aldrig, eftersom värdet alltid läses som null; nya filer har bara "pinned".
        /// </summary>
        [JsonPropertyName("heavy")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? PinnedFromHeavy
        {
            get => null;
            set { if (value == true) Pinned = true; }
        }

        /// <summary>
        /// Id för den sammansatta Verlet som den här Verleten ingår i, eller null. En sammansatt Verlet
        /// är en vanlig Verlet, en ring, som de Verlets som pekar på den ligger inuti. Simuleringen
        /// bryr sig inte om fältet, utan använder bara Verlets och constraints; editorn behandlar den
        /// sammansatta Verleten som en enda Verlet och låter inte dess inre markeras var för sig.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Parent { get; set; }

        /// <summary>
        /// En omslutande Verlet: den sammansatta Verlet som VerletEditor lägger runt en inläst kropp, så att hela
        /// kroppen ligger inuti den. I editorns testfönster kolliderar omslutande Verlets med varandra som klot och
        /// ritas som en ring. Simuleringen bryr sig inte om fältet. Skrivs bara när det är true; saknas det är det false.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Enclosing { get; set; }

        /// <summary>
        /// Den radie som har valts för en omslutande Verlet (<see cref="Enclosing"/>) i VerletEditor, eller null. Annars är
        /// den så liten som möjligt runt sina inre; med en vald radie är den minst så stor, och växer bara när de inre
        /// kräver det. Skrivs bara när den är satt.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public float? MinRadius { get; set; }

        /// <summary>
        /// En låst Verlet, och alla Verlets inuti den, kan inte flyttas, ändras i storlek eller tas bort i VerletEditor;
        /// den yttersta låsta kan bara flyttas som helhet. Simuleringen bryr sig inte om fältet. Skrivs bara när det är
        /// true; saknas det är det false.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Locked { get; set; }

        /// <summary>
        /// Namnet på filen i Data/VerletEditor, utan ändelse, som Verleten och allt inuti den hämtas från när scenen öppnas, eller null för en
        /// som bara finns i scenen. Se <see cref="SharedVerlets"/>.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SharedFrom { get; set; }

        /// <summary>
        /// Bildfilen med texturen som klotet ritas med i 3D i VerletEditor, eller null för den vanliga färgen, som
        /// <see cref="SceneConstraint.Texture"/>.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Texture { get; set; }

        /// <summary>
        /// Hur stort klotet med texturen ritas i 3D, som andel av radien, eller null för hela. Bara det som ligger inuti en Verlet stöter i
        /// skålen, så en textur i full storlek kan sticka ut ur den. Ändrar varken radien eller simuleringen, och används inte utan textur.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public float? TextureScale { get; set; }

        /// <summary>
        /// Friktionstalet i simuleringen för en Verlet med textur, och för det som ligger inuti den, eller null för grundvärdet
        /// <see cref="VerletCore.Friction.Textured"/>. 0 är ingen friktion. En Verlet utan textur har ingen friktion, vad det än står här.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public float? Friction { get; set; }

        /// <summary>Friktionstalet som gäller, se <see cref="Friction"/>.</summary>
        [JsonIgnore]
        public float UsedFriction => Texture == null ? 0f : MathF.Max(0f, Friction ?? VerletCore.Friction.Textured);

        /// <summary>Radien som Verleten ritas med i 3D, se <see cref="TextureScale"/>.</summary>
        [JsonIgnore]
        public float DrawnRadius => Texture != null && TextureScale is > 0f and var scale ? Radius * scale : Radius;

        /// <summary>
        /// Om det som ligger inuti Verleten syns i 3D: valt av användaren, eller null för grundvärdet, som är false med en textur och
        /// true utan. Läs <see cref="IsTransparent"/>. Skrivs bara när den är vald, och som "isTransparent", eftersom "transparent" i äldre
        /// filer var en annan egenskap, som hoppas över.
        /// </summary>
        [JsonPropertyName("isTransparent")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Transparent { get; set; }

        /// <summary>Om det som ligger inuti Verleten syns i 3D, se <see cref="Transparent"/>.</summary>
        [JsonIgnore]
        public bool IsTransparent => Transparent ?? Texture == null;

        [JsonIgnore]
        public Vector3 Position
        {
            get => new(X, Y, Z);
            set { X = value.X; Y = value.Y; Z = value.Z; }
        }

        /// <summary>En ny Verlet med samma egenskaper men utan Id och position.</summary>
        public SceneVerlet CopyProperties() => new() { Radius = Radius, Mass = Mass, Color = Color, Pinned = Pinned, Enclosing = Enclosing, MinRadius = MinRadius, Locked = Locked, SharedFrom = SharedFrom, Texture = Texture, TextureScale = TextureScale, Friction = Friction, Transparent = Transparent };
    }
}

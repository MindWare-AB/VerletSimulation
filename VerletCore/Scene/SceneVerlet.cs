using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>
    /// En Verlet i en scen: ett klot med position i meter (Y uppåt), radie, massa och färg,
    /// som är tung (Heavy) eller rörlig. Det finns inga andra sorters saker i en scen.
    /// </summary>
    public class SceneVerlet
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
        /// En tung Verlet påverkas varken av gravitation, kollisioner eller constraints och rör sig därför
        /// aldrig. Saknas fältet i en äldre scenfil är det false; en Verlet som där var markerad som fast
        /// ("fixed": true) läses in som tung.
        /// </summary>
        public bool Heavy { get; set; }

        /// <summary>
        /// En genomskinlig Verlet ritas bara som en kantlinje utan fyllning, så att det som ligger inuti syns.
        /// Påverkar bara hur den ritas, inte simuleringen. Saknas fältet i en äldre scenfil är det false.
        /// </summary>
        public bool Transparent { get; set; }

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
        /// En låst Verlet, och alla Verlets inuti den, kan inte flyttas, ändras i storlek eller tas bort i VerletEditor;
        /// den yttersta låsta kan bara flyttas som helhet. Simuleringen bryr sig inte om fältet. Skrivs bara när det är
        /// true; saknas det är det false.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Locked { get; set; }

        /// <summary>
        /// Radien som användaren har valt för en omslutande Verlet (<see cref="Enclosing"/>), med Shift + drag eller i
        /// egenskapsfönstret. En omslutande Verlet följer sin kropp och får den minsta radie som rymmer den, men aldrig
        /// mindre än den här, så att den går att förstora. Null, och då inte skrivet i scenfilen, om ingen är vald.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public float? ChosenRadius { get; set; }

        [JsonIgnore]
        public Vector3 Position
        {
            get => new(X, Y, Z);
            set { X = value.X; Y = value.Y; Z = value.Z; }
        }

        /// <summary>En ny Verlet med samma egenskaper men utan Id och position.</summary>
        public SceneVerlet CopyProperties() => new() { Radius = Radius, Mass = Mass, Color = Color, Heavy = Heavy, Transparent = Transparent, Enclosing = Enclosing, Locked = Locked, ChosenRadius = ChosenRadius };
    }
}

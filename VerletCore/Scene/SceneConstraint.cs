using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>En constraint mellan två Verlets i scenen, utpekade med deras Id; för vinkel tre, med ledpunkten Joint, och för plan en Verlet och de fyra hörnen i en sida.</summary>
    public class SceneConstraint : ITextured
    {
        /// <summary>
        /// Constraintens nummer, som VerletEditor visar, eller 0 om den inte har fått något än; se <see cref="Scene.NumberConstraints"/>.
        /// Numren är skilda från Verletarnas, och inget i scenen pekar på dem.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Id { get; set; }

        public SceneConstraintType Type { get; set; }
        public int A { get; set; }
        public int B { get; set; }

        /// <summary>
        /// Avståndet i meter för fast avstånd, och för plan, där det är positivt på sidans utsida och negativt på dess insida; används inte för de andra typerna.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public float? Distance { get; set; }

        /// <summary>
        /// Hörnen i sidan som ett plan gäller, i samma ordning som i sidan (SceneSide.Corners); används inte för de andra typerna. Tas sidan bort
        /// försvinner constrainten, se <see cref="Scene.DropBrokenPlanes"/>.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<int>? Corners { get; set; }

        /// <summary>Sant om avståndet för ett plan är det minsta tillåtna, så att Verleten får vara längre bort; används inte för de andra typerna.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool AtLeast { get; set; }

        /// <summary>
        /// Sant om ett fast avstånd är olåst: Constraint > Iterate i VerletEditor bryr sig då inte om dess längd, utan ger det den längd
        /// som det blir när de andra constraints är uppfyllda. I simuleringen håller det sin längd som ett låst. Används inte för de
        /// andra typerna, och skrivs bara när det är sant.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Unlocked { get; set; }

        /// <summary>
        /// Bildfilen med texturen som cylindern för fast avstånd ritas med i 3D, eller null för den vanliga färgen. Hela
        /// sökvägen i minnet; i scenfilen räknas den från scenfilens mapp när bilden ligger i närheten, se Scene.Save.
        /// Påverkar bara hur den ritas i VerletEditor. Används inte för de andra typerna.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Texture { get; set; }

        /// <summary>Ledpunkten för en vinkel, mellan ändpunkterna A och B; används inte för de andra typerna.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Joint { get; set; }

        /// <summary>Minsta vinkel vid ledpunkten i grader, 0–180, för vinkel; används inte för de andra typerna.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public float? MinAngle { get; set; }

        /// <summary>Största vinkel vid ledpunkten i grader, 0–180, för vinkel; används inte för de andra typerna.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public float? MaxAngle { get; set; }

        /// <summary>Gränserna för vridningen i en vinkel, eller null om bara böjningen är begränsad.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SceneTwist? Twist { get; set; }

        // ---- Rörelse (SceneConstraintType.Motion) ----

        /// <summary>
        /// Rörelsedatan för en rörelse: skelettet och alla bildrutor, som läses som en SceneMotion. Den
        /// ändras inte efter att constrainten har skapats; skalan, lederna, styrkan och dämpningen står i egna fält.
        /// Används inte för de andra typerna.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public System.Text.Json.Nodes.JsonObject? Motion { get; set; }

        /// <summary>Vilken Verlet varje led i rörelsen är, efter ledens namn, för en rörelse; används inte för de andra typerna.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<string, int>? Joints { get; set; }

        /// <summary>
        /// Meter i scenen per längdenhet i rörelsefilen, för en rörelse. Ändras lika mycket som kroppen när den skalas,
        /// så att målen i dragningen har kroppens storlek. Används inte för de andra typerna.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? Scale { get; set; }

        /// <summary>
        /// Hur stor del av avståndet till målet som varje led dras i varje delsteg, från 0 (av) till 1, för en rörelse;
        /// används inte för de andra typerna.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public float? Strength { get; set; }

        /// <summary>
        /// Dämpningen för en rörelse, per sekund: kroppens egna Verlets, roten och lederna, tappar den andelen av sin
        /// hastighet per sekund, som exp(−Damping · t). 0 dämpar inte. Används inte för de andra typerna.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public float? Damping { get; set; }

        /// <summary>
        /// En kopia som pekar på andra Verlets: varje id byts mot det som <paramref name="map"/> ger. Den har inget eget nummer än.
        /// </summary>
        public SceneConstraint CopyFor(Func<int, int> map) => new()
        {
            Type = Type,
            A = map(A),
            B = map(B),
            Distance = Distance,
            Corners = Corners?.Select(map).ToList(),
            AtLeast = AtLeast,
            Unlocked = Unlocked,
            Texture = Texture,
            Joint = Joint is int joint ? map(joint) : null,
            MinAngle = MinAngle,
            MaxAngle = MaxAngle,
            Twist = Twist is { } t
                ? new SceneTwist { Min = t.Min, Max = t.Max, Axis = t.Axis, Origin = map(t.Origin), Left = map(t.Left), Right = map(t.Right) }
                : null,
            // Rörelsedatan ändras aldrig och kan delas; lederna pekar på de nya Verlets.
            Motion = Motion,
            Joints = Joints?.ToDictionary(kv => kv.Key, kv => map(kv.Value)),
            Scale = Scale,
            Strength = Strength,
            Damping = Damping,
        };

        /// <summary>Byter id för varje Verlet som constrainten pekar på mot det som <paramref name="map"/> ger.</summary>
        internal void PointTo(Func<int, int> map)
        {
            A = map(A);
            B = map(B);
            Corners = Corners?.Select(map).ToList();
            if (Joint is int joint) Joint = map(joint);
            if (Twist is { } t) (t.Origin, t.Left, t.Right) = (map(t.Origin), map(t.Left), map(t.Right));
            Joints = Joints?.ToDictionary(kv => kv.Key, kv => map(kv.Value));
        }

        public bool Involves(int id) => A == id || B == id || Joint == id || Corners?.Contains(id) == true;

        /// <summary>
        /// Dit strecket från A ritas: B:s mitt <paramref name="b"/>, eller för ett plan punkten i planet mitt för A.
        /// </summary>
        public Vector3 LineEnd(Vector3 a, Vector3 b, Func<int, Vector3?> positionOf) =>
            Type == SceneConstraintType.Plane && Corners is { Count: SceneSide.CornerCount } c
            && positionOf(c[0]) is { } p0 && positionOf(c[1]) is { } p1 && positionOf(c[2]) is { } p2 && positionOf(c[3]) is { } p3
                ? PlaneConstraint.Measure(a, p0, p1, p2, p3).foot : b;

        public bool Connects(int a, int b) => (A == a && B == b) || (A == b && B == a);
    }
}

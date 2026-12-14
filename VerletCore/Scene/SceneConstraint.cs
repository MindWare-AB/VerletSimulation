using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>En constraint mellan två Verlets i scenen, utpekade med deras Id; för vinkel tre, med ledpunkten Joint.</summary>
    public class SceneConstraint
    {
        public SceneConstraintType Type { get; set; }
        public int A { get; set; }
        public int B { get; set; }

        /// <summary>Avståndet i meter för fast avstånd; används inte för de andra typerna.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public float? Distance { get; set; }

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

        /// <summary>En kopia som pekar på andra Verlets: varje id byts mot det som <paramref name="map"/> ger.</summary>
        public SceneConstraint CopyFor(Func<int, int> map) => new()
        {
            Type = Type,
            A = map(A),
            B = map(B),
            Distance = Distance,
            Joint = Joint is int joint ? map(joint) : null,
            MinAngle = MinAngle,
            MaxAngle = MaxAngle,
            Twist = Twist is { } t
                ? new SceneTwist { Min = t.Min, Max = t.Max, Axis = t.Axis, Origin = map(t.Origin), Left = map(t.Left), Right = map(t.Right) }
                : null
        };

        public bool Involves(int id) => A == id || B == id || Joint == id;

        public bool Connects(int a, int b) => (A == a && B == b) || (A == b && B == a);
    }
}

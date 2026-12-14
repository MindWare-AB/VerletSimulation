using System.Drawing;

namespace VerletCore
{
    /// <summary>
    /// En boll: en Verlet med tre inre Verlets av samma radie som nuddar varandra
    /// och precis nuddar bollens kant. De tre hålls ihop med constraints för fast
    /// avstånd och hålls inuti bollen med constraints för inuti.
    /// </summary>
    public class Ball : Verlet
    {
        /// <summary>Bollens egna constraints (3 fast avstånd + 3 inuti). Lägg till dem i simuleringen.</summary>
        public List<Constraint> Constraints { get; } = new();

        /// <summary>Radien på de inre Verletsen: R·√3 / (√3 + 2).</summary>
        public static float InnerRadiusFor(float ballRadius) =>
            ballRadius * MathF.Sqrt(3f) / (MathF.Sqrt(3f) + 2f);

        /// <param name="mass">Bollens massa. Varje inre Verlet får en tredjedel av den.</param>
        public Ball(float x, float y, float z, float radius, float mass, Color color, Color innerColor)
            : base(x, y, z, radius, mass, color)
        {
            float r = InnerRadiusFor(radius);

            // De inre mittpunkterna bildar en liksidig triangel med sidan 2r i xy-planet,
            // vars hörn ligger 2r/√3 från bollens mitt.
            float centerDistance = 2f * r / MathF.Sqrt(3f);
            for (int i = 0; i < 3; i++)
            {
                float angle = -MathF.PI / 2f + i * 2f * MathF.PI / 3f;
                Inner.Add(new Verlet(
                    x + centerDistance * MathF.Cos(angle),
                    y + centerDistance * MathF.Sin(angle),
                    z, r, mass / 3f, innerColor));
            }

            for (int i = 0; i < 3; i++)
            {
                var a = Inner[i];
                var b = Inner[(i + 1) % 3];
                Constraints.Add(new DistanceConstraint(a, b, a.Radius + b.Radius));
            }

            foreach (var inner in Inner)
                Constraints.Add(new InsideConstraint(inner, this));
        }
    }
}

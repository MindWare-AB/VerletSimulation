using System.Drawing;
using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// En sfärisk partikel i simuleringen.
    /// Positionen anges i meter i 3D, med Y uppåt.
    /// </summary>
    public class Verlet
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }

        public float Radius { get; set; }

        /// <summary>Massa i kg. En Verlet med IsHeavy = true påverkas aldrig av krafter, kollisioner eller constraints.</summary>
        public float Mass { get; set; }

        /// <summary>
        /// Hastighet i meter per sekund. Simulation räknar fram den efter varje delsteg ur
        /// skillnaden mellan Position och PreviousPosition; att sätta den ändrar inte rörelsen.
        /// </summary>
        public Vector3 Velocity { get; set; }

        /// <summary>Färgen den ritas med. Virtuell, så att en subklass kan ha en fast färg, som <see cref="InnerBody"/>.</summary>
        public virtual Color Color { get; set; }

        /// <summary>
        /// Tung Verlet, t.ex. den stora behållaren: påverkas varken av gravitation, kollisioner eller
        /// constraints och rör sig därför aldrig. Andra Verlets studsar mot den som mot något oändligt tungt.
        /// </summary>
        public bool IsHeavy { get; set; }

        /// <summary>
        /// Ritas bara som en kantlinje utan fyllning, så att det som ligger inuti syns. Påverkar inte fysiken.
        /// Virtuell, så att en subklass alltid kan vara transparent, som <see cref="InnerBody"/>.
        /// </summary>
        public virtual bool IsTransparent { get; set; }

        /// <summary>Verlets som ligger inuti den här Verleten, t.ex. bollarna i skålen eller de tre inre i en Ball.</summary>
        public List<Verlet> Inner { get; } = new();

        /// <summary>Position före senaste delsteget. Skillnaden mot Position är Verletens hastighet.</summary>
        public Vector3 PreviousPosition { get; set; }

        public Verlet(float x, float y, float z, float radius, float mass, Color color)
        {
            X = x;
            Y = y;
            Z = z;
            Radius = radius;
            Mass = mass;
            Color = color;
            Velocity = Vector3.Zero;
            PreviousPosition = new Vector3(x, y, z); // stillastående från start
        }

        public Vector3 Position
        {
            get => new(X, Y, Z);
            set { X = value.X; Y = value.Y; Z = value.Z; }
        }

        /// <summary>Den här Verleten följd av alla inre Verlets, på alla nivåer (förälder före barn).</summary>
        public IEnumerable<Verlet> SelfAndDescendants()
        {
            yield return this;
            foreach (var inner in Inner)
                foreach (var verlet in inner.SelfAndDescendants())
                    yield return verlet;
        }

        /// <summary>
        /// 1 / massa, eller 0 för tunga och oändligt tunga Verlets. Med 0 flyttar varken
        /// gravitationen, constraints eller kollisioner Verleten.
        /// </summary>
        public float InverseMass => IsHeavy || Mass <= 0f || float.IsInfinity(Mass) ? 0f : 1f / Mass;
    }
}

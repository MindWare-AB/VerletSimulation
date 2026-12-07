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

        /// <summary>Massa i kg. En Verlet med IsFixed = true påverkas aldrig av krafter eller constraints.</summary>
        public float Mass { get; set; }

        /// <summary>
        /// Hastighet i meter per sekund. Simulation räknar fram den efter varje delsteg ur
        /// skillnaden mellan Position och PreviousPosition; att sätta den ändrar inte rörelsen.
        /// </summary>
        public Vector3 Velocity { get; set; }

        public Color Color { get; set; }

        /// <summary>Fast (orörlig) Verlet, t.ex. den stora behållaren.</summary>
        public bool IsFixed { get; set; }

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

        /// <summary>1 / massa, eller 0 för fasta/oändligt tunga Verlets.</summary>
        public float InverseMass => IsFixed || Mass <= 0f || float.IsInfinity(Mass) ? 0f : 1f / Mass;
    }
}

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

        /// <summary>Massa i kg. En Verlet med IsPinned = true påverkas aldrig av krafter, kollisioner eller constraints.</summary>
        public float Mass { get; set; }

        /// <summary>
        /// Hastighet i meter per sekund. Simulation räknar fram den efter varje delsteg ur
        /// skillnaden mellan Position och PreviousPosition; att sätta den ändrar inte rörelsen.
        /// </summary>
        public Vector3 Velocity { get; set; }

        public Color Color { get; set; }

        /// <summary>
        /// Tung Verlet, t.ex. den stora behållaren: påverkas varken av gravitation, kollisioner eller
        /// constraints och rör sig därför aldrig. Andra Verlets studsar mot den som mot något oändligt tungt.
        /// </summary>
        public bool IsPinned { get; set; }

        /// <summary>Verlets som ligger inuti den här Verleten, t.ex. bollarna i skålen eller de tre inre i en Ball.</summary>
        public List<Verlet> Inner { get; } = new();

        /// <summary>Position före senaste delsteget. Skillnaden mot Position är Verletens hastighet.</summary>
        public Vector3 PreviousPosition { get; set; }

        /// <summary>Hur långt farten flyttade Verleten i delsteget, innan constraints löstes: farten den kom med till en krock.</summary>
        internal Vector3 Arriving { get; set; }

        /// <summary>Hur långt en rörelse har flyttat Verleten framåt i delsteget utan att det syns i farten, som när en gubbe går, se <see cref="MotionConstraint"/>.</summary>
        internal Vector3 Walked { get; set; }

        /// <summary>Hur stor del av farten som är kvar när Verleten studsar, 0–1, eller 0 för en som inte studsar, som lederna i en gubbe, se <see cref="VerletCore.Bounce"/>.</summary>
        internal float Bounce { get; set; }

        /// <summary>Friktionstalet mot allt som Verleten rör vid, eller 0 för ingen friktion, se <see cref="VerletCore.Friction"/>.</summary>
        internal float Friction { get; set; }

        /// <summary>Om friktionen får Verleten att snurra för sig själv. En som sitter ihop med andra kan inte det.</summary>
        internal bool Rolls { get; set; }

        /// <summary>Om en <see cref="RollingBall"/> räknar Verletens fart, snurr och friktion.</summary>
        internal bool IsRollingBall { get; set; }

        /// <summary>Hur den snurrar när den rullar: axeln, och farten i radianer per sekund som längd.</summary>
        internal Vector3 Spin { get; set; }

        /// <summary>Hur mycket den har vridits av <see cref="Spin"/> under det senaste steget, så att bilden på den kan snurra med, se <see cref="SceneTurn.Roll"/>.</summary>
        internal Quaternion Rolled { get; set; } = Quaternion.Identity;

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
        public float InverseMass => IsPinned || Mass <= 0f || float.IsInfinity(Mass) ? 0f : 1f / Mass;
    }
}

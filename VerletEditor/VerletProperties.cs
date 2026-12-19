using System.ComponentModel;

namespace VerletEditor
{
    public class VerletProperties
    {
        private readonly SceneVerlet _verlet;

        public VerletProperties(SceneVerlet verlet) => _verlet = verlet;

        [Category("Verlet"), DisplayName("Id"), ReadOnly(true)]
        [Description("Verletens nummer i scenen. Constraints pekar ut Verlets med det.")]
        public int Id => _verlet.Id;

        [Category("Egenskaper"), DisplayName("Radie (m)")]
        [Description("Klotets radie i meter. Måste vara större än 0.")]
        public float Radius
        {
            get => _verlet.Radius;
            set
            {
                _verlet.Radius = value > 0f ? value : throw new ArgumentOutOfRangeException(nameof(value), "Radien måste vara större än 0.");
                // En omslutande Verlet behåller den valda radien, eller den som rymmer kroppen om den är större.
                if (_verlet.Enclosing) _verlet.ChosenRadius = value;
            }
        }

        [Category("Egenskaper"), DisplayName("Massa (kg)")]
        [Description("Massa i kilogram. Måste vara större än 0. Används inte för en tung Verlet.")]
        public float Mass
        {
            get => _verlet.Mass;
            set => _verlet.Mass = value > 0f ? value : throw new ArgumentOutOfRangeException(nameof(value), "Massan måste vara större än 0.");
        }

        [Category("Egenskaper"), DisplayName("Färg")]
        public Color Color
        {
            get => _verlet.Color;
            set => _verlet.Color = value;
        }

        [Category("Egenskaper"), DisplayName("Heavy")]
        [Description("En tung Verlet påverkas varken av gravitation, kollisioner eller constraints och rör sig därför aldrig i simuleringen. Ett kryss i mitten visar att den är tung.")]
        public bool Heavy
        {
            get => _verlet.Heavy;
            set => _verlet.Heavy = value;
        }

        [Category("Egenskaper"), DisplayName("Transparent")]
        [Description("En genomskinlig Verlet ritas bara som en kantlinje utan fyllning, i editorn och i testsimuleringen, så att det som ligger inuti syns. Påverkar inte simuleringen.")]
        public bool Transparent
        {
            get => _verlet.Transparent;
            set => _verlet.Transparent = value;
        }

        [Category("Position"), DisplayName("x (m)")]
        public float X
        {
            get => _verlet.X;
            set => _verlet.X = Finite(value);
        }

        [Category("Position"), DisplayName("y (m)")]
        [Description("Höjd i meter; y är uppåt och gravitationen verkar nedåt i y.")]
        public float Y
        {
            get => _verlet.Y;
            set => _verlet.Y = Finite(value);
        }

        [Category("Position"), DisplayName("z (m)")]
        public float Z
        {
            get => _verlet.Z;
            set => _verlet.Z = Finite(value);
        }

        private static float Finite(float value) =>
            float.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), "Positionen måste vara ett tal.");

        public override string ToString() => $"Verlet {_verlet.Id}";
    }
}

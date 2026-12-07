using System.ComponentModel;

namespace VerletEditor
{
    /// <summary>
    /// Det som egenskapsfönstret (PropertyGrid) visar för en markerad Verlet. Egenskaperna skrivs
    /// direkt till SceneVerlet; ogiltiga värden avvisas med ett undantag, som PropertyGrid visar
    /// och sedan återställer värdet efter. Id kan inte ändras, eftersom constraints pekar på det.
    /// </summary>
    /// <summary>
    /// Det som egenskapsfönstret visar när inget är markerat: egenskaperna för nästa nya Verlet, som
    /// Verlet > Add placerar. Positionen får den där man klickar, och Id får den när den läggs till.
    /// </summary>
    public class NewVerletProperties(SceneVerlet verlet)
    {
        [Category("Ny Verlet"), DisplayName("Radie (m)")]
        [Description("Radien för nästa nya Verlet. Måste vara större än 0.")]
        public float Radius
        {
            get => verlet.Radius;
            set => verlet.Radius = value > 0f ? value : throw new ArgumentOutOfRangeException(nameof(value), "Radien måste vara större än 0.");
        }

        [Category("Ny Verlet"), DisplayName("Massa (kg)")]
        [Description("Massan för nästa nya Verlet. Måste vara större än 0.")]
        public float Mass
        {
            get => verlet.Mass;
            set => verlet.Mass = value > 0f ? value : throw new ArgumentOutOfRangeException(nameof(value), "Massan måste vara större än 0.");
        }

        [Category("Ny Verlet"), DisplayName("Färg")]
        public Color Color
        {
            get => verlet.Color;
            set => verlet.Color = value;
        }

        [Category("Ny Verlet"), DisplayName("Heavy")]
        [Description("Om nästa nya Verlet ska vara tung: den påverkas varken av gravitation, kollisioner eller constraints och rör sig därför aldrig.")]
        public bool Heavy
        {
            get => verlet.Heavy;
            set => verlet.Heavy = value;
        }
    }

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
            set => _verlet.Radius = value > 0f ? value : throw new ArgumentOutOfRangeException(nameof(value), "Radien måste vara större än 0.");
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

    /// <summary>
    /// Det som egenskapsfönstret visar för en markerad constraint. Typen ändras genom
    /// <paramref name="changeType"/>, som gör samma kontroller som panelen och returnerar ett
    /// felmeddelande om ändringen inte går, annars null.
    /// </summary>
    public class ConstraintProperties
    {
        private readonly SceneConstraint _constraint;
        private readonly Func<SceneConstraint, SceneConstraintType, string?> _changeType;
        private readonly bool _oneOfSeveral;

        /// <param name="oneOfSeveral">
        /// Sant när flera constraints visas tillsammans. Ett nytt avstånd gäller då de som är fast
        /// avstånd, och de andra hoppas över i stället för att avvisa ändringen för alla.
        /// </param>
        public ConstraintProperties(SceneConstraint constraint, Func<SceneConstraint, SceneConstraintType, string?> changeType, bool oneOfSeveral = false)
        {
            _constraint = constraint;
            _changeType = changeType;
            _oneOfSeveral = oneOfSeveral;
        }

        [Category("Constraint"), DisplayName("Typ")]
        [Description("Distance: fast avstånd. Inside: A ska vara inuti B. Outside: A och B får inte överlappa.")]
        public SceneConstraintType Type
        {
            get => _constraint.Type;
            set
            {
                if (value == _constraint.Type) return;
                if (_changeType(_constraint, value) is { } problem) throw new InvalidOperationException(problem);
            }
        }

        [Category("Constraint"), DisplayName("A (Verlet-id)"), ReadOnly(true)]
        [Description("För Inside är det A som ska vara inuti B.")]
        public int A => _constraint.A;

        [Category("Constraint"), DisplayName("B (Verlet-id)"), ReadOnly(true)]
        public int B => _constraint.B;

        [Category("Constraint"), DisplayName("Avstånd (m)")]
        [Description("Avståndet mellan mittpunkterna. Gäller bara fast avstånd (Distance).")]
        public float? Distance
        {
            get => _constraint.Distance;
            set
            {
                if (!(value > 0f)) throw new ArgumentOutOfRangeException(nameof(value), "Avståndet måste vara större än 0.");
                if (_constraint.Type != SceneConstraintType.Distance)
                {
                    if (_oneOfSeveral) return; // de andra markerade som är fast avstånd får avståndet
                    throw new InvalidOperationException("Bara en constraint för fast avstånd har ett avstånd.");
                }
                _constraint.Distance = value;
            }
        }

        public override string ToString() => $"Constraint {_constraint.Type} {_constraint.A}–{_constraint.B}";
    }
}

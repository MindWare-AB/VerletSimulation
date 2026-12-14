using System.ComponentModel;

namespace VerletEditor
{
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
        [Description("Distance: fast avstånd. Inside: A ska vara inuti B. Outside: A och B får inte överlappa. Angle: vinkeln vid ledpunkten mellan A och B hålls mellan minsta och största vinkel; en vinkel kan inte bytas till en annan typ eller tvärtom.")]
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

        [Category("Constraint"), DisplayName("Ledpunkt (Verlet-id)"), ReadOnly(true)]
        [Description("För Angle: Verleten där vinkeln mellan riktningarna mot A och B mäts.")]
        public int? Joint => _constraint.Joint;

        [Category("Constraint"), DisplayName("Minsta böjning (°)")]
        [Description("För Angle: den minsta tillåtna vinkeln vid ledpunkten, 0–180 grader. 180° är rakt.")]
        public float? MinAngle
        {
            get => _constraint.MinAngle;
            set => SetAngle(value, isMin: true);
        }

        [Category("Constraint"), DisplayName("Största böjning (°)")]
        [Description("För Angle: den största tillåtna vinkeln vid ledpunkten, 0–180 grader. 180° är rakt.")]
        public float? MaxAngle
        {
            get => _constraint.MaxAngle;
            set => SetAngle(value, isMin: false);
        }

        private void SetAngle(float? value, bool isMin)
        {
            if (_constraint.Type != SceneConstraintType.Angle)
            {
                if (_oneOfSeveral) return; // de andra markerade som är vinklar får värdet
                throw new InvalidOperationException("Bara en vinkel har en minsta och en största vinkel.");
            }
            if (value is not float angle || !(angle >= 0f && angle <= 180f))
                throw new ArgumentOutOfRangeException(nameof(value), "Vinkeln måste vara mellan 0 och 180 grader.");
            float other = (isMin ? _constraint.MaxAngle : _constraint.MinAngle) ?? (isMin ? 180f : 0f);
            if (isMin ? angle > other : angle < other)
            {
                if (_oneOfSeveral) return; // gäller bara de markerade vinklar där det går ihop
                throw new ArgumentOutOfRangeException(nameof(value), isMin
                    ? $"Den minsta vinkeln får inte vara större än den största, {other:0.#}°."
                    : $"Den största vinkeln får inte vara mindre än den minsta, {other:0.#}°.");
            }
            if (isMin) _constraint.MinAngle = angle; else _constraint.MaxAngle = angle;
        }

        [Category("Constraint"), DisplayName("Minsta vridning (°)")]
        [Description("För Angle: den minsta tillåtna vridningen av riktningen mot B kring axeln mot A, -180 till 180 grader från referensen. Tom om vridningen är fri.")]
        public float? MinTwist
        {
            get => _constraint.Twist?.Min;
            set => SetTwist(value, isMin: true);
        }

        [Category("Constraint"), DisplayName("Största vridning (°)")]
        [Description("För Angle: den största tillåtna vridningen av riktningen mot B kring axeln mot A, högst 360 grader över den minsta. Den är över 180 när intervallet går förbi 180.")]
        public float? MaxTwist
        {
            get => _constraint.Twist?.Max;
            set => SetTwist(value, isMin: false);
        }

        [Category("Constraint"), DisplayName("Vridning mäts från"), ReadOnly(true)]
        [Description("För Angle: referensaxeln i kroppens lokala koordinatsystem och de tre Verlets det byggs av. X går åt vänster, Y uppåt och Z framåt i kroppen.")]
        public string TwistReference => _constraint.Twist is { } t ? $"{t.Axis} i Verlet {t.Origin}, {t.Left}, {t.Right}" : "";

        private void SetTwist(float? value, bool isMin)
        {
            if (_constraint.Twist is not { } twist)
            {
                if (_oneOfSeveral) return; // de andra markerade som har en vridning får värdet
                throw new InvalidOperationException("Den här constrainten har ingen vridning. Bara vinklar i en kropp från en rörelsefil har en.");
            }
            float min = isMin ? value ?? float.NaN : twist.Min, max = isMin ? twist.Max : value ?? float.NaN;
            if (!(min >= -180f) || !(min <= 180f) || !(max >= min) || !(max <= min + 360f))
            {
                if (_oneOfSeveral) return;
                throw new ArgumentOutOfRangeException(nameof(value), "Den minsta vridningen måste vara mellan -180 och 180 grader, och den största mellan den minsta och 360 grader över den.");
            }
            (twist.Min, twist.Max) = (min, max);
        }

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

        public override string ToString() => _constraint.Type == SceneConstraintType.Angle
            ? $"Constraint Angle {_constraint.A}–{_constraint.Joint}–{_constraint.B}"
            : $"Constraint {_constraint.Type} {_constraint.A}–{_constraint.B}";
    }
}

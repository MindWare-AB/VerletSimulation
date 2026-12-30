using System.ComponentModel;

namespace VerletEditor
{
    /// <summary>
    /// Det som egenskapsfönstret visar för en markerad constraint. Typen visas inte bland egenskaperna utan som rubrik
    /// ovanför fönstret, se EditorForm.UpdatePropertyHeading.
    /// </summary>
    public class ConstraintProperties : ConditionalProperties
    {
        private readonly SceneConstraint _constraint;
        private readonly bool _oneOfSeveral;

        /// <summary>
        /// Bara det som typen använder visas. Alla har A och B. Fixed (Distance) har avståndet, om det är låst och texturen. Inside och Outside har
        /// inget mer. Angle har ledpunkten och minsta och största böjning, och vridningen bara om vinkeln har en, vilket
        /// bara vinklar i en kropp från en rörelsefil har.
        /// </summary>
        protected override bool IsShown(string propertyName) => propertyName switch
        {
            nameof(B) => _constraint.Type != SceneConstraintType.Plane,
            nameof(Corners) or nameof(AtLeast) => _constraint.Type == SceneConstraintType.Plane,
            nameof(Distance) => _constraint.Type is SceneConstraintType.Distance or SceneConstraintType.Plane,
            nameof(Locked) or nameof(Texture) => _constraint.Type == SceneConstraintType.Distance,
            nameof(Joint) or nameof(MinAngle) or nameof(MaxAngle) => _constraint.Type == SceneConstraintType.Angle,
            nameof(MinTwist) or nameof(MaxTwist) or nameof(TwistReference) => _constraint.Type == SceneConstraintType.Angle && _constraint.Twist != null,
            _ => true
        };

        /// <param name="oneOfSeveral">
        /// Sant när flera constraints visas tillsammans. Ett nytt avstånd gäller då de som är fast
        /// avstånd, och de andra hoppas över i stället för att avvisa ändringen för alla.
        /// </param>
        public ConstraintProperties(SceneConstraint constraint, bool oneOfSeveral = false)
        {
            _constraint = constraint;
            _oneOfSeveral = oneOfSeveral;
        }

        [Category("Constraint"), DisplayName("A (Verlet-id)"), ReadOnly(true)]
        [Description("För Inside är det A som ska vara inuti B, och för Plane är det A som hålls på avstånd från sidan.")]
        public int A => _constraint.A;

        [Category("Constraint"), DisplayName("B (Verlet-id)"), ReadOnly(true)]
        public int B => _constraint.B;

        [Category("Constraint"), DisplayName("Sidans hörn (Verlet-id)"), ReadOnly(true)]
        [Description("För Plane: de fyra Verlets som är hörn i sidan som A hålls på avstånd från.")]
        public string Corners => string.Join(", ", _constraint.Corners ?? []);

        [Category("Constraint"), DisplayName("Minsta avstånd"), DefaultValue(false)]
        [Description("För Plane: med True får A vara längre från planet än avståndet, men inte närmare eller på andra sidan, som en boll mot ett golv. Med False hålls avståndet exakt.")]
        public bool AtLeast
        {
            get => _constraint.AtLeast;
            set
            {
                if (_constraint.Type != SceneConstraintType.Plane)
                {
                    if (_oneOfSeveral) return;
                    throw new InvalidOperationException("Bara en constraint för plan har ett minsta avstånd.");
                }
                _constraint.AtLeast = value;
            }
        }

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
        [Description("För Fixed: avståndet mellan mittpunkterna. För Plane: avståndet från A:s mitt till planet genom hörnens mittpunkter, positivt på sidans utsida och negativt på dess insida.")]
        public float? Distance
        {
            get => _constraint.Distance;
            set
            {
                if (_constraint.Type == SceneConstraintType.Plane)
                {
                    if (value is not float away || !float.IsFinite(away)) throw new ArgumentOutOfRangeException(nameof(value), "Avståndet måste vara ett tal.");
                    _constraint.Distance = away;
                    return;
                }
                if (!(value > 0f)) throw new ArgumentOutOfRangeException(nameof(value), "Avståndet måste vara större än 0.");
                if (_constraint.Type != SceneConstraintType.Distance)
                {
                    if (_oneOfSeveral) return; // de andra markerade som är fast avstånd får avståndet
                    throw new InvalidOperationException("Bara en constraint för fast avstånd har ett avstånd.");
                }
                _constraint.Distance = value;
            }
        }

        [Category("Constraint"), DisplayName("Locked"), DefaultValue(true)]
        [Description("Om avståndet är låst. Med True behåller det sin längd i Constraint > Iterate. Med False får Iterate ändra längden, så att den blir vad de andra constraints ger, till exempel för diagonalerna i en kvadrat. I simuleringen hålls längden i båda fallen.")]
        public bool Locked
        {
            get => !_constraint.Unlocked;
            set
            {
                if (_constraint.Type != SceneConstraintType.Distance)
                {
                    if (_oneOfSeveral) return;
                    throw new InvalidOperationException("Bara en constraint för fast avstånd kan låsas.");
                }
                _constraint.Unlocked = !value;
            }
        }

        [Category("Texture"), DisplayName("Texture"), DefaultValue(null)]
        [Description("Bilden som cylindern ritas med i 3D (View > Show 3D). Välj en i listan, eller en egen fil med Välj fil…. Ingen ger den vanliga färgen. Bilden läggs runt cylindern med överkanten mot A och upprepas längs den. Påverkar inte simuleringen.")]
        [Editor(typeof(TextureFileEditor), typeof(System.Drawing.Design.UITypeEditor))]
        public string? Texture
        {
            get => _constraint.Texture;
            set
            {
                if (_constraint.Type != SceneConstraintType.Distance)
                {
                    if (_oneOfSeveral) return;
                    throw new InvalidOperationException("Bara en constraint för fast avstånd har en textur.");
                }
                _constraint.Texture = TextureFileEditor.Check(value);
            }
        }

        public override string ToString() => _constraint.Type == SceneConstraintType.Angle
            ? $"Constraint Angle {_constraint.A}–{_constraint.Joint}–{_constraint.B}"
            : _constraint.Type == SceneConstraintType.Plane ? $"Constraint Plane {_constraint.A} – {Corners}"
            : $"Constraint {_constraint.Type} {_constraint.A}–{_constraint.B}";
    }
}

using System.ComponentModel;

namespace VerletEditor
{
    /// <summary>
    /// Det som egenskapsfönstret visar för en markerad rörelse: en constraint av typen Motion på en kropps omslutande
    /// Verlet, se MotionConstraints. Rörelsefilen visas men ändras inte. Skalan, styrkan och dämpningen kan ändras och
    /// sparas med scenen. En ny skala skalar hela kroppen lika mycket, via <paramref name="scaleBody"/>, så att kroppen
    /// och målen i dragningen har samma storlek. En ny styrka eller dämpning gäller direkt i ett pågående test, eftersom
    /// simuleringens MotionConstraint läser dem från constrainten i varje delsteg.
    /// </summary>
    public class MotionConstraintProperties
    {
        private readonly SceneConstraint _constraint;
        private readonly Action<SceneConstraint, float> _scaleBody;

        /// <param name="scaleBody">Skalar allt i kroppens omslutande Verlet, och därmed rörelsens skala, med faktorn.</param>
        public MotionConstraintProperties(SceneConstraint constraint, Action<SceneConstraint, float> scaleBody)
        {
            _constraint = constraint;
            _scaleBody = scaleBody;
        }

        private SceneMotion? Motion => MotionConstraints.MotionOf(_constraint);

        [Category("Rörelse"), DisplayName("Typ"), ReadOnly(true)]
        [Description("Rörelsen för en kropp. Den kan inte bytas till en annan typ; ta bort den med Delete.")]
        public SceneConstraintType Type => _constraint.Type;

        [Category("Rörelse"), DisplayName("Omslutande Verlet (id)"), ReadOnly(true)]
        [Description("Kroppens omslutande Verlet, som rörelsen hör till.")]
        public int A => _constraint.A;

        [Category("Rörelse"), DisplayName("Rot-Verlet (id)"), ReadOnly(true)]
        [Description("Kroppens rot, som lederna dras mot sin plats från.")]
        public int B => _constraint.B;

        [Category("Rörelsefil"), DisplayName("Källa"), ReadOnly(true)]
        public string Source => Motion?.Source ?? "";

        [Category("Rörelsefil"), DisplayName("Rörelse (amc)"), ReadOnly(true)]
        public string MotionFile => Motion?.MotionFile ?? "";

        [Category("Rörelsefil"), DisplayName("Skelett (asf)"), ReadOnly(true)]
        public string SkeletonFile => Motion?.SkeletonFile ?? "";

        [Category("Rörelsefil"), DisplayName("Bildrutor"), ReadOnly(true)]
        public int Frames => Motion?.Frames.Count ?? 0;

        [Category("Rörelsefil"), DisplayName("Bildfrekvens (1/s)"), ReadOnly(true)]
        public double FrameRate => Motion?.FrameRate ?? 0;

        [Category("Rörelsefil"), DisplayName("Leder"), ReadOnly(true)]
        public int Joints => _constraint.Joints?.Count ?? 0;

        [Category("Rörelsefil"), DisplayName("Vridning runt Y (°)"), ReadOnly(true)]
        [Description("Hur mycket rörelsen är vriden runt Y-axeln så att kroppen går i x-led.")]
        public double Heading => Math.Round((Motion?.Heading ?? 0) * 180.0 / Math.PI, 2);

        [Category("Rörelse"), DisplayName("Skalfaktor")]
        [Description("Meter i scenen per längdenhet i rörelsefilen. En ny skalfaktor skalar hela kroppen lika mycket: lederna, deras radier, de fasta avstånden och den omslutande Verleten, så att kroppen och målen har samma storlek.")]
        public double Scale
        {
            get => _constraint.Scale ?? 0;
            set
            {
                if (!(value > 0) || !double.IsFinite(value))
                    throw new ArgumentOutOfRangeException(nameof(value), "Skalfaktorn måste vara större än 0.");
                double old = _constraint.Scale ?? 0;
                if (!(old > 0)) { _constraint.Scale = value; return; }
                if (value == old) return;
                _scaleBody(_constraint, (float)(value / old));
                // Kroppen och skalan har skalats med faktorn i float; skalan blir exakt det valda värdet.
                _constraint.Scale = value;
            }
        }

        [Category("Rörelse"), DisplayName("Styrka (%)")]
        [Description("Hur stor del av avståndet till målet i rörelsens aktuella bildruta som varje led dras i varje delsteg, räknat från rot-Verleten, 0–100 %. 0 stänger av dragningen. Standard 5 %.")]
        public float Strength
        {
            get => MathF.Round(MotionConstraints.StrengthOf(_constraint) * 100f, 3);
            set
            {
                if (!(value >= 0f && value <= 100f))
                    throw new ArgumentOutOfRangeException(nameof(value), "Styrkan måste vara mellan 0 och 100 %.");
                _constraint.Strength = value / 100f;
            }
        }

        [Category("Rörelse"), DisplayName("Dämpning (1/s)")]
        [Description("Hur snabbt skakningar inne i kroppen dör ut: varje Verlets hastighet i förhållande till kroppens gemensamma hastighet krymps så att exp(−dämpning · t) är kvar efter t sekunder, så 1 tar bort 63 % per sekund och 3 tar bort 95 %. Kroppens gemensamma rörelse, att den går, faller och studsar som helhet, dämpas inte, och inte heller dragningen mot rörelsen. Rimligt 0–10: 0 dämpar inte, 3–10 lugnar darrningar i lederna; högre värden gör lite mer, eftersom det mesta av ledernas fart är själva gången. Läses i varje steg, så en ändring gäller direkt.")]
        public float Damping
        {
            get => MotionConstraints.DampingOf(_constraint);
            set
            {
                if (!(value >= 0f) || !float.IsFinite(value))
                    throw new ArgumentOutOfRangeException(nameof(value), "Dämpningen måste vara 0 eller större.");
                _constraint.Damping = value;
            }
        }
    }
}

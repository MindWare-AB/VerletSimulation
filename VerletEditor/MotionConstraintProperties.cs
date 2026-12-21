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
    /// <summary>
    /// Energin i testet, i joule: hela simuleringens rörelseenergi, och kroppens rörelseenergi och lägesenergi, som är null
    /// om kroppen inte har någon rörelse i testet.
    /// </summary>
    public readonly record struct MotionEnergy(float SceneKinetic, float? BodyKinetic, float? BodyPotential);

    public class MotionConstraintProperties : ConditionalProperties
    {
        /// <summary>
        /// Aktuell bildruta och energin visas bara medan ett test pågår, eftersom de annars är tomma. Uppgifterna från
        /// rörelsefilen visas bara när filen finns inläst.
        /// </summary>
        protected override bool IsShown(string propertyName) => propertyName switch
        {
            nameof(CurrentFrame) => _currentFrame() != null,
            nameof(SceneKineticEnergy) => _energy() != null,
            nameof(BodyKineticEnergy) or nameof(BodyPotentialEnergy) or nameof(BodyMechanicalEnergy) => _energy() is { BodyKinetic: not null },
            nameof(Source) or nameof(MotionFile) or nameof(SkeletonFile) or nameof(Frames) or nameof(FrameRate) or nameof(Heading) => Motion != null,
            _ => true
        };

        private readonly SceneConstraint _constraint;
        private readonly Action<SceneConstraint, float> _scaleBody;
        private readonly Func<int?> _currentFrame;
        private readonly Func<MotionEnergy?> _energy;

        /// <param name="scaleBody">Skalar allt i kroppens omslutande Verlet, och därmed rörelsens skala, med faktorn.</param>
        /// <param name="currentFrame">Bildrutan som testet spelar nu, räknad från 1, eller null utan test.</param>
        /// <param name="energy">Energin i testet just nu, eller null utan test.</param>
        public MotionConstraintProperties(SceneConstraint constraint, Action<SceneConstraint, float> scaleBody, Func<int?> currentFrame,
                                          Func<MotionEnergy?> energy)
        {
            _constraint = constraint;
            _scaleBody = scaleBody;
            _currentFrame = currentFrame;
            _energy = energy;
        }

        private static double? Joule(float? value) => value is float v && float.IsFinite(v) ? Math.Round(v, 1) : null;

        [Category("Energi"), DisplayName("Rörelseenergi, hela scenen (J)"), ReadOnly(true)]
        [Description("Summan av ½·m·v² över alla rörliga Verlets i testet just nu. Tom innan Test > Iterate har startat. Växer den hela tiden tillförs energi som inte försvinner.")]
        public double? SceneKineticEnergy => Joule(_energy()?.SceneKinetic);

        [Category("Energi"), DisplayName("Rörelseenergi, kroppen (J)"), ReadOnly(true)]
        [Description("½·m·v² för kroppens rot och leder. Den växer när kroppen faller och sjunker när den slår i, så den är inte konstant ens utan fel; se Mekanisk energi.")]
        public double? BodyKineticEnergy => Joule(_energy()?.BodyKinetic);

        [Category("Energi"), DisplayName("Lägesenergi, kroppen (J)"), ReadOnly(true)]
        [Description("m·g·y för kroppens rot och leder, räknat från y = 0, så den är negativ under origo, t.ex. i skålen.")]
        public double? BodyPotentialEnergy => Joule(_energy()?.BodyPotential);

        [Category("Energi"), DisplayName("Mekanisk energi, kroppen (J)"), ReadOnly(true)]
        [Description("Rörelseenergin plus lägesenergin för kroppen. Den ska hållas ungefär konstant över tid: gången för upp kroppen längs skålens sluttning och stötar mot skålen tar bort energi, så den svänger, men den ska inte växa.")]
        public double? BodyMechanicalEnergy => _energy() is { BodyKinetic: float k, BodyPotential: float p } ? Joule(k + p) : null;

        private SceneMotion? Motion => MotionConstraints.MotionOf(_constraint);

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

        [Category("Rörelse"), DisplayName("Aktuell bildruta"), ReadOnly(true)]
        [Description("Bildrutan i rörelsefilen som testet spelar nu, räknad från 1. Tom innan Test > Iterate har startat. Följer med medan testet går.")]
        public int? CurrentFrame => _currentFrame();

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

using System.ComponentModel;

namespace VerletEditor
{
    public class VerletProperties : ConditionalProperties
    {
        private readonly SceneVerlet _verlet;

        // En fäst Verlet är oändligt tung i fysiken (Verlet.InverseMass är 0), så dess massa används inte och döljs.
        protected override bool IsShown(string propertyName) => !(propertyName == nameof(Mass) && _verlet.Pinned);

        // Ändrar radien i editorn: bara Verletens egen, inte det som ligger inuti, se SceneComposites.SetRadius.
        private readonly Action<SceneVerlet, float>? _setRadius;

        public VerletProperties(SceneVerlet verlet, Action<SceneVerlet, float>? setRadius = null)
        {
            _verlet = verlet;
            _setRadius = setRadius;
        }

        // Id visas inte bland egenskaperna utan som rubrik ovanför fönstret, "Verlet 12"; se EditorForm.UpdatePropertyHeading.

        [Category("Egenskaper"), DisplayName("Radie (m)")]
        [Description("Klotets radie i meter. Måste vara större än 0. Inre Verlets ändras inte, så den kan inte bli mindre än att de ryms.")]
        public float Radius
        {
            get => _verlet.Radius;
            set
            {
                if (!(value > 0f)) throw new ArgumentOutOfRangeException(nameof(value), "Radien måste vara större än 0.");
                if (_setRadius != null) _setRadius(_verlet, value);
                else _verlet.Radius = value;
            }
        }

        [Category("Egenskaper"), DisplayName("Massa (kg)")]
        [Description("Massa i kilogram. Måste vara större än 0. Visas inte när Verleten är fäst (Pinned), eftersom den då är oändligt tung; värdet finns kvar och visas igen när Pinned stängs av.")]
        public float Mass
        {
            get => _verlet.Mass;
            set => _verlet.Mass = value > 0f ? value : throw new ArgumentOutOfRangeException(nameof(value), "Massan måste vara större än 0.");
        }

        [Category("Egenskaper"), DisplayName("Färg"), Browsable(false)] // editorn ritar alla Verlets i det fasta färgschemat, se VerletCore.ColorScheme
        public Color Color
        {
            get => _verlet.Color;
            set => _verlet.Color = value;
        }

        [Category("Egenskaper"), DisplayName("Pinned"), RefreshProperties(RefreshProperties.All)] // Mass döljs eller visas
        [Description("En fäst (pinned) Verlet påverkas varken av gravitation, kollisioner eller constraints och rör sig därför aldrig i simuleringen. En fäst Verlet med något inuti ritas som en blå ring utan fyllning. En tom Verlet, och en som inte är fäst, fylls med ljusare blått; gult när den är markerad. Hette förut Heavy; äldre scenfiler med \"heavy\" läses fortfarande in.")]
        public bool Pinned
        {
            get => _verlet.Pinned;
            set => _verlet.Pinned = value;
        }

        [Category("Egenskaper"), DisplayName("Visa rutnät")]
        [Description("Ritar ett klotrutnät på Verletens yta, med längd- och breddgrader kring y-axeln, som vrids med kameran, så att det syns från vilket håll Verleten visas. Av som standard. Sparas med scenen och påverkar inte simuleringen.")]
        [DefaultValue(false)]
        public bool ShowGrid
        {
            get => _verlet.ShowGrid;
            set => _verlet.ShowGrid = value;
        }

        [Category("Texture"), DisplayName("Texture"), DefaultValue(null)]
        [Description("Bilden som klotet ritas med i 3D (View > Show 3D). Välj en i listan, eller en egen fil med Välj fil…. Ingen ger den vanliga färgen. Bilden läggs runt klotet med överkanten uppåt. Påverkar inte simuleringen.")]
        [Editor(typeof(TextureFileEditor), typeof(System.Drawing.Design.UITypeEditor))]
        public string? Texture
        {
            get => _verlet.Texture;
            set => _verlet.Texture = TextureFileEditor.Check(value);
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

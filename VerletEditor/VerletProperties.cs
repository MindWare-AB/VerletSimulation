using System.ComponentModel;

namespace VerletEditor
{
    public class VerletProperties : ConditionalProperties
    {
        private readonly SceneVerlet _verlet;

        // En fäst Verlet är oändligt tung i fysiken (Verlet.InverseMass är 0), så dess massa används inte och döljs. Utan textur finns inget att skala.
        protected override bool IsShown(string propertyName) => propertyName switch
        {
            nameof(Mass) => !_verlet.Pinned,
            nameof(TextureScale) => _verlet.Texture != null,
            _ => true
        };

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

        [Category("Texture"), DisplayName("Texture"), DefaultValue(null), RefreshProperties(RefreshProperties.All)] // Transparent kan ändras
        [Description("Bilden som klotet ritas med i 3D (View > Show 3D). Välj en i listan, eller en egen fil med Välj fil…. Ingen ger den vanliga färgen. Bilden läggs runt klotet med överkanten uppåt. Påverkar inte simuleringen.")]
        [Editor(typeof(TextureFileEditor), typeof(System.Drawing.Design.UITypeEditor))]
        public string? Texture
        {
            get => _verlet.Texture;
            set => _verlet.Texture = TextureFileEditor.Check(value);
        }

        [Category("Texture"), DisplayName("Texture Scale"), DefaultValue(1f)]
        [Description("Hur stort klotet med bilden ritas i 3D, som andel av radien: 1 är hela och 0,5 halva. Det är Verletarna inuti som stöter i skålen, så en mindre bild sticker inte ut ur den. Visas när Verleten har en textur. Påverkar inte simuleringen.")]
        public float TextureScale
        {
            get => _verlet.TextureScale ?? 1f;
            set => _verlet.TextureScale = !(value > 0f && float.IsFinite(value)) ? throw new ArgumentOutOfRangeException(nameof(value), "Texture Scale måste vara större än 0.")
                : value == 1f ? null : value; // hela storleken sparas inte
        }

        [Category("Texture"), DisplayName("Transparent")]
        [Description("Om det som ligger inuti Verleten syns i 3D (View > Show 3D). False döljer det, och då går det inte heller att klicka på där. Från början False när Verleten har en textur och True när den inte har det. I 2D syns alltid allt. Påverkar inte simuleringen.")]
        public bool Transparent
        {
            get => _verlet.IsTransparent;
            set => _verlet.Transparent = value == (_verlet.Texture == null) ? null : value; // grundvärdet sparas inte
        }

        private bool ShouldSerializeTransparent() => _verlet.Transparent != null; // fet stil och Reset i egenskapsfönstret
        private void ResetTransparent() => _verlet.Transparent = null;

        [Category("Position"), DisplayName("x (m)")]
        [Description("Mittpunkten i meter. Allt som ligger inuti den valda Verleten flyttas lika mycket.")]
        public float X
        {
            get => _verlet.X;
            set => _verlet.X = Finite(value);
        }

        [Category("Position"), DisplayName("y (m)")]
        [Description("Höjd i meter; y är uppåt och gravitationen verkar nedåt i y. Allt som ligger inuti den valda Verleten flyttas lika mycket.")]
        public float Y
        {
            get => _verlet.Y;
            set => _verlet.Y = Finite(value);
        }

        [Category("Position"), DisplayName("z (m)")]
        [Description("Djup i meter. Allt som ligger inuti den valda Verleten flyttas lika mycket.")]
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

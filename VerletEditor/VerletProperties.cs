using System.ComponentModel;

namespace VerletEditor
{
    /// <summary>
    /// Det som egenskapsfönstret (PropertyGrid) visar för en markerad Verlet. Egenskaperna skrivs
    /// direkt till SceneVerlet; ogiltiga värden avvisas med ett undantag, som PropertyGrid visar
    /// och sedan återställer värdet efter. Id kan inte ändras, eftersom constraints pekar på det.
    /// </summary>
    public class VerletProperties : ConditionalProperties
    {
        private readonly SceneVerlet _verlet;

        // En fäst Verlet är oändligt tung i fysiken (Verlet.InverseMass är 0), så dess massa används inte och döljs. Utan textur finns inget att skala, och ingen friktion.
        protected override bool IsShown(string propertyName) => propertyName switch
        {
            nameof(Mass) => !_verlet.Pinned,
            nameof(TextureScale) or nameof(Friction) => _verlet.Texture != null,
            nameof(SharedFrom) => _verlet.SharedFrom != null,
            _ => true
        };

        // Ändrar radien i editorn: bara Verletens egen, inte det som ligger inuti, se SceneComposites.SetRadius.
        private readonly Action<SceneVerlet, float>? _setRadius;

        // Den Texture Scale som passar det som är inuti Verleten, se TextureFit.
        private readonly Func<SceneVerlet, float>? _fittingScale;

        public VerletProperties(SceneVerlet verlet, Action<SceneVerlet, float>? setRadius = null, Func<SceneVerlet, float>? fittingScale = null)
        {
            _fittingScale = fittingScale;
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

        [Category("Egenskaper"), DisplayName("Shared From"), RefreshProperties(RefreshProperties.All)]
        [Description("Den gemensamma filen i Data/VerletEditor som Verleten hämtas från när scenen öppnas, med radie, massa, textur och allt inuti. Ändras Verleten här frågar Save om den gemensamma ska ändras. Töm fältet för att göra den till en egen Verlet i den här scenen.")]
        public string? SharedFrom
        {
            get => _verlet.SharedFrom;
            set => _verlet.SharedFrom = string.IsNullOrWhiteSpace(value) ? null : value.Trim() == _verlet.SharedFrom ? _verlet.SharedFrom
                : throw new ArgumentException("Fältet kan bara tömmas. Lägg till en annan gemensam Verlet med Verlet > Add...");
        }

        [Category("Texture"), DisplayName("Texture"), DefaultValue(null), RefreshProperties(RefreshProperties.All)] // Transparent kan ändras
        [Description("Bilden som klotet ritas med i 3D (View > Show 3D). Välj en i listan, eller en egen fil med Välj fil…. Ingen ger den vanliga färgen. Bilden läggs runt klotet med överkanten uppåt. En Verlet med textur har friktion i simuleringen, se Friction.")]
        [Editor(typeof(TextureFileEditor), typeof(System.Drawing.Design.UITypeEditor))]
        public string? Texture
        {
            get => _verlet.Texture;
            set
            {
                bool had = _verlet.Texture != null;
                _verlet.Texture = TextureFileEditor.Check(value);
                // En ny textur får den skala som passar. Byts bilden behålls skalan, och utan bild finns ingen.
                if (_verlet.Texture == null) (_verlet.TextureScale, _verlet.Friction) = (null, null);
                else if (!had) TextureScale = FittingScale;
            }
        }

        private float FittingScale => _fittingScale?.Invoke(_verlet) ?? 1f;

        [Category("Texture"), DisplayName("Texture Scale")]
        [Description("Hur stort klotet med bilden ritas i 3D, som andel av radien: 1 är hela och 0,5 halva. Det är Verletarna inuti som stöter i skålen, så en mindre bild sticker inte ut ur den. När en textur läggs på räknas värdet ut så att bilden precis inte sticker ut. Ta bort texturen och lägg på den igen för att räkna ut det på nytt. Visas när Verleten har en textur. Påverkar inte simuleringen.")]
        public float TextureScale
        {
            get => _verlet.TextureScale ?? 1f;
            set => _verlet.TextureScale = !(value > 0f && float.IsFinite(value)) ? throw new ArgumentOutOfRangeException(nameof(value), "Texture Scale måste vara större än 0.")
                : value == 1f ? null : value; // hela storleken sparas inte
        }

        private bool ShouldSerializeTextureScale() => TextureScale != FittingScale; // fet stil i egenskapsfönstret
        private void ResetTextureScale() => TextureScale = FittingScale;

        [Category("Texture"), DisplayName("Friction")]
        [Description("Friktionen i simuleringen mot allt som Verleten, eller det som ligger inuti den, rör vid: 0 är ingen, som för Verletar utan textur, 0,5 är som en fotboll och 1 är mycket. En ensam boll rullar av den, och flera som sitter ihop bromsas och tumlar. Rör två vid varandra gäller den största. Visas när Verleten har en textur.")]
        public float Friction
        {
            get => _verlet.UsedFriction;
            set => _verlet.Friction = !(value >= 0f && float.IsFinite(value)) ? throw new ArgumentOutOfRangeException(nameof(value), "Friction måste vara 0 eller större.")
                : value == VerletCore.Friction.Textured ? null : value; // grundvärdet sparas inte
        }

        private bool ShouldSerializeFriction() => _verlet.Friction != null; // fet stil och Reset i egenskapsfönstret
        private void ResetFriction() => _verlet.Friction = null;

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

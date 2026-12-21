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
    public class NewVerletProperties(SceneVerlet verlet) : ConditionalProperties
    {
        // Massan döljs när nästa nya Verlet ska vara fäst, som för en markerad Verlet; se VerletProperties.
        protected override bool IsShown(string propertyName) => !(propertyName == nameof(Mass) && verlet.Pinned);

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

        [Category("Ny Verlet"), DisplayName("Färg"), Browsable(false)] // editorn ritar alla Verlets i det fasta färgschemat, se VerletCore.ColorScheme
        public Color Color
        {
            get => verlet.Color;
            set => verlet.Color = value;
        }

        [Category("Ny Verlet"), DisplayName("Pinned"), RefreshProperties(RefreshProperties.All)] // Mass döljs eller visas
        [Description("Om nästa nya Verlet ska vara fäst (pinned): den påverkas varken av gravitation, kollisioner eller constraints och rör sig därför aldrig.")]
        public bool Pinned
        {
            get => verlet.Pinned;
            set => verlet.Pinned = value;
        }

        [Category("Ny Verlet"), DisplayName("Transparent")]
        [Description("Om nästa nya Verlet ska vara genomskinlig: den ritas bara som en kantlinje utan fyllning, så att det som ligger inuti syns.")]
        public bool Transparent
        {
            get => verlet.Transparent;
            set => verlet.Transparent = value;
        }
    }
}

using System.ComponentModel;

namespace VerletEditor
{
    /// <summary>Det som egenskapsfönstret visar för en markerad sida.</summary>
    public class SideProperties(SceneSide side)
    {
        [Category("Side"), DisplayName("Hörn (Verlet-id)"), ReadOnly(true)]
        [Description("Verletarna i hörnen: bildens övre vänstra, övre högra, nedre högra och nedre vänstra hörn, sedda från utsidan.")]
        public string Corners => string.Join(", ", side.Corners);

        [Category("Texture"), DisplayName("Texture"), DefaultValue(null)]
        [Description("Bilden som täcker sidan i 3D (View > Show 3D). Välj en i listan, eller en egen fil med Välj fil…. Ingen ger den vanliga färgen. Bildens hörn följer med Verletarna, så att den töjs och vrids med dem. Påverkar inte simuleringen.")]
        [Editor(typeof(TextureFileEditor), typeof(System.Drawing.Design.UITypeEditor))]
        public string? Texture
        {
            get => side.Texture;
            set => side.Texture = TextureFileEditor.Check(value);
        }

        public override string ToString() => $"Side {side.Id}";
    }
}

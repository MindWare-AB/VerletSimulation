using System.ComponentModel;

namespace VerletEditor
{
    /// <summary>Det som egenskapsfönstret visar för en markerad yta (Surface) eller volym (Volume).</summary>
    public class FigureProperties(SceneFigure figure)
    {
        [Category("Hörn"), DisplayName("Hörn (Verlet-id)"), ReadOnly(true)]
        [Description("Verletarna i hörnen. För en Surface, sedda från utsidan: mitt på bildens överkant, bildens nedre högra hörn och det nedre vänstra.")]
        public string Corners => string.Join(", ", figure.Corners);

        [Category("Texture"), DisplayName("Texture"), DefaultValue(null)]
        [Description("Bilden som täcker ytan i 3D (View > Show 3D), eller var och en av volymens fyra trianglar. Välj en i listan, eller en egen fil med Välj fil…. Ingen ger den vanliga färgen. Bilden är fäst i hörnen, så att den töjs och vrids med Verletarna. Påverkar inte simuleringen.")]
        [Editor(typeof(TextureFileEditor), typeof(System.Drawing.Design.UITypeEditor))]
        public string? Texture
        {
            get => figure.Texture;
            set => figure.Texture = TextureFileEditor.Check(value);
        }

        public override string ToString() => figure.Name;
    }
}

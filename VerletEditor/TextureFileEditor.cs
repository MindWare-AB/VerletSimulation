using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms.Design;

namespace VerletEditor
{
    /// <summary>
    /// Listan vid Texture i egenskapsfönstret: ingen textur, en av dem som följer med programmet, eller en egen bildfil.
    /// </summary>
    internal sealed class TextureFileEditor : FileNameEditor
    {
        /// <summary>
        /// Sökvägen som har skrivits eller valts, eller null om fältet är tomt. Kastar ArgumentException, som egenskapsfönstret
        /// visar, om det varken är en textur som följer med programmet eller hela sökvägen till en bild som går att läsa.
        /// </summary>
        internal static string? Check(string? value)
        {
            string file = value?.Trim().Trim('"') ?? ""; // Windows "Kopiera som sökväg" ger citattecken
            if (file.Length == 0) return null;
            if (ITextured.IsResource(file))
                return SceneTexture.Resources.FirstOrDefault(r => r.Equals(file, StringComparison.OrdinalIgnoreCase)) ?? throw new ArgumentException($"Texturen finns inte i programmet: {file}");
            if (!Path.IsPathFullyQualified(file)) throw new ArgumentException("Välj en textur i listan, eller ange hela sökvägen till bildfilen.");
            if (!File.Exists(file)) throw new ArgumentException($"Filen finns inte: {file}");
            if (SceneTexture.Get(file) == null) throw new ArgumentException($"Filen går inte att läsa som en bild: {file}");
            return file;
        }

        private const string None = "Ingen", Browse = "Välj fil…";

        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext? context) => UITypeEditorEditStyle.DropDown;

        public override object? EditValue(ITypeDescriptorContext? context, IServiceProvider provider, object? value)
        {
            if (provider.GetService(typeof(IWindowsFormsEditorService)) is not IWindowsFormsEditorService service) return value;
            using var list = new ListBox { BorderStyle = BorderStyle.None, IntegralHeight = false };
            list.Items.Add(None);
            foreach (string texture in SceneTexture.Resources) list.Items.Add(texture);
            list.Items.Add(Browse);
            list.Height = list.PreferredHeight;
            list.SelectedItem = value is string { Length: > 0 } current ? current : None; // en egen fil finns inte i listan

            string? chosen = null;
            void Choose()
            {
                chosen = list.SelectedItem as string;
                service.CloseDropDown();
            }
            list.MouseClick += (_, e) => { if (list.IndexFromPoint(e.Location) >= 0) Choose(); };
            list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) Choose(); };
            service.DropDownControl(list);

            return chosen switch
            {
                null => value, // stängd utan val
                None => null,
                // Filväljaren tål inte en resurs som filnamn, och får därför börja tom då. Avbryter man behålls värdet.
                Browse => base.EditValue(context, provider, value is string file && Path.IsPathFullyQualified(file) ? file : null) ?? value,
                _ => chosen
            };
        }

        protected override void InitializeDialog(OpenFileDialog dialog)
        {
            base.InitializeDialog(dialog);
            dialog.Title = "Texture";
            dialog.InitialDirectory = DataFolder.Find(DataFolder.Textures) ?? "";
            dialog.Filter = "Bilder (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|Alla filer (*.*)|*.*";
        }
    }
}

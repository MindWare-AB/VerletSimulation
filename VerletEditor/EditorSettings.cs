using System.Text.Json;

namespace VerletEditor
{
    /// <summary>
    /// Inställningar som sparas mellan körningar av editorn, i settings.json under %LOCALAPPDATA%\VerletEditor.
    /// En fil som saknas eller inte går att läsa ger standardvärdena; ett fel när filen sparas ignoreras.
    /// </summary>
    internal sealed class EditorSettings
    {
        /// <summary>Bredden på den högra kolumnen med egenskapsfönstret och trädet, i pixlar, eller null för standardbredden.</summary>
        public int? PropertyPanelWidth { get; set; }

        /// <summary>Scenfilen som senast öppnades eller sparades, för File > Reopen, eller null om ingen har öppnats.</summary>
        public string? LastScene { get; set; }

        /// <summary>Filen med inställningarna. Ett prov kan använda en egen.</summary>
        internal static string FilePath { get; set; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VerletEditor", "settings.json");

        public static EditorSettings Load()
        {
            try
            {
                return JsonSerializer.Deserialize<EditorSettings>(File.ReadAllText(FilePath)) ?? new EditorSettings();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return new EditorSettings();
            }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Inställningarna är inte viktiga nog att störa användaren med ett felmeddelande.
            }
        }
    }
}

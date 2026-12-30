namespace VerletCore
{
    /// <summary>
    /// Scenfilernas filändelser: .verlet för en scen från VerletEditor, och .scen för en som VerletSimulation har sparat, så att den
    /// inte skriver över editorns. Innehållet är likadant, JSON, och båda programmen öppnar och sparar båda. Ändelserna är egna så att de inte blandas ihop med andra
    /// JSON-filer. Till och med version 4.18 hette de .json, och sådana filer går fortfarande att öppna.
    /// </summary>
    public static class SceneFileName
    {
        /// <summary>Filändelsen för en scen från VerletEditor, utan punkt.</summary>
        public const string Extension = "verlet";

        /// <summary>Filändelsen för en scen som VerletSimulation har sparat, utan punkt.</summary>
        public const string SimulatedExtension = "scen";

        private const string OldExtension = "json";

        /// <summary>Filtyperna i programmens fildialoger för att öppna en scen.</summary>
        public const string OpenFilter = $"Scener (*.{Extension}, *.{SimulatedExtension})|*.{Extension};*.{SimulatedExtension}|Äldre scenfiler (*.{OldExtension})|*.{OldExtension}|Alla filer (*.*)|*.*";

        private const string SaveFilter = $"Verlet-filer (*.{Extension})|*.{Extension}|Simulerade scener (*.{SimulatedExtension})|*.{SimulatedExtension}|Alla filer (*.*)|*.*";

        /// <summary>
        /// Fildialogen för att spara scenen med <paramref name="fileName"/> som förslag. Filtypen som är vald är den som förslaget har,
        /// annars lägger Windows till den andra ändelsen efter namnet.
        /// </summary>
        public static SaveFileDialog SaveDialog(string title, string fileName, string folder)
        {
            bool simulated = IsSimulated(fileName);
            return new SaveFileDialog
            {
                Title = title, Filter = SaveFilter, FilterIndex = simulated ? 2 : 1, DefaultExt = simulated ? SimulatedExtension : Extension,
                FileName = fileName, InitialDirectory = folder
            };
        }

        /// <summary>Om filen har ändelsen för en scen som VerletSimulation har sparat, .scen.</summary>
        public static bool IsSimulated(string path) => string.Equals(Path.GetExtension(path), "." + SimulatedExtension, StringComparison.OrdinalIgnoreCase);

        /// <summary>Om filen har den gamla ändelsen, .json.</summary>
        public static bool IsOld(string path) => string.Equals(Path.GetExtension(path), "." + OldExtension, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Namnet som föreslås när scenen i <paramref name="path"/> sparas: dess eget, med .verlet i stället för .json, eller
        /// <paramref name="fallback"/> om den inte har någon fil.
        /// </summary>
        public static string Suggest(string? path, string fallback = "") =>
            path == null ? fallback : Path.GetFileName(IsOld(path) ? Path.ChangeExtension(path, Extension) : path);

        /// <summary>
        /// Sökvägen till scenen <paramref name="name"/>, utan ändelse, i mappen: .verlet-filen, eller .json-filen om bara den finns.
        /// </summary>
        public static string In(string folder, string name)
        {
            string path = Path.Combine(folder, $"{name}.{Extension}"), old = Path.Combine(folder, $"{name}.{OldExtension}");
            return !File.Exists(path) && File.Exists(old) ? old : path;
        }
    }
}

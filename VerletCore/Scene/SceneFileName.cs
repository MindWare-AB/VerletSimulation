namespace VerletCore
{
    /// <summary>
    /// Scenfilernas filändelse, .verlet. Innehållet är JSON; ändelsen är en egen så att de inte blandas ihop med andra
    /// JSON-filer. Till och med version 4.18 hette de .json, och sådana filer går fortfarande att öppna.
    /// </summary>
    public static class SceneFileName
    {
        /// <summary>Filändelsen, utan punkt.</summary>
        public const string Extension = "verlet";

        private const string OldExtension = "json";

        /// <summary>Filtyperna i programmens fildialoger för att öppna en scen.</summary>
        public const string OpenFilter = $"Verlet-filer (*.{Extension})|*.{Extension}|Äldre scenfiler (*.{OldExtension})|*.{OldExtension}|Alla filer (*.*)|*.*";

        /// <summary>Filtyperna i programmens fildialoger för att spara en scen.</summary>
        public const string SaveFilter = $"Verlet-filer (*.{Extension})|*.{Extension}|Alla filer (*.*)|*.*";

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

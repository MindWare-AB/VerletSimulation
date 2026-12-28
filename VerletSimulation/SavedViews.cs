using System.Text.Json;

namespace VerletSimulation;

/// <summary>
/// Vyn som varje scenfil hade när den lämnades, i en fil per användare, så att den visas likadant nästa gång. Scenfilerna ändras
/// inte. Går filen inte att läsa eller skriva visas scenerna som när de öppnas första gången.
/// </summary>
public class SavedViews(string file)
{
    /// <summary>Filen där vyerna sparas: %LOCALAPPDATA%\VerletSimulation\views.json.</summary>
    public static string DefaultFile { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VerletSimulation", "views.json");

    /// <summary>Vyn som scenfilen <paramref name="scene"/> lämnades med, eller null.</summary>
    public SavedView? Find(string scene) =>
        Load().GetValueOrDefault(Path.GetFullPath(scene)) is { } view && view.IsValid() ? view : null;

    /// <summary>Sparar vyn för scenfilen <paramref name="scene"/>. Vyer för scenfiler som inte längre finns tas bort.</summary>
    public void Remember(string scene, SavedView view)
    {
        if (!view.IsValid()) return;
        var views = Load();
        views[Path.GetFullPath(scene)] = view;
        foreach (var gone in views.Keys.Where(path => !File.Exists(path)).ToList()) views.Remove(gone);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, JsonSerializer.Serialize(views, Indented));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private Dictionary<string, SavedView> Load()
    {
        var views = new Dictionary<string, SavedView>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (File.Exists(file))
                foreach (var (path, view) in JsonSerializer.Deserialize<Dictionary<string, SavedView>>(File.ReadAllText(file)) ?? [])
                    if (view != null) views[path] = view;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException) { }
        return views;
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore;

/// <summary>Sparar en <see cref="SavedScene"/> i en JSON-fil och läser den därifrån.</summary>
public static class SavedSceneFile
{
    /// <summary>Värdet i fältet "format" som märker en VerletSimulation-fil.</summary>
    public const string FormatName = "VerletSimulation";

    // Programmet hette VerletMotion till och med version 4.12, och filer som det sparade går fortfarande att öppna.
    private const string OldFormatName = "VerletMotion";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters = { new SavedArrayConverter<float>(), new SavedArrayConverter<double>() },
    };

    /// <summary>Sparar <paramref name="saved"/> i filen <paramref name="path"/>, som ersätts om den finns.</summary>
    public static void Save(string path, SavedScene saved) =>
        File.WriteAllText(path, JsonSerializer.Serialize(saved, JsonOptions) + Environment.NewLine);

    /// <summary>
    /// Om filen <paramref name="path"/> är sparad av VerletSimulation, och inte till exempel en scenfil från VerletEditor.
    /// Kastar JsonException om den inte är JSON.
    /// </summary>
    public static bool IsSaved(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("format", out var format)
            && format.ValueKind == JsonValueKind.String && format.GetString() is FormatName or OldFormatName;
    }

    /// <summary>
    /// Läser filen <paramref name="path"/>. Ger InvalidDataException om den inte är en VerletSimulation-fil, till
    /// exempel en scenfil från VerletEditor.
    /// </summary>
    public static SavedScene Load(string path)
    {
        var saved = JsonSerializer.Deserialize<SavedScene>(File.ReadAllText(path), JsonOptions);
        if (saved == null || saved.Format is not (FormatName or OldFormatName) || saved.Scene == null)
            throw new InvalidDataException($"{Path.GetFileName(path)} är inte en fil som VerletSimulation har sparat.");
        return saved;
    }
}

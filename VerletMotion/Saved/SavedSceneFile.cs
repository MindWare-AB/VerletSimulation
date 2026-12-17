using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletMotion;

/// <summary>Sparar en <see cref="SavedScene"/> i en JSON-fil och läser den därifrån.</summary>
public static class SavedSceneFile
{
    /// <summary>Värdet i fältet "format" som märker en VerletMotion-fil.</summary>
    public const string FormatName = "VerletMotion";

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
    /// Läser filen <paramref name="path"/>. Ger InvalidDataException om den inte är en VerletMotion-fil, till
    /// exempel en scenfil från VerletEditor.
    /// </summary>
    public static SavedScene Load(string path)
    {
        var saved = JsonSerializer.Deserialize<SavedScene>(File.ReadAllText(path), JsonOptions);
        if (saved == null || saved.Format != FormatName || saved.Scene == null)
            throw new InvalidDataException($"{Path.GetFileName(path)} är inte en fil som VerletMotion har sparat.");
        // I version 1 hette bollarna "bodies".
        if (saved.Version1Balls is { Count: > 0 } old && saved.Balls.Count == 0) saved.Balls = old;
        saved.Version1Balls = null;
        return saved;
    }
}

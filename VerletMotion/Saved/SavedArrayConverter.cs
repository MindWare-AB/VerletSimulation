using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletMotion;

/// <summary>
/// Skriver en talvektor, som en position eller en bildruta i en rörelse, på en enda rad i en indragen JSON-fil,
/// så att filen inte får en rad per tal. Talen skrivs så att de läses tillbaka exakt. Ett tal som inte är ändligt
/// skrivs som en sträng, "NaN", "Infinity" eller "-Infinity", och läses tillbaka som det.
/// </summary>
public sealed class SavedArrayConverter<T> : JsonConverter<T[]> where T : struct, INumber<T>
{
    public override T[] Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("Väntade en lista med tal.");
        var values = new List<T>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            double value = reader.TokenType switch
            {
                JsonTokenType.Number => reader.GetDouble(),
                JsonTokenType.String => double.Parse(reader.GetString() ?? "", CultureInfo.InvariantCulture),
                _ => throw new JsonException("Väntade ett tal.")
            };
            values.Add(T.CreateTruncating(value));
        }
        return [.. values];
    }

    public override void Write(Utf8JsonWriter writer, T[] value, JsonSerializerOptions options)
    {
        static string Text(T v)
        {
            double d = double.CreateTruncating(v);
            string s = v.ToString(null, CultureInfo.InvariantCulture);
            return double.IsFinite(d) ? s : $"\"{s}\"";
        }
        writer.WriteRawValue("[" + string.Join(", ", value.Select(Text)) + "]", skipInputValidation: true);
    }
}

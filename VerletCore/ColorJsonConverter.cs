using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>Färger sparas som "#RRGGBB", eller "#AARRGGBB" om de är genomskinliga.</summary>
    public class ColorJsonConverter : JsonConverter<Color>
    {
        public override Color Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            string? text = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
            if (text == null || !text.StartsWith('#') || (text.Length != 7 && text.Length != 9)
                || !uint.TryParse(text.AsSpan(1), System.Globalization.NumberStyles.AllowHexSpecifier, null, out uint value))
                throw new JsonException($"Ogiltig färg \"{text}\". Använd #RRGGBB eller #AARRGGBB.");

            if (text.Length == 7) value |= 0xFF000000;
            return Color.FromArgb(unchecked((int)value));
        }

        public override void Write(Utf8JsonWriter writer, Color value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.A == 255
                ? $"#{value.R:X2}{value.G:X2}{value.B:X2}"
                : $"#{value.A:X2}{value.R:X2}{value.G:X2}{value.B:X2}");
    }
}

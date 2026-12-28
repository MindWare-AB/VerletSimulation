using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;

namespace VerletCore
{
    /// <summary>
    /// En bild från en fil eller en resurs i programmet, som 3D-vyn lägger på en cylinder (SceneConstraint.Texture). Färgerna är i linjärt ljus, i flera
    /// storlekar, var och en hälften av den förra, så att bilden inte flimrar när den syns liten.
    /// </summary>
    public sealed class SceneTexture
    {
        /// <summary>Den längsta sidan, i pixlar; en större bild förminskas när den läses.</summary>
        private const int MaxSize = 1024;

        internal readonly record struct Level(int Width, int Height, Vector3[] Colors);

        private readonly List<Level> _levels = [];

        /// <summary>Bilden i alla storlekar, den största först, till grafikkortet.</summary>
        internal IReadOnlyList<Level> Levels => _levels;

        public int Width => _levels[0].Width;
        public int Height => _levels[0].Height;

        // Lästa filer, med tiden då filen ändrades, så att en ändrad bild läses igen. Bilden är null när den inte gick att läsa.
        private static readonly Dictionary<string, (DateTime written, long checkedAt, SceneTexture? texture)> Cache = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Texturen i filen eller resursen, se <see cref="ITextured.Texture"/>, eller null om den saknas eller inte är en bild. Bara från fönstrets tråd. Om filen har ändrats
        /// kontrolleras högst en gång i sekunden, eftersom det här anropas för varje bild som ritas.
        /// </summary>
        public static SceneTexture? Get(string path)
        {
            long now = Environment.TickCount64;
            bool known = Cache.TryGetValue(path, out var entry);
            if (known && now - entry.checkedAt < 1000) return entry.texture;
            var written = DateTime.MinValue;
            try { written = File.GetLastWriteTimeUtc(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
            if (!known || written != entry.written) entry = (written, now, TryRead(path));
            Cache[path] = entry with { checkedAt = now };
            return entry.texture;
        }

        /// <summary>Mappen som texturerna har bland programmets resurser, se VerletCore.csproj.</summary>
        private const string ResourceFolder = "Textures/";

        /// <summary>
        /// Namnen på texturerna som följer med programmet, skrivna som i <see cref="ITextured.Texture"/>: football, head, joint och skin.
        /// </summary>
        public static IReadOnlyList<string> Resources { get; } =
            [.. typeof(SceneTexture).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(ResourceFolder))
                .Select(n => n[ResourceFolder.Length..]).Order()];

        private static byte[] ReadBytes(string path)
        {
            if (!ITextured.IsResource(path)) return File.ReadAllBytes(path);
            string name = ResourceFolder + path;
            using var resource = typeof(SceneTexture).Assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(null, name);
            var bytes = new byte[resource.Length];
            resource.ReadExactly(bytes);
            return bytes;
        }

        private static SceneTexture? TryRead(string path)
        {
            try
            {
                // Via minnet, så att filen inte är låst medan editorn är öppen.
                using var stream = new MemoryStream(ReadBytes(path));
                using var image = Image.FromStream(stream);
                return new SceneTexture(image);
            }
            // GDI+ kastar ArgumentException eller ExternalException, och för vissa trasiga filer OutOfMemoryException.
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
                                           or ExternalException or OutOfMemoryException)
            {
                return null;
            }
        }

        private SceneTexture(Image image)
        {
            float shrink = MathF.Min(1f, MaxSize / (float)Math.Max(image.Width, image.Height));
            int width = Math.Max(1, (int)(image.Width * shrink)), height = Math.Max(1, (int)(image.Height * shrink));
            using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppRgb);
            using (var g = Graphics.FromImage(bitmap))
            using (var wrap = new ImageAttributes())
            {
                // Genomskinliga delar av bilden får constraintens vanliga färg.
                g.Clear(ColorScheme.ColorOf(SceneConstraintType.Distance));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                wrap.SetWrapMode(WrapMode.TileFlipXY); // annars blandas kanterna med bakgrunden
                g.DrawImage(image, new Rectangle(0, 0, width, height), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, wrap);
            }
            var pixels = new int[width * height];
            var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try { Marshal.Copy(data.Scan0, pixels, 0, pixels.Length); } // 4 byte per pixel, så raderna ligger tätt
            finally { bitmap.UnlockBits(data); }

            var level = new Level(width, height, Array.ConvertAll(pixels, c =>
            {
                var v = new Vector3(c >> 16 & 255, c >> 8 & 255, c & 255) / 255f;
                return v * v; // som Scene3DRenderer.Linear
            }));
            _levels.Add(level);
            while (level.Width > 1 || level.Height > 1) _levels.Add(level = Half(level));
        }

        private static Level Half(Level from)
        {
            int width = Math.Max(1, from.Width / 2), height = Math.Max(1, from.Height / 2);
            var colors = new Vector3[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int x0 = Math.Min(2 * x, from.Width - 1), x1 = Math.Min(x0 + 1, from.Width - 1);
                    int y0 = Math.Min(2 * y, from.Height - 1) * from.Width, y1 = Math.Min(2 * y + 1, from.Height - 1) * from.Width;
                    colors[y * width + x] = (from.Colors[y0 + x0] + from.Colors[y0 + x1] + from.Colors[y1 + x0] + from.Colors[y1 + x1]) / 4f;
                }
            return new Level(width, height, colors);
        }

        /// <summary>
        /// Färgen i en punkt, där bilden går från 0 till 1 åt båda hållen och sedan upprepas.
        /// <paramref name="pixelsPerPixel"/> är hur många av bildens pixlar som ryms i en pixel på skärmen.
        /// </summary>
        public Vector3 At(float u, float v, float pixelsPerPixel)
        {
            int index = pixelsPerPixel > 1f ? Math.Min(_levels.Count - 1, (int)(MathF.Log2(pixelsPerPixel) + 0.5f)) : 0;
            var (width, height, colors) = _levels[index];
            float x = (u - MathF.Floor(u)) * width - 0.5f, y = (v - MathF.Floor(v)) * height - 0.5f;
            int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
            float fx = x - x0, fy = y - y0;
            int left = (x0 + width) % width, right = (x0 + 1) % width, top = (y0 + height) % height * width, bottom = (y0 + 1) % height * width;
            return Vector3.Lerp(Vector3.Lerp(colors[top + left], colors[top + right], fx), Vector3.Lerp(colors[bottom + left], colors[bottom + right], fx), fy);
        }
    }
}

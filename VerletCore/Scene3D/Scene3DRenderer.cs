using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using static VerletCore.Scene3DShapes;

namespace VerletCore
{
    /// <summary>
    /// 3D-vyn i VerletSimulation, och i VerletEditor med View > Show 3D: ritar scenen med solida, belysta former i stället för ringar och streck. Verlets är klot, och fast
    /// avstånd är cylindrar vars tjocklek i varje ände bestäms av klotet där. Vyn, <see cref="IScene3DView"/>, är i editorn densamma som i 2D, med samma zoom,
    /// mitt och vridning och utan perspektiv, så att allt ligger på samma plats på skärmen och musen fungerar likadant.
    ///
    /// VerletSimulation ritar i första hand på grafikkortet, med <see cref="Scene3DGpuRenderer"/>, och använder den här när det inte går.
    /// De två ska ge samma bild, så en ändring av utseendet görs i båda.
    ///
    /// Bilden räknas ut på processorn, i tre steg: för varje pixel den form som är närmast (en djupbuffert), en
    /// skuggkarta sedd från ljuset, och sist färgen ur formens yta, ljuset och skuggan. Raderna delas på alla kärnor.
    /// Tar det för lång tid ritas en grövre bild medan något rör sig, och en skarp när det har stannat, se <see cref="Paint"/>.
    /// </summary>
    public sealed class Scene3DRenderer : IDisposable
    {
        private readonly IScene3DView _owner;
        private readonly Scene3DShapes _shapes;
        private readonly List<Solid> _solids;
        private readonly List<Face> _faces;
        private readonly List<Shell> _bowls, _glass;

        private int _width, _height; // bildens storlek; hälften av vyns eller mindre när den är grov
        private int _fullWidth, _fullHeight;
        private int[] _pixels = []; // bilden som räknas: _screen, eller _small när den är grov
        private int[] _small = [];
        private float[] _depth = [];
        private int[] _hit = []; // formen i varje pixel: 0 ingen, i + 1 för _solids[i], sedan _faces, och -(i + 1) för _bowls[i]
        private int[] _screen = []; // vyns alla pixlar

        /// <summary>En skarp bild som tar längre tid än så, i millisekunder, ersätts av en grov medan något rör sig.</summary>
        private const double SlowMilliseconds = 25;

        /// <summary>Så länge efter den senaste grova bilden, i millisekunder, räknas rörelsen som slut och den skarpa ritas.</summary>
        private const int SharpenMilliseconds = 200;

        /// <summary>Så många pixlar, åt varje håll, får en pixel i den grova bilden högst bli. Minst 2.</summary>
        public int MaxCoarseness { get; set; } = 2;

        /// <summary>Så lång tid, i millisekunder, ska en grov bild ungefär ta, om <see cref="MaxCoarseness"/> räcker till.</summary>
        private const double CoarseMilliseconds = 12;

        private readonly System.Windows.Forms.Timer _sharpen = new() { Interval = SharpenMilliseconds };
        private long _painted; // när den förra bilden blev klar, eller 0
        private double _sharpCost;

        public Scene3DRenderer(IScene3DView owner)
        {
            _owner = owner;
            _shapes = new Scene3DShapes(owner);
            (_solids, _faces, _bowls, _glass) = (_shapes.Solids, _shapes.Faces, _shapes.Bowls, _shapes.Glass);
            _sharpen.Tick += (_, _) =>
            {
                _sharpen.Stop();
                _painted = 0;
                if (_owner.Shows3D) _owner.Invalidate();
            };
        }

        public void Dispose() => _sharpen.Dispose();

        // ---- Bilden ----

        /// <summary>
        /// Ritar scenens klot, cylindrar och skålar över hela vyn. Kommer bilderna tätt, som under ett test eller när vyn
        /// vrids, och en skarp bild tar för lång tid, räknas den i halva upplösningen eller lägre; en stund efter den sista ritas en skarp.
        /// </summary>
        public void Paint(Graphics g)
        {
            if (_owner.Scene is not { } scene) return;
            if (_painting)
            {
                // Medan fönstrets tråd väntar på de andra kärnorna kan Windows be om en ny bild, inuti den som ritas. Den får
                // inte röra formerna och buffertarna som används just då. Den visar det som finns, och vyn ritas om efteråt.
                _paintAgain = true;
                if ((_fullWidth, _fullHeight) == (_owner.ClientSize.Width, _owner.ClientSize.Height)) Show(g);
                return;
            }
            _painting = true;
            try { PaintScene(g, scene); }
            finally
            {
                _painting = false;
                if (_paintAgain) _owner.Invalidate();
                _paintAgain = false;
            }
        }

        private bool _painting, _paintAgain;

        private void PaintScene(Graphics g, Scene scene)
        {
            Resize(_owner.ClientSize.Width, _owner.ClientSize.Height);
            long started = Stopwatch.GetTimestamp();
            bool moving = _painted != 0 && Stopwatch.GetElapsedTime(_painted, started).TotalMilliseconds < SharpenMilliseconds;
            int factor = moving && _sharpCost > SlowMilliseconds
                ? Math.Clamp((int)Math.Ceiling(Math.Sqrt(_sharpCost / CoarseMilliseconds)), 2, Math.Max(2, MaxCoarseness)) : 1;
            (_width, _height) = ((_fullWidth + factor - 1) / factor, (_fullHeight + factor - 1) / factor);
            _pixels = factor == 1 ? _screen : _small;
            _toScreenAxes = _owner.ScreenAxes;
            _fromScreenAxes = Matrix4x4.Transpose(_toScreenAxes);
            _pixelsPerMeter = _owner.PixelsPerMeter;
            _shapes.Collect(scene, _toScreenAxes, _pixelsPerMeter);

            // Vyn: pixeln (x, y) är punkten (x − ox, oy − y) / skala i skärmens axlar.
            _scale = _pixelsPerMeter / factor;
            var origin = _owner.OriginOnScreen;
            _originX = origin.X / factor;
            _originY = origin.Y / factor;
            _light = Vector3.Normalize(ToScreenAxes(LightInScene));

            _triangles = [.. _faces.Select(f => SideShape.Triangles(f.Corners))];
            BuildShadowMap();
            Bands(_height, (from, to) => { Trace(from, to); Shade(from, to); });
            DrawBackdrop(factor);
            Smooth();
            foreach (var shell in _glass.OrderBy(s => s.Center.Z)) DrawGlass(shell);

            if (factor > 1) Enlarge(factor);
            Show(g);
            if (factor == 1) _sharpCost = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            else
            {
                _sharpen.Stop();
                _sharpen.Start();
            }
            _painted = Stopwatch.GetTimestamp();
        }

        private (FlatTriangle First, FlatTriangle Second)[] _triangles = []; // för varje sida i _faces

        private float _scale, _originX, _originY, _pixelsPerMeter;
        private Matrix4x4 _toScreenAxes, _fromScreenAxes; // vyns vridning medan bilden ritas, och tillbaka

        private Vector3 ToScreenAxes(Vector3 p) => Vector3.Transform(p, _toScreenAxes);

        private Vector3 FromScreenAxes(Vector3 p) => Vector3.Transform(p, _fromScreenAxes);

        private Vector3 _light; // riktningen till ljuset, i skärmens axlar; ljuset står still i scenen, snett uppifrån

        private void Resize(int width, int height)
        {
            if (width == _fullWidth && height == _fullHeight) return;
            (_fullWidth, _fullHeight) = (width, height);
            _screen = new int[width * height];
            _small = new int[((width + 1) / 2) * ((height + 1) / 2)];
            _depth = new float[width * height];
            _hit = new int[width * height];
        }

        /// <summary>Kopierar bilden till vyn. GDI gör det flera gånger snabbare än Graphics.DrawImage.</summary>
        private void Show(Graphics g)
        {
            var info = new BitmapInfo { Size = 40, Width = _fullWidth, Height = -_fullHeight, Planes = 1, BitCount = 32 }; // minus: översta raden först
            IntPtr hdc = g.GetHdc();
            try
            {
                SetDIBitsToDevice(hdc, 0, 0, (uint)_fullWidth, (uint)_fullHeight, 0, 0, 0, (uint)_fullHeight, _screen, ref info, 0);
            }
            finally
            {
                g.ReleaseHdc(hdc);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfo
        {
            public int Size, Width, Height;
            public short Planes, BitCount;
            public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ClrUsed, ClrImportant, FirstColor;
        }

        [DllImport("gdi32.dll")]
        private static extern int SetDIBitsToDevice(IntPtr hdc, int xDest, int yDest, uint width, uint height, int xSource, int ySource,
                                                    uint startScan, uint scanLines, int[] bits, ref BitmapInfo info, uint colorUse);

        /// <summary>Gör varje pixel i den grova bilden till <paramref name="factor"/> gånger så många pixlar åt varje håll i vyn.</summary>
        private void Enlarge(int factor) => Bands(_height, (from, to) =>
        {
            for (int y = from; y < to; y++)
            {
                int row = factor * y * _fullWidth, x = 0;
                for (int source = y * _width; x < _fullWidth; source++)
                    for (int end = Math.Min(_fullWidth, x + factor), color = _small[source]; x < end; x++) _screen[row + x] = color;
                for (int copy = 1; copy < factor && factor * y + copy < _fullHeight; copy++)
                    Array.Copy(_screen, row, _screen, row + copy * _fullWidth, _fullWidth);
            }
        });

        private static void Bands(int rows, Action<int, int> band)
        {
            int count = Math.Min(rows, Environment.ProcessorCount * 4);
            Parallel.For(0, count, i => band((int)((long)rows * i / count), (int)((long)rows * (i + 1) / count)));
        }

        // ---- Synliga former ----

        /// <summary>Den närmaste formen i varje pixel, för raderna mellan <paramref name="from"/> och <paramref name="to"/>.</summary>
        private void Trace(int from, int to)
        {
            Array.Fill(_depth, float.NegativeInfinity, from * _width, (to - from) * _width);
            Array.Clear(_hit, from * _width, (to - from) * _width);

            for (int i = 0; i < _bowls.Count; i++)
            {
                var bowl = _bowls[i];
                float cx = _originX + bowl.Center.X * _scale, cy = _originY - bowl.Center.Y * _scale, r = bowl.Radius * _scale;
                for (int y = Math.Max(from, (int)MathF.Floor(cy - r)); y < Math.Min(to, cy + r + 1f); y++)
                {
                    float dy = y + 0.5f - cy, half = r * r - dy * dy;
                    if (half <= 0f) continue;
                    half = MathF.Sqrt(half);
                    int x1 = (int)MathF.Min(_width, cx + half + 0.5f);
                    for (int x = (int)MathF.Max(0f, cx - half + 0.5f); x < x1; x++)
                    {
                        float dx = x + 0.5f - cx;
                        float z = bowl.Center.Z - MathF.Sqrt(MathF.Max(0f, r * r - dy * dy - dx * dx)) / _scale;
                        int p = y * _width + x;
                        if (z > _depth[p]) { _depth[p] = z; _hit[p] = -(i + 1); }
                    }
                }
            }
            for (int i = 0; i < _solids.Count; i++)
                Rasterize(_solids[i], i + 1, _width, from, to, _originX, _originY, _scale, _depth, _hit);
            for (int i = 0; i < _faces.Count; i++)
                RasterizeFace(_faces[i].Corners, _triangles[i], _solids.Count + i + 1, _width, from, to, _originX, _originY, _scale, _depth, _hit);
        }

        /// <summary>Skriver en sida i en djupbuffert, som <see cref="Rasterize"/>.</summary>
        private static void RasterizeFace(Vector3[] corners, (FlatTriangle First, FlatTriangle Second) triangles, int id,
                                          int width, int from, int to, float ox, float oy, float scale, float[] depth, int[]? hit)
        {
            float left = float.MaxValue, right = float.MinValue, top = float.MaxValue, bottom = float.MinValue;
            foreach (var c in corners)
            {
                (left, right) = (MathF.Min(left, ox + c.X * scale), MathF.Max(right, ox + c.X * scale));
                (top, bottom) = (MathF.Min(top, oy - c.Y * scale), MathF.Max(bottom, oy - c.Y * scale));
            }
            if (!(right >= 0f && left < width && bottom >= from && top < to)) return;
            int x0 = (int)MathF.Max(0f, left), x1 = (int)MathF.Min(width, right + 1f);
            int y0 = (int)MathF.Max(from, top), y1 = (int)MathF.Min(to, bottom + 1f);
            Fill(triangles.First);
            Fill(triangles.Second);

            void Fill(in FlatTriangle triangle)
            {
                if (!triangle.Visible) return;
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        if (!triangle.Contains((x + 0.5f - ox) / scale, (oy - y - 0.5f) / scale, out _, out _, out float z)) continue;
                        int p = y * width + x;
                        if (z > depth[p]) { depth[p] = z; if (hit != null) hit[p] = id; }
                    }
            }
        }

        /// <summary>
        /// Skriver en form i en djupbuffert, sedd längs z, där den är närmast. Används både för bilden och för skuggkartan,
        /// som inte behöver veta vilken form det är (<paramref name="hit"/> är då null).
        /// </summary>
        private static void Rasterize(in Solid s, int id, int width, int from, int to, float ox, float oy, float scale, float[] depth, int[]? hit)
        {
            float ax = ox + s.A.X * scale, ay = oy - s.A.Y * scale, bx = ox + s.B.X * scale, by = oy - s.B.Y * scale;
            float ra = s.RadiusA * scale, rb = s.RadiusB * scale;
            float left = MathF.Min(ax - ra, bx - rb), right = MathF.Max(ax + ra, bx + rb);
            float top = MathF.Min(ay - ra, by - rb), bottom = MathF.Max(ay + ra, by + rb);
            if (!(right >= 0f && left < width && bottom >= from && top < to)) return; // också för värden som inte är tal
            int x0 = (int)MathF.Max(0f, left), x1 = (int)MathF.Min(width, right + 1f);
            int y0 = (int)MathF.Max(from, top), y1 = (int)MathF.Min(to, bottom + 1f);

            if (s.IsSphere)
            {
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        float dx = x + 0.5f - ax, dy = y + 0.5f - ay, inside = ra * ra - dx * dx - dy * dy;
                        if (inside < 0f) continue;
                        float z = s.A.Z + MathF.Sqrt(inside) / scale;
                        int p = y * width + x;
                        if (z > depth[p]) { depth[p] = z; if (hit != null) hit[p] = id; }
                    }
                return;
            }

            // En stråle längs −z mot en kon med spetsvinkeln av skillnaden i radie: en andragradsekvation, räknad från A.
            // Dubbel precision: annars blir en lång och tunn tråd prickig vid stark zoom.
            Vector3 axis = s.B - s.A;
            double length = Math.Sqrt((double)axis.X * axis.X + (double)axis.Y * axis.Y + (double)axis.Z * axis.Z);
            double ux = axis.X / length, uy = axis.Y / length, uz = axis.Z / length, radius = s.RadiusA;
            double k = (s.RadiusB - s.RadiusA) / length, k1 = 1.0 + k * k;
            double a = 1.0 - k1 * uz * uz;
            if (a < 1e-5) return; // rakt mot betraktaren: då döljs den av klotet i änden
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    double px = (x + 0.5 - ax) / scale, py = (ay - y - 0.5) / scale;
                    double along = px * ux + py * uy;
                    double b = -(along * uz * k1 + radius * k * uz);
                    double c = px * px + py * py - along * along * k1 - 2.0 * radius * k * along - radius * radius;
                    double root = b * b - a * c;
                    if (root < 0.0) continue;
                    double depthFromA = (-b + Math.Sqrt(root)) / a;
                    double h = along + depthFromA * uz;
                    if (h < 0.0 || h > length) continue;
                    float z = (float)(s.A.Z + depthFromA);
                    int p = y * width + x;
                    if (z > depth[p]) { depth[p] = z; if (hit != null) hit[p] = id; }
                }
        }

        // ---- Skuggor ----

        private readonly float[] _shadow = new float[ShadowSize * ShadowSize];
        private Vector3 _shadowX, _shadowY; // skuggkartans axlar, vinkelrätt mot ljuset
        private float _shadowScale, _shadowOriginX, _shadowOriginY, _shadowBias;
        private bool _hasShadows;

        /// <summary>Djupet till den form som är närmast ljuset, i en karta som precis rymmer allt som kastar skugga.</summary>
        private void BuildShadowMap()
        {
            var frame = _shapes.ShadowFrameOf(_light);
            _hasShadows = frame.HasShadows;
            if (!_hasShadows) return;
            (_shadowX, _shadowY, _shadowScale, _shadowOriginX, _shadowOriginY, _shadowBias) = (frame.X, frame.Y, frame.Scale, frame.OriginX, frame.OriginY, frame.Bias);
            Vector3 ToLight(Vector3 p) => new(Vector3.Dot(p, _shadowX), Vector3.Dot(p, _shadowY), Vector3.Dot(p, _light));
            var casters = _solids.Where(s => s.Shadow).Select(s => s with { A = ToLight(s.A), B = ToLight(s.B) }).ToArray();
            var faces = _faces.Select(f => f.Corners.Select(ToLight).ToArray()).Select(c => (Corners: c, Triangles: SideShape.Triangles(c))).ToArray();
            Bands(ShadowSize, (from, to) =>
            {
                Array.Fill(_shadow, float.NegativeInfinity, from * ShadowSize, (to - from) * ShadowSize);
                foreach (var s in casters) Rasterize(s, 0, ShadowSize, from, to, _shadowOriginX, _shadowOriginY, _shadowScale, _shadow, null);
                foreach (var f in faces) RasterizeFace(f.Corners, f.Triangles, 0, ShadowSize, from, to, _shadowOriginX, _shadowOriginY, _shadowScale, _shadow, null);
            });
        }

        /// <summary>Hur mycket av ljuset som når punkten, från 0 till 1, med en mjuk kant: medelvärdet av 3 × 3 punkter i kartan.</summary>
        private float LightAt(Vector3 p, Vector3 normal)
        {
            if (!_hasShadows) return 1f;
            p += normal * _shadowBias;
            float x = _shadowOriginX + Vector3.Dot(p, _shadowX) * _shadowScale, y = _shadowOriginY - Vector3.Dot(p, _shadowY) * _shadowScale;
            if (!(x >= 2f && y >= 2f && x < ShadowSize - 2 && y < ShadowSize - 2)) return 1f;
            float z = Vector3.Dot(p, _light) + _shadowBias;
            int ix = (int)x, iy = (int)y, lit = 0;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                    if (_shadow[(iy + j) * ShadowSize + ix + i] <= z) lit++;
            return lit / 9f;
        }

        // ---- Färg ----

        private void Shade(int from, int to)
        {
            var background = Linear(ColorScheme.Background);
            for (int y = from; y < to; y++)
            {
                // En svag toning, ljusare uppåt, som en himmel.
                int back = Pack(background * (1.25f - 0.5f * y / _height));
                for (int x = 0; x < _width; x++)
                {
                    int p = y * _width + x, hit = _hit[p];
                    if (hit == 0) { _pixels[p] = back; continue; }
                    if (hit < 0)
                    {
                        // Hela raden av samma skål på en gång.
                        int end = x + 1;
                        while (end < _width && _hit[y * _width + end] == hit) end++;
                        if (_bowls[-hit - 1].Coat == null) ShadeBowl(_bowls[-hit - 1], y, x, end);
                        else ShadeCoatedBowl(_bowls[-hit - 1], y, x, end);
                        if (_bowls[-hit - 1].Grid) DrawBowlGrid(_bowls[-hit - 1], y, x, end);
                        x = end - 1;
                        continue;
                    }
                    var point = new Vector3((x + 0.5f - _originX) / _scale, (_originY - y - 0.5f) / _scale, _depth[p]);
                    _pixels[p] = hit <= _solids.Count ? ShadeSolid(_solids[hit - 1], point) : ShadeFace(hit - 1 - _solids.Count, point);
                }
            }
        }

        /// <summary>
        /// Vyns streck på bakgrunden, <see cref="IScene3DView.BackdropLines"/>: varje pixel på strecket där inget annat syns blir
        /// mörkare, så att bakgrundens toning är kvar.
        /// </summary>
        private void DrawBackdrop(int factor)
        {
            var lines = _owner.BackdropLines;
            if (lines.Count == 0) return;
            int thick = Math.Max(1, (int)MathF.Round(_owner.DeviceDpi / 96f / factor));
            var background = Linear(ColorScheme.Background);
            foreach (var line in lines.OrderBy(l => l.IsAxis))
            {
                float share = Linear(line.IsAxis ? ColorScheme.PlaneGridAxis : ColorScheme.PlaneGrid).X / background.X;
                Vector2 a = new Vector2(line.A.X, line.A.Y) / factor, b = new Vector2(line.B.X, line.B.Y) / factor, d = b - a;
                bool flat = MathF.Abs(d.X) >= MathF.Abs(d.Y);
                if (flat ? a.X > b.X : a.Y > b.Y) (a, b) = (b, a);
                float start = flat ? a.X : a.Y, end = flat ? b.X : b.Y, slope = flat ? d.Y / d.X : d.X / d.Y;
                int size = flat ? _width : _height;
                for (int i = Math.Max(0, (int)start); i < Math.Min(size, end); i++)
                {
                    int j = (int)MathF.Floor((flat ? a.Y : a.X) + (i + 0.5f - start) * slope - (thick - 1) / 2f);
                    for (int k = j; k < j + thick; k++)
                    {
                        int x = flat ? i : k, y = flat ? k : i;
                        if (x < 0 || y < 0 || x >= _width || y >= _height || _hit[y * _width + x] != 0) continue;
                        _pixels[y * _width + x] = Pack(background * (1.25f - 0.5f * y / _height) * share);
                    }
                }
            }
        }

        /// <summary>
        /// En sida: bilden är fäst i hörnen, och ytan är platt i var och en av de två trianglarna. En markerad är gulaktig, som en cylinder.
        /// </summary>
        private int ShadeFace(int index, Vector3 point)
        {
            var face = _faces[index];
            var (first, second) = _triangles[index];
            bool inFirst = first.Contains(point.X, point.Y, out float b, out float c, out float z);
            bool useFirst = inFirst && !(second.Contains(point.X, point.Y, out float b2, out float c2, out float z2) && z2 > z);
            if (!useFirst) second.Contains(point.X, point.Y, out b, out c, out _);
            var triangle = useFirst ? first : second;
            var surface = face.Color;
            if (face.Texture is { } texture)
            {
                // Bildens hörn: A är (0, 0), och B och C är (1, 0) och (1, 1) i den första triangeln, (1, 1) och (0, 1) i den andra.
                Vector2 At(float b, float c) => useFirst ? new Vector2(b + c, c) : new Vector2(b, b + c);
                var size = new Vector2(texture.Width, texture.Height);
                float dense = MathF.Max((At(triangle.Bx, triangle.Cx) * size).Length(), (At(triangle.By, triangle.Cy) * size).Length()) / _scale;
                // En halv pixel in från kanten, så att bilden inte blandas med sin motsatta kant.
                float level = dense > 1f ? MathF.Pow(2f, MathF.Floor(MathF.Log2(dense) + 0.5f)) : 1f;
                var edge = Vector2.Min(new Vector2(0.5f), new Vector2(0.5f * level) / size);
                var at = Vector2.Clamp(At(b, c), edge, Vector2.One - edge);
                surface = texture.At(at.X, at.Y, dense);
                if (face.Selected) surface = Vector3.Lerp(surface, face.Color, 0.35f);
            }
            return Lit(surface, triangle.Normal, point);
        }

        private int ShadeSolid(in Solid s, Vector3 point)
        {
            Vector3 normal, surface = s.Color;
            if (s.IsSphere)
            {
                normal = (point - s.A) / s.RadiusA;
                if (s.Coat is { } coat) surface = CoatAt(coat, normal, s.RadiusA * _scale, s.Color);
            }
            else
            {
                Vector3 axis = s.B - s.A;
                float length = axis.Length();
                Vector3 u = axis / length, from = point - s.A;
                float along = Vector3.Dot(from, u);
                normal = Vector3.Normalize(from - u * along) - u * ((s.RadiusB - s.RadiusA) / length);
                if (s.Skin is { } skin)
                {
                    float around = MathF.Atan2(Vector3.Dot(normal, skin.Right), Vector3.Dot(normal, skin.Front)) / (2f * MathF.PI) + 0.5f;
                    float radius = s.RadiusA + (s.RadiusB - s.RadiusA) * along / length;
                    // Bildens pixlar per skärmpixel; ytan som lutar bort från betraktaren trycks ihop.
                    float dense = skin.Texture.Width / (2f * MathF.PI * radius * _scale * MathF.Max(0.3f, normal.Z));
                    surface = skin.Texture.At(around, along / length * skin.Repeat, dense);
                    // En markerad är gulaktig, men texturen syns, så att man ser den när man väljer den i egenskapsfönstret.
                    if (skin.Selected) surface = Vector3.Lerp(surface, s.Color, 0.35f);
                }
            }
            normal = Vector3.Normalize(normal);
            return Lit(s.Grid ? Vector3.Lerp(surface, GridColor, GridAt(s.Turn, normal, s.RadiusA * _scale)) : surface, normal, point);
        }

        /// <summary>Färgen på en yta med färgen <paramref name="color"/>, med ljus och skugga.</summary>
        private int Lit(Vector3 color, Vector3 normal, Vector3 point)
        {
            float facing = Vector3.Dot(normal, _light);
            float light = facing > 0f ? facing * LightAt(point, normal) : 0f;
            // Himmelsljus uppifrån, ett svagt ljus från betraktaren, och en blänkande punkt.
            Vector3 up = ToScreenAxes(Vector3.UnitY);
            float ambient = 0.2f + 0.12f * Vector3.Dot(normal, up) + 0.13f * MathF.Max(0f, normal.Z);
            float shine = MathF.Max(0f, Vector3.Dot(normal, Vector3.Normalize(_light + Vector3.UnitZ)));
            shine *= shine; shine *= shine; shine *= shine; shine *= shine; shine *= shine; // upphöjt till 32
            return Pack(color * (ambient + 0.85f * light) + new Vector3(0.35f * shine * MathF.Min(1f, light * 2f)));
        }

        /// <summary>
        /// Texturens färg på ett klot i riktningen <paramref name="normal"/> från dess mitt. Överkanten är uppåt i scenen och
        /// mitten mot z, alltså mot den som ser scenen från sidan. På insidan (<paramref name="inside"/>) syns den bortre
        /// halvan, och bilden vänds så att den inte blir spegelvänd. <paramref name="radius"/> är radien i pixlar.
        /// </summary>
        private Vector3 CoatAt(Coat coat, Vector3 normal, float radius, Vector3 selected, bool inside = false)
        {
            Vector3 n = new Axes(coat.Right, coat.Front).Own(FromScreenAxes(normal));
            float ring = MathF.Sqrt(n.X * n.X + n.Z * n.Z);
            float around = MathF.Atan2(n.X, inside ? -n.Z : n.Z) / (2f * MathF.PI), down = MathF.Atan2(ring, n.Y) / MathF.PI;
            float dense = coat.Repeat * coat.Texture.Width / (2f * MathF.PI * radius * MathF.Max(0.3f, MathF.Abs(normal.Z)) * MathF.Max(0.2f, ring));
            var color = coat.Texture.At(around * coat.Repeat + 0.5f, down, dense);
            return coat.Selected ? Vector3.Lerp(color, selected, 0.35f) : color; // som en cylinder, se ShadeSolid
        }

        /// <summary>Insidan av en skål med en textur, i samma ljus som <see cref="ShadeBowl"/>.</summary>
        private void ShadeCoatedBowl(in Shell bowl, int y, int from, int to)
        {
            float py = (_originY - y - 0.5f) / _scale, radius = bowl.Radius * _scale;
            for (int x = from; x < to; x++)
            {
                int p = y * _width + x;
                var point = new Vector3((x + 0.5f - _originX) / _scale, py, _depth[p]);
                Vector3 outward = (point - bowl.Center) / bowl.Radius, normal = -outward;
                float light = MathF.Max(0f, Vector3.Dot(normal, _light));
                if (light > 0f) light *= LightAt(point, normal);
                _pixels[p] = Pack(CoatAt(bowl.Coat!, outward, radius, bowl.Color, inside: true) * (0.38f + 0.12f * normal.Z + 0.6f * light));
            }
        }

        private static readonly Vector3 GridColor = Linear(ColorScheme.VerletNear);

        /// <summary>
        /// Hur mycket av pixeln på ett klot, i riktningen <paramref name="normal"/> från dess mitt, som täcks av en linje i
        /// dess klotrutnät (IScene3DView.HasGrid), 0–1: bredd- och längdgrader var 15:e grad med polerna på y-axeln, som i
        /// 2D. <paramref name="radius"/> är klotets radie i pixlar. Där linjerna ligger för tätt, vid polerna och på små
        /// klot, tonas de bort. <paramref name="turn"/> är hur rutnätet är vridet.
        /// </summary>
        private float GridAt(in Axes turn, Vector3 normal, float radius)
        {
            const float step = MathF.PI / 12f;
            Vector3 n = turn.Own(FromScreenAxes(normal));
            float ring = MathF.Sqrt(n.X * n.X + n.Z * n.Z), half = 0.5f * _owner.DeviceDpi / 96f * _scale / _pixelsPerMeter;
            float latitude = MathF.Atan2(n.Y, ring) / step, longitude = MathF.Atan2(n.Z, n.X) / step;
            float latitudeGap = step * radius, longitudeGap = latitudeGap * ring; // pixlar mellan två linjer
            float a = Cover(latitude, latitudeGap), b = Cover(longitude, longitudeGap);
            return MathF.Max(a, b);

            float Cover(float line, float gap)
            {
                float covered = half + 0.5f - MathF.Abs(line - MathF.Round(line)) * gap;
                if (covered <= 0f) return 0f;
                return MathF.Min(1f, covered) * Math.Clamp((gap / half - 4f) / 8f, 0f, 1f);
            }
        }

        /// <summary>Klotrutnätet på insidan av en skål, på en rad pixlar som redan har fått skålens färg.</summary>
        private void DrawBowlGrid(in Shell bowl, int y, int from, int to)
        {
            float py = (_originY - y - 0.5f) / _scale, radius = bowl.Radius * _scale;
            for (int x = from; x < to; x++)
            {
                int p = y * _width + x;
                var point = new Vector3((x + 0.5f - _originX) / _scale, py, _depth[p]);
                float line = GridAt(bowl.Turn, (point - bowl.Center) / bowl.Radius, radius);
                if (line > 0f) _pixels[p] = Pack(Vector3.Lerp(Unpack(_pixels[p]), GridColor, 0.8f * line));
            }
        }

        /// <summary>
        /// Insidan av en skål, med ett rutnät av linjer i x och z som visar hur ytan lutar och var något står. Linjerna är
        /// lika tunna på skärmen vid alla zoomar och tonas bort där de ligger för tätt för att synas, så att det inte
        /// flimrar. Golvet fyller ofta hela vyn, så en rad i taget räknas med vanliga tal i stället för vektorer, som är mycket långsammare när programmet körs i Debug.
        /// </summary>
        private void ShadeBowl(in Shell bowl, int y, int from, int to)
        {
            float inverse = 1f / bowl.Radius, cell = 1f / CellOf(bowl.Radius), cellPixels = _scale / cell;
            float half = 0.5f * _owner.DeviceDpi / 96f * _scale / _pixelsPerMeter, reach = (half + 0.5f) * (half + 0.5f);
            float cx = bowl.Center.X, cz = bowl.Center.Z, py = (_originY - y - 0.5f) / _scale;
            float ny = (bowl.Center.Y - py) * inverse;
            float lx = _light.X, lz = _light.Z, lny = _light.Y * ny;
            // Scenens x och z ur skärmens axlar.
            var turn = bowl.Turn;
            Vector3 ex = turn.Own(FromScreenAxes(Vector3.UnitX)), ey = turn.Own(FromScreenAxes(Vector3.UnitY)), ez = turn.Own(FromScreenAxes(Vector3.UnitZ));
            // Linjerna är vridna runt skålens mitt.
            Vector3 center = FromScreenAxes(bowl.Center), shift = center - turn.Own(center);
            float xx = ex.X, xz = ez.X, xy = ey.X, x0 = xy * py + shift.X, zx = ex.Z, zz = ez.Z, zy = ey.Z, z0 = zy * py + shift.Z;
            float red = bowl.Color.X, green = bowl.Color.Y, blue = bowl.Color.Z;
            // Var skuggkartan ligger, för att bara slå upp den där något kan kasta skugga.
            float sx = _shadowX.X * _shadowScale, sz = _shadowX.Z * _shadowScale, s0 = _shadowOriginX + _shadowX.Y * py * _shadowScale;
            float tx = -_shadowY.X * _shadowScale, tz = -_shadowY.Z * _shadowScale, t0 = _shadowOriginY - _shadowY.Y * py * _shadowScale;
            int row = y * _width;
            float[] depth = _depth;
            int[] pixels = _pixels;
            byte[] gamma = Gamma;
            for (int x = from; x < to; x++)
            {
                float px = (x + 0.5f - _originX) / _scale, pz = depth[row + x];
                float nx = (cx - px) * inverse, nz = (cz - pz) * inverse;
                float light = nx * lx + lny + nz * lz;
                if (light <= 0f) light = 0f;
                else if (_hasShadows)
                {
                    float s = s0 + px * sx + pz * sz, t = t0 + px * tx + pz * tz;
                    if (s > -8f && t > -8f && s < ShadowSize + 8 && t < ShadowSize + 8) light *= LightAt(new Vector3(px, py, pz), new Vector3(nx, ny, nz));
                }
                // Avståndet till närmaste linje i x och i z, i rutor. Bara nära en linje räknas det om till pixlar: skillnaden
                // mellan två pixlar är (dx, dy) / (nz · cellPixels) rutor, eftersom djupet på skålens yta ändras med
                // -nx / nz och -ny / nz.
                float line = 0f, across = cellPixels * nz;
                float u = (x0 + px * xx + pz * xz) * cell, dx = xx * nz - xz * nx, dy = xy * nz - xz * ny, slope = dx * dx + dy * dy;
                u -= (int)u;
                if (u < 0f) u = -u;
                if (u > 0.5f) u = 1f - u;
                u *= across;
                if (u * u < reach * slope) line = Line(u, slope, across);
                u = (z0 + px * zx + pz * zz) * cell;
                dx = zx * nz - zz * nx;
                dy = zy * nz - zz * ny;
                slope = dx * dx + dy * dy;
                u -= (int)u;
                if (u < 0f) u = -u;
                if (u > 0.5f) u = 1f - u;
                u *= across;
                if (u * u < reach * slope) line = MathF.Max(line, Line(u, slope, across));
                float shade = (0.38f + 0.12f * nz + 0.6f * light) * (1f - GridDarkness * line) * GammaSteps;
                int r = (int)(red * shade), g = (int)(green * shade), b = (int)(blue * shade);
                if (r > GammaSteps) r = GammaSteps;
                if (g > GammaSteps) g = GammaSteps;
                if (b > GammaSteps) b = GammaSteps;
                pixels[row + x] = gamma[r] << 16 | gamma[g] << 8 | gamma[b];
            }

            // Hur mycket av pixeln, 0–1, som täcks av linjen. Ligger linjerna för tätt tonas de bort.
            float Line(float off, float slope, float across)
            {
                slope = MathF.Sqrt(slope);
                float room = (across / slope / half - 4f) * 0.125f;
                return room <= 0f ? 0f : MathF.Min(1f, half + 0.5f - off / slope) * MathF.Min(1f, room);
            }
        }

        private const int GammaSteps = 8191;

        /// <summary>Skärmens värde, 0–255, för linjärt ljus i steg från 0 till <see cref="GammaSteps"/>; se <see cref="Pack"/>.</summary>
        private static readonly byte[] Gamma = [.. Enumerable.Range(0, GammaSteps + 1).Select(i => (byte)(MathF.Sqrt(i / (float)GammaSteps) * 255f + 0.5f))];

        /// <summary>
        /// Jämnar ut kanterna: en pixel som gränsar till en annan form blandas med sina fyra grannar. Allt räknas ur den
        /// ojämnade bilden och skrivs sedan.
        /// </summary>
        private void Smooth()
        {
            Bands(_height, (from, to) =>
            {
                for (int y = Math.Max(1, from); y < Math.Min(_height - 1, to); y++)
                    for (int x = 1; x < _width - 1; x++)
                    {
                        int p = y * _width + x, hit = _hit[p];
                        if (hit == _hit[p - 1] && hit == _hit[p + 1] && hit == _hit[p - _width] && hit == _hit[p + _width]) continue;
                        int c = _pixels[p], l = _pixels[p - 1], r = _pixels[p + 1], u = _pixels[p - _width], d = _pixels[p + _width];
                        int Mix(int shift) => ((c >> shift & 255) * 4 + (l >> shift & 255) + (r >> shift & 255) + (u >> shift & 255) + (d >> shift & 255)) / 8;
                        _edges[y % 2 == 0 ? 0 : 1].Enqueue((p, Mix(16) << 16 | Mix(8) << 8 | Mix(0)));
                    }
            });
            foreach (var queue in _edges)
                while (queue.TryDequeue(out var edge)) _pixels[edge.p] = edge.color;
        }

        private readonly System.Collections.Concurrent.ConcurrentQueue<(int p, int color)>[] _edges = [new(), new()];

        /// <summary>Tunt glas: nästan osynligt i mitten och tätare mot kanten, där man ser genom mer av det.</summary>
        private void DrawGlass(Shell shell)
        {
            float cx = _originX + shell.Center.X * _scale, cy = _originY - shell.Center.Y * _scale, r = shell.Radius * _scale;
            if (!(r >= 1f && cx + r >= 0f && cy + r >= 0f && cx - r < _width && cy - r < _height)) return;
            int top = (int)MathF.Max(0f, cy - r), bottom = (int)MathF.Min(_height, cy + r + 1f);
            Vector3 half = Vector3.Normalize(_light + Vector3.UnitZ);
            Bands(bottom - top, (from, to) =>
            {
                for (int y = top + from; y < top + to; y++)
                    for (int x = (int)MathF.Max(0f, cx - r); x < (int)MathF.Min(_width, cx + r + 1f); x++)
                    {
                        float nx = (x + 0.5f - cx) / r, ny = (cy - y - 0.5f) / r, inside = 1f - nx * nx - ny * ny;
                        if (inside <= 0f) continue;
                        float nz = MathF.Sqrt(inside);
                        int p = y * _width + x;
                        if (shell.Grid && shell.Center.Z - nz * shell.Radius > _depth[p])
                        {
                            // Rutnätets baksida, svagare, som syns genom glaset.
                            float behind = GridAt(shell.Turn, new Vector3(nx, ny, -nz), r);
                            if (behind > 0f) _pixels[p] = Pack(Vector3.Lerp(Unpack(_pixels[p]), GridColor, 0.3f * behind));
                        }
                        if (shell.Center.Z + nz * shell.Radius < _depth[p]) continue; // något står framför
                        float rim = (1f - nz) * (1f - nz);
                        float shine = MathF.Pow(MathF.Max(0f, nx * half.X + ny * half.Y + nz * half.Z), 90f) * 0.2f;
                        float alpha = (shell.Selected ? 0.18f : 0.05f) + 0.5f * rim * rim;
                        var glass = shell.Color;
                        if (shell.Coat is { } coat)
                        {
                            // Texturen är genomskinlig, så att det som är inuti syns.
                            alpha = MathF.Max(alpha, 0.35f);
                            glass = CoatAt(coat, new Vector3(nx, ny, nz), r, shell.Color);
                        }
                        var through = Unpack(_pixels[p]) * (1f - alpha) + glass * alpha + new Vector3(shine);
                        if (shell.Grid) through = Vector3.Lerp(through, GridColor, 0.8f * GridAt(shell.Turn, new Vector3(nx, ny, nz), r));
                        _pixels[p] = Pack(through);
                    }
            });
        }

        private static Vector3 Unpack(int c)
        {
            var v = new Vector3(c >> 16 & 255, c >> 8 & 255, c & 255) / 255f;
            return v * v;
        }

        private static int Pack(Vector3 c)
        {
            c = Vector3.SquareRoot(Vector3.Clamp(c, Vector3.Zero, Vector3.One)) * 255f;
            return (int)(c.X + 0.5f) << 16 | (int)(c.Y + 0.5f) << 8 | (int)(c.Z + 0.5f);
        }
    }
}

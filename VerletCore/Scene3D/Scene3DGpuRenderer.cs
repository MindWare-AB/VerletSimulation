using System.Numerics;
using System.Runtime.InteropServices;
using static VerletCore.OpenGl;
using static VerletCore.Scene3DShapes;

namespace VerletCore
{
    /// <summary>
    /// 3D-vyn i VerletSimulation, ritad på grafikkortet. Bilden är densamma som <see cref="Scene3DRenderer"/> räknar på processorn,
    /// men alltid skarp, också medan något rör sig. Varje klot, cylinder och skål är en rektangel där grafikkortet räknar ut ytan
    /// i varje pixel, så att de är helt runda i alla zoomar.
    ///
    /// En bild ritas i sex steg: skuggkartan sedd från ljuset, bakgrunden, skålarna och de solida formerna, utjämningen av
    /// kanterna, glaset runt kropparna, och sist kopieringen till fönstret.
    /// </summary>
    internal sealed partial class Scene3DGpuRenderer : IDisposable
    {
        /// <summary>Så många tal beskriver en form: sex grupper med fyra tal, se ShapeVertex.</summary>
        private const int ShapeSize = 24;

        private readonly IScene3DView _owner;
        private readonly OpenGl _gl;
        private readonly Scene3DShapes _shapes;
        private readonly uint _shadowProgram, _solidProgram, _bowlProgram, _glassProgram, _backgroundProgram, _smoothProgram, _showProgram, _flatProgram;
        private readonly uint _shapeBuffer, _shapeArray, _shadowTarget, _shadowMap;
        private readonly Dictionary<(uint Program, string Name), int> _locations = [];

        private int _width, _height;
        private uint _sceneTarget, _colorMap, _shapeMap, _depthMap, _finalTarget, _finalMap;

        /// <summary>Kastar <see cref="NotSupportedException"/> om grafikkortet inte går att använda för fönstret.</summary>
        public Scene3DGpuRenderer(IScene3DView owner, IntPtr window)
        {
            _owner = owner;
            _shapes = new Scene3DShapes(owner);
            _gl = new OpenGl(window);
            try
            {
                _shadowProgram = _gl.Program(ShapeVertex, ShadowPixel);
                _solidProgram = _gl.Program(ShapeVertex, SolidPixel);
                _bowlProgram = _gl.Program(ShapeVertex, BowlPixel);
                _glassProgram = _gl.Program(ShapeVertex, GlassPixel);
                _backgroundProgram = _gl.Program(FullVertex, BackgroundPixel);
                _smoothProgram = _gl.Program(FullVertex, SmoothPixel);
                _showProgram = _gl.Program(FullVertex, ShowPixel);
                _flatProgram = _gl.Program(FlatVertex, FlatPixel);

                _shapeBuffer = _gl.GenBuffer();
                _shapeArray = _gl.GenVertexArray();
                _gl.BindVertexArray(_shapeArray);
                _gl.BindBuffer(ArrayBuffer, _shapeBuffer);
                for (uint i = 0; i < ShapeSize / 4; i++)
                {
                    _gl.EnableVertexAttribArray(i);
                    _gl.VertexAttribDivisor(i, 1); // en gång per form och inte per hörn
                }
                _shadowMap = Target(DepthFormat, ShadowSize, ShadowSize, 0x1902, Float);
                _shadowTarget = _gl.GenFramebuffer();
                _gl.BindFramebuffer(Framebuffer, _shadowTarget);
                _gl.FramebufferTexture2D(Framebuffer, DepthAttachment, Texture2D, _shadowMap, 0);
                _gl.DrawBuffers(1, [0]);
                CheckTarget();
                glClearDepth(1.0);
                glDepthFunc(0x0201); // GL_LESS
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private uint _program;

        private void Use(uint program)
        {
            _program = program;
            _gl.UseProgram(program);
        }

        /// <summary>Platsen för ett värde i programmet som används. -1, som OpenGL bortser från, om programmet inte har det.</summary>
        private int At(string name)
        {
            if (!_locations.TryGetValue((_program, name), out int location)) _locations[(_program, name)] = location = _gl.Location(_program, name);
            return location;
        }

        private void Uniform(string name, Vector3 value) => _gl.Uniform3(At(name), value.X, value.Y, value.Z);

        private const int DepthFormat = 0x8CAC; // GL_DEPTH_COMPONENT32F
        private const uint DepthAttachment = 0x8D00, ColorAttachment = 0x8CE0, DepthBit = 0x100, ColorBit = 0x4000;

        /// <summary>Grafikkortets namn.</summary>
        public string Card => _gl.Card;

        public void Dispose() => _gl.Dispose();

        /// <summary>
        /// Ritar scenen i fönstret i 3D, och ovanpå den <paramref name="flat"/>, eller bara dem med <paramref name="only2D"/>.
        /// Falskt om grafikkortet inte längre går att använda.
        /// </summary>
        public bool Paint(IReadOnlyList<FlatShape> flat, bool only2D) => (only2D ? DrawOnlyFlat(flat) : Draw(flat)) && _gl.Swap();

        private bool DrawOnlyFlat(IReadOnlyList<FlatShape> flat)
        {
            if (!_gl.MakeCurrent()) return false;
            var size = _owner.ClientSize;
            _gl.BindFramebuffer(Framebuffer, 0);
            glViewport(0, 0, size.Width, size.Height);
            glDisable(DepthTest);
            var back = ColorScheme.Background;
            glClearColor(back.R / 255f, back.G / 255f, back.B / 255f, 1f);
            glClear(ColorBit);
            DrawFlat(flat, size, soft: false);
            return true;
        }

        private bool Draw(IReadOnlyList<FlatShape> flat)
        {
            if (!_gl.MakeCurrent()) return false;
            var size = _owner.ClientSize;
            if (_owner.Scene is not { } scene || size.Width <= 0 || size.Height <= 0) return true;
            Resize(size.Width, size.Height);

            var toScreenAxes = _owner.ScreenAxes;
            float scale = _owner.PixelsPerMeter;
            var origin = _owner.OriginOnScreen;
            var light = Vector3.Normalize(Vector3.Transform(LightInScene, toScreenAxes));
            _shapes.Collect(scene, toScreenAxes, scale);
            var shadow = _shapes.ShadowFrameOf(light);
            Upload(light, out var depth, out var shadowDepth);

            _gl.BindVertexArray(_shapeArray);
            glDisable(Blend);
            if (shadow.HasShadows)
            {
                _gl.BindFramebuffer(Framebuffer, _shadowTarget);
                glViewport(0, 0, ShadowSize, ShadowSize);
                glEnable(DepthTest);
                glClear(DepthBit);
                Use(_shadowProgram);
                Vector3 x = shadow.X, y = shadow.Y;
                _gl.UniformMatrix3(At("uAxes"), 1, 1, [x.X, x.Y, x.Z, y.X, y.Y, y.Z, light.X, light.Y, light.Z]);
                _gl.Uniform3(At("uView"), shadow.OriginX, shadow.OriginY, shadow.Scale);
                _gl.Uniform2(At("uSize"), ShadowSize, ShadowSize);
                _gl.Uniform2(At("uDepth"), shadowDepth.X, shadowDepth.Y);
                _gl.Uniform1i(At("uOnlyShadows"), 1);
                DrawShapes(_solidsFrom, _solidCount);
            }

            _gl.BindFramebuffer(Framebuffer, _sceneTarget);
            glViewport(0, 0, _width, _height);
            glDisable(DepthTest);
            Use(_backgroundProgram);
            Uniform("uColor", Linear(ColorScheme.Background));
            _gl.Uniform2(At("uSize"), _width, _height);
            glDrawArrays(Triangles, 0, 3);
            if (DrawBackdrop()) Upload(light, out depth, out shadowDepth); // strecken låg i formernas buffert

            glEnable(DepthTest);
            glClear(DepthBit);
            UseSurface(_bowlProgram);
            DrawBatches(_bowlBatches);
            UseSurface(_solidProgram);
            DrawBatches(_solidBatches);

            _gl.BindFramebuffer(Framebuffer, _finalTarget);
            glDisable(DepthTest);
            Use(_smoothProgram);
            Bind(0, _colorMap);
            Bind(1, _shapeMap);
            _gl.Uniform1i(At("uImage"), 0);
            _gl.Uniform1i(At("uShapes"), 1);
            _gl.Uniform2(At("uSize"), _width, _height);
            glDrawArrays(Triangles, 0, 3);

            if (_glassBatches.Count > 0)
            {
                glEnable(Blend);
                glBlendFunc(1, 0x0302); // GL_ONE, GL_SRC_ALPHA: det som är bakom gånger alfa, plus glaset
                UseSurface(_glassProgram);
                Bind(2, _depthMap);
                _gl.Uniform1i(At("uDepthMap"), 2);
                DrawBatches(_glassBatches);
                glDisable(Blend);
            }

            _gl.BindFramebuffer(Framebuffer, 0);
            Use(_showProgram);
            Bind(0, _finalMap);
            _gl.Uniform1i(At("uImage"), 0);
            _gl.Uniform2(At("uSize"), _width, _height);
            glDrawArrays(Triangles, 0, 3);
            DrawFlat(flat, size, soft: true);
            return true;

            void UseSurface(uint program)
            {
                Use(program);
                _gl.UniformMatrix3(At("uAxes"), 1, 0, [1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f]);
                _gl.Uniform1i(At("uOnlyShadows"), 0);
                _gl.Uniform3(At("uView"), origin.X, origin.Y, scale);
                _gl.Uniform2(At("uSize"), _width, _height);
                _gl.Uniform2(At("uDepth"), depth.X, depth.Y);
                // Raderna i vridningen till skärmen är scenens axlar, så den omvända har dem som rader här.
                var m = toScreenAxes;
                _gl.UniformMatrix3(At("uToScene"), 1, 1, [m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33]);
                Uniform("uLight", light);
                Uniform("uUp", Vector3.Transform(Vector3.UnitY, toScreenAxes));
                Uniform("uGridColor", Linear(ColorScheme.VerletNear));
                _gl.Uniform1(At("uHalf"), 0.5f * _owner.DeviceDpi / 96f);
                _gl.Uniform1i(At("uShadowOn"), shadow.HasShadows ? 1 : 0);
                Uniform("uShadowX", shadow.X);
                Uniform("uShadowY", shadow.Y);
                _gl.Uniform3(At("uShadowView"), shadow.OriginX, shadow.OriginY, shadow.Scale);
                _gl.Uniform1(At("uShadowBias"), shadow.Bias);
                _gl.Uniform2(At("uShadowDepth"), shadowDepth.X, shadowDepth.Y);
                Bind(1, _shadowMap);
                _gl.Uniform1i(At("uShadow"), 1);
                _gl.Uniform1i(At("uTexture"), 0);
            }
        }

        /// <summary>
        /// Vyns streck på bakgrunden, <see cref="IScene3DView.BackdropLines"/>, i scenens bild innan formerna ritas. Falskt om det inte finns
        /// några. Bilden har sin översta rad först, så höjden räknas från andra hållet, och strecken har inget nummer som form.
        /// </summary>
        private bool DrawBackdrop()
        {
            var lines = _owner.BackdropLines;
            if (lines.Count == 0) return false;
            float width = MathF.Max(1f, MathF.Round(_owner.DeviceDpi / 96f));
            PointF Turned(PointF p) => new(p.X, _height - p.Y);
            _gl.DrawBuffers(1, [ColorAttachment]);
            DrawFlat([.. lines.OrderBy(l => l.IsAxis).Select(l =>
                FlatShape.Line(Turned(l.A), Turned(l.B), width, l.IsAxis ? ColorScheme.PlaneGridAxis : ColorScheme.PlaneGrid))],
                new Size(_width, _height), soft: false, backdrop: true);
            _gl.DrawBuffers(2, [ColorAttachment, ColorAttachment + 1]);
            return true;
        }

        private void DrawFlat(IReadOnlyList<FlatShape> shapes, Size size, bool soft, bool backdrop = false)
        {
            if (shapes.Count == 0 || size.Width <= 0 || size.Height <= 0) return;
            const int numbers = 12, stride = numbers * sizeof(float);
            if (_data.Length < shapes.Count * numbers) _data = new float[shapes.Count * numbers * 2];
            for (int i = 0; i < shapes.Count; i++)
            {
                var s = shapes[i];
                var at = _data.AsSpan(i * numbers);
                new Vector4(s.From.X, s.From.Y, s.To.X, s.To.Y).CopyTo(at);
                new Vector4(s.Color.R / 255f, s.Color.G / 255f, s.Color.B / 255f, (int)s.Kind).CopyTo(at[4..]);
                new Vector4(s.Kind == FlatKind.Triangle ? s.Color.A / 255f : s.Radius, s.Width / 2f, s.Third.X, s.Third.Y).CopyTo(at[8..]);
            }
            glEnable(Blend);
            glBlendFunc(0x0302, 0x0303); // GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA
            Use(_flatProgram);
            _gl.Uniform2(At("uSize"), size.Width, size.Height);
            _gl.Uniform1i(At("uSoft"), soft ? 1 : 0);
            _gl.Uniform1i(At("uBackdrop"), backdrop ? 1 : 0);
            _gl.BindVertexArray(_shapeArray);
            _gl.BindBuffer(ArrayBuffer, _shapeBuffer);
            _gl.BufferData(ArrayBuffer, shapes.Count * stride, _data, StreamDraw);
            for (uint i = 0; i < ShapeSize / 4; i++) _gl.VertexAttribPointer(i, 4, Float, 0, stride, (int)Math.Min(i, 2) * 4 * sizeof(float));
            _gl.DrawArraysInstanced(TriangleStrip, 0, 4, shapes.Count);
            glDisable(Blend);
        }

        // ---- Formerna till grafikkortet ----

        private const uint StreamDraw = 0x88E0;

        /// <summary>Former efter varandra som har samma textur och ritas på en gång.</summary>
        private readonly record struct Batch(int From, int Count, SceneTexture? Texture);

        private readonly List<Batch> _bowlBatches = [], _solidBatches = [], _glassBatches = [];
        private float[] _data = [];
        private int _count, _solidsFrom, _solidCount;

        /// <summary>
        /// Skickar alla former till grafikkortet. Djupen ligger mellan det närmaste och det bortersta i scenen, räknat från
        /// betraktaren i <paramref name="depth"/> och från ljuset i <paramref name="shadowDepth"/>: det närmaste, och avståndet till det bortersta.
        /// </summary>
        private void Upload(Vector3 light, out Vector2 depth, out Vector2 shadowDepth)
        {
            int needed = (_shapes.Solids.Count + _shapes.Faces.Count + _shapes.Bowls.Count + _shapes.Glass.Count) * ShapeSize;
            if (_data.Length < needed) _data = new float[needed * 2];
            _count = 0;
            _bowlBatches.Clear();
            _solidBatches.Clear();
            _glassBatches.Clear();
            float near = float.MinValue, far = float.MaxValue, shadowNear = float.MinValue, shadowFar = float.MaxValue;

            for (int i = 0; i < _shapes.Bowls.Count; i++)
            {
                var bowl = _shapes.Bowls[i];
                if (!AddShell(bowl, -(i + 1), _bowlBatches)) continue;
                near = MathF.Max(near, bowl.Center.Z);
                far = MathF.Min(far, bowl.Center.Z - bowl.Radius);
            }
            _solidsFrom = _count;
            // Ordningen spelar ingen roll, eftersom den närmaste syns, så de med samma textur ritas tillsammans.
            foreach (var (s, index) in _shapes.Solids.Select((s, i) => (s, i)).OrderBy(e => TextureOf(e.s) is { } t ? NameOf(t) : 0))
            {
                if (!IsFinite(s.A, s.RadiusA) || !IsFinite(s.B, s.RadiusB)) continue;
                var texture = TextureOf(s);
                var place = s.Skin is { } skin ? new Vector4(skin.Front, skin.Repeat) : new Vector4(s.Turn.Right, s.Coat?.Repeat ?? 0f);
                bool selected = s.Coat?.Selected ?? s.Skin?.Selected ?? false;
                Add(new Vector4(s.A, s.RadiusA), new Vector4(s.B, s.RadiusB), new Vector4(s.Color, s.IsSphere ? 0f : 1f), place,
                    new Vector4(s.Skin?.Right ?? s.Turn.Front, selected ? 1f : 0f),
                    new Vector4(texture != null ? 1f : 0f, s.Grid ? 1f : 0f, s.Shadow ? 1f : 0f, index + 1), texture, _solidBatches);
                near = MathF.Max(near, MathF.Max(s.A.Z + s.RadiusA, s.B.Z + s.RadiusB));
                far = MathF.Min(far, MathF.Min(s.A.Z - s.RadiusA, s.B.Z - s.RadiusB));
                if (!s.Shadow) continue;
                float a = Vector3.Dot(s.A, light), b = Vector3.Dot(s.B, light);
                shadowNear = MathF.Max(shadowNear, MathF.Max(a + s.RadiusA, b + s.RadiusB));
                shadowFar = MathF.Min(shadowFar, MathF.Min(a - s.RadiusA, b - s.RadiusB));
            }
            // En triangel: de tre hörnen där ett klot har mitten och hur texturen är vriden, och 2 för formen.
            foreach (var (f, index) in _shapes.Faces.Select((f, i) => (f, i)).OrderBy(e => e.f.Texture is { } t ? NameOf(t) : 0))
            {
                var c = f.Corners;
                Add(new Vector4(c[0], 0f), new Vector4(c[1], 0f), new Vector4(f.Color, 2f), new Vector4(c[2], 0f), new Vector4(0f, 0f, 0f, f.Selected ? 1f : 0f),
                    new Vector4(f.Texture != null ? 1f : 0f, 0f, 1f, _shapes.Solids.Count + index + 1), f.Texture, _solidBatches);
                foreach (var corner in c)
                {
                    (near, far) = (MathF.Max(near, corner.Z), MathF.Min(far, corner.Z));
                    float toLight = Vector3.Dot(corner, light);
                    (shadowNear, shadowFar) = (MathF.Max(shadowNear, toLight), MathF.Min(shadowFar, toLight));
                }
            }
            _solidCount = _count - _solidsFrom;
            foreach (var shell in _shapes.Glass.OrderBy(s => s.Center.Z))
                if (shell.Radius * _owner.PixelsPerMeter >= 1f) AddShell(shell, 0, _glassBatches);

            depth = Range(near, far);
            shadowDepth = Range(shadowNear, shadowFar);
            _gl.BindBuffer(ArrayBuffer, _shapeBuffer);
            _gl.BufferData(ArrayBuffer, _count * ShapeSize * sizeof(float), _data, StreamDraw);

            static Vector2 Range(float near, float far)
            {
                if (near < far) return new Vector2(1f, 2f); // inga former
                float margin = MathF.Max((near - far) * 0.01f, 1e-6f);
                return new Vector2(near + margin, near - far + 2f * margin);
            }

            static SceneTexture? TextureOf(in Solid s) => s.Coat?.Texture ?? s.Skin?.Texture;
        }

        private static bool IsFinite(Vector3 p, float radius) => float.IsFinite(p.X + p.Y + p.Z + radius);

        private bool AddShell(in Shell s, int number, List<Batch> batches)
        {
            if (!IsFinite(s.Center, s.Radius)) return false;
            Add(new Vector4(s.Center, s.Radius), new Vector4(CellOf(s.Radius), 0f, 0f, 0f), new Vector4(s.Color, 0f),
                new Vector4(s.Turn.Right, s.Coat?.Repeat ?? 0f), new Vector4(s.Turn.Front, s.Selected ? 1f : 0f),
                new Vector4(s.Coat != null ? 1f : 0f, s.Grid ? 1f : 0f, 0f, number), s.Coat?.Texture, batches);
            return true;
        }

        private void Add(Vector4 a, Vector4 b, Vector4 color, Vector4 front, Vector4 right, Vector4 flags, SceneTexture? texture, List<Batch> batches)
        {
            var at = _data.AsSpan(_count * ShapeSize);
            a.CopyTo(at);
            b.CopyTo(at[4..]);
            color.CopyTo(at[8..]);
            front.CopyTo(at[12..]);
            right.CopyTo(at[16..]);
            flags.CopyTo(at[20..]);
            if (batches.Count > 0 && batches[^1].Texture == texture) batches[^1] = batches[^1] with { Count = batches[^1].Count + 1 };
            else batches.Add(new Batch(_count, 1, texture));
            _count++;
        }

        private void DrawBatches(List<Batch> batches)
        {
            foreach (var batch in batches)
            {
                Bind(0, batch.Texture is { } texture ? NameOf(texture) : 0);
                DrawShapes(batch.From, batch.Count);
            }
        }

        private void DrawShapes(int from, int count)
        {
            if (count == 0) return;
            const int stride = ShapeSize * sizeof(float);
            for (uint i = 0; i < ShapeSize / 4; i++)
                _gl.VertexAttribPointer(i, 4, Float, 0, stride, from * stride + (int)i * 4 * sizeof(float));
            _gl.DrawArraysInstanced(TriangleStrip, 0, 4, count);
        }

        // ---- Bilder på grafikkortet ----

        private readonly Dictionary<SceneTexture, uint> _textures = [];

        /// <summary>Texturen på grafikkortet, som skickas dit första gången den behövs, i alla sina storlekar.</summary>
        private uint NameOf(SceneTexture texture)
        {
            if (_textures.TryGetValue(texture, out uint name)) return name;
            if (_textures.Count >= 32)
            {
                // Bilder som har bytts ut eller inte används längre. De som behövs skickas igen.
                foreach (uint old in _textures.Values) DeleteTexture(old);
                _textures.Clear();
            }
            name = GenTexture();
            _gl.ActiveTexture(0x84C0);
            glBindTexture(Texture2D, name);
            for (int i = 0; i < texture.Levels.Count; i++)
            {
                var level = texture.Levels[i];
                var pinned = GCHandle.Alloc(level.Colors, GCHandleType.Pinned);
                try { glTexImage2D(Texture2D, i, 0x881B, level.Width, level.Height, 0, 0x1907, Float, pinned.AddrOfPinnedObject()); } // GL_RGB16F, GL_RGB
                finally { pinned.Free(); }
            }
            glTexParameteri(Texture2D, 0x2801, 0x2701); // GL_TEXTURE_MIN_FILTER: GL_LINEAR_MIPMAP_NEAREST
            glTexParameteri(Texture2D, 0x2800, 0x2601); // GL_TEXTURE_MAG_FILTER: GL_LINEAR
            return _textures[texture] = name;
        }

        private void Resize(int width, int height)
        {
            if (width == _width && height == _height) return;
            (_width, _height) = (width, height);
            if (_sceneTarget != 0)
            {
                _gl.DeleteFramebuffer(_sceneTarget);
                _gl.DeleteFramebuffer(_finalTarget);
                foreach (uint map in new[] { _colorMap, _shapeMap, _depthMap, _finalMap }) DeleteTexture(map);
            }
            _colorMap = Target(0x8058, width, height, 0x1908, 0x1401);  // GL_RGBA8
            _shapeMap = Target(0x8235, width, height, 0x8D94, 0x1404);  // GL_R32I: formens nummer
            _depthMap = Target(DepthFormat, width, height, 0x1902, Float);
            _finalMap = Target(0x881A, width, height, 0x1908, Float);   // GL_RGBA16F: linjärt ljus
            _sceneTarget = _gl.GenFramebuffer();
            _gl.BindFramebuffer(Framebuffer, _sceneTarget);
            _gl.FramebufferTexture2D(Framebuffer, ColorAttachment, Texture2D, _colorMap, 0);
            _gl.FramebufferTexture2D(Framebuffer, ColorAttachment + 1, Texture2D, _shapeMap, 0);
            _gl.FramebufferTexture2D(Framebuffer, DepthAttachment, Texture2D, _depthMap, 0);
            _gl.DrawBuffers(2, [ColorAttachment, ColorAttachment + 1]);
            CheckTarget();
            _finalTarget = _gl.GenFramebuffer();
            _gl.BindFramebuffer(Framebuffer, _finalTarget);
            _gl.FramebufferTexture2D(Framebuffer, ColorAttachment, Texture2D, _finalMap, 0);
            CheckTarget();
        }

        private void CheckTarget()
        {
            uint status = _gl.CheckFramebufferStatus(Framebuffer);
            if (status != 0x8CD5) throw new NotSupportedException($"Grafikkortet kan inte rita i bilden (0x{status:X}).");
        }

        private void Bind(uint unit, uint texture)
        {
            _gl.ActiveTexture(0x84C0 + unit);
            glBindTexture(Texture2D, texture);
        }
    }
}

using System.Runtime.InteropServices;

namespace VerletCore
{
    /// <summary>
    /// Grafikkortet, genom OpenGL 3.3, för ett fönster. OpenGL följer med Windows och grafikkortets drivrutin, så inga andra
    /// bibliotek behövs. Fönstrets klass ska ha stilen CS_OWNDC. Allt anropas från fönstrets tråd.
    /// </summary>
    internal sealed class OpenGl : IDisposable
    {
        private readonly IntPtr _window, _hdc;
        private IntPtr _context;

        /// <summary>Grafikkortets namn.</summary>
        public string Card { get; }

        /// <summary>Kastar <see cref="NotSupportedException"/> om datorn inte har OpenGL 3.3, till exempel över fjärrskrivbord.</summary>
        public OpenGl(IntPtr window)
        {
            _window = window;
            _hdc = GetDC(window);
            try
            {
                var format = new PixelFormatDescriptor
                {
                    Size = (short)Marshal.SizeOf<PixelFormatDescriptor>(), Version = 1, ColorBits = 32,
                    Flags = 0x25 // PFD_DRAW_TO_WINDOW | PFD_SUPPORT_OPENGL | PFD_DOUBLEBUFFER
                };
                int index = ChoosePixelFormat(_hdc, ref format);
                if (index == 0 || !SetPixelFormat(_hdc, index, ref format)) throw new NotSupportedException("Inget pixelformat för OpenGL.");
                _context = wglCreateContext(_hdc);
                if (_context == 0 || !wglMakeCurrent(_hdc, _context)) throw new NotSupportedException("OpenGL gick inte att starta.");
                string version = Marshal.PtrToStringAnsi(glGetString(0x1F02)) ?? "";
                Card = Marshal.PtrToStringAnsi(glGetString(0x1F01)) ?? "";
                var parts = version.Split('.', ' ');
                if (parts.Length < 2 || !int.TryParse(parts[0], out int major) || !int.TryParse(parts[1], out int minor) || major * 10 + minor < 33)
                    throw new NotSupportedException($"OpenGL {version} är för gammalt.");
                ActiveTexture = Load<OneUint>("glActiveTexture");
                AttachShader = Load<TwoUint>("glAttachShader");
                BindBuffer = Load<TwoUint>("glBindBuffer");
                BindFramebuffer = Load<TwoUint>("glBindFramebuffer");
                BindVertexArray = Load<OneUint>("glBindVertexArray");
                BufferData = Load<BufferDataCall>("glBufferData");
                CheckFramebufferStatus = Load<StatusCall>("glCheckFramebufferStatus");
                CompileShader = Load<OneUint>("glCompileShader");
                _createProgram = Load<CreateCall>("glCreateProgram");
                CreateShader = Load<StatusCall>("glCreateShader");
                DeleteShader = Load<OneUint>("glDeleteShader");
                _deleteFramebuffers = Load<NamesCall>("glDeleteFramebuffers");
                DrawArraysInstanced = Load<DrawCall>("glDrawArraysInstanced");
                DrawBuffers = Load<DrawBuffersCall>("glDrawBuffers");
                EnableVertexAttribArray = Load<OneUint>("glEnableVertexAttribArray");
                FramebufferTexture2D = Load<AttachCall>("glFramebufferTexture2D");
                _genBuffers = Load<NamesCall>("glGenBuffers");
                _genFramebuffers = Load<NamesCall>("glGenFramebuffers");
                _genVertexArrays = Load<NamesCall>("glGenVertexArrays");
                _getProgram = Load<GetCall>("glGetProgramiv");
                _getProgramLog = Load<LogCall>("glGetProgramInfoLog");
                _getShader = Load<GetCall>("glGetShaderiv");
                _getShaderLog = Load<LogCall>("glGetShaderInfoLog");
                _getUniformLocation = Load<LocationCall>("glGetUniformLocation");
                LinkProgram = Load<OneUint>("glLinkProgram");
                _shaderSource = Load<SourceCall>("glShaderSource");
                Uniform1 = Load<Uniform1Call>("glUniform1f");
                Uniform1i = Load<Uniform1iCall>("glUniform1i");
                Uniform2 = Load<Uniform2Call>("glUniform2f");
                Uniform3 = Load<Uniform3Call>("glUniform3f");
                UniformMatrix3 = Load<MatrixCall>("glUniformMatrix3fv");
                UseProgram = Load<OneUint>("glUseProgram");
                VertexAttribDivisor = Load<TwoUint>("glVertexAttribDivisor");
                VertexAttribPointer = Load<PointerCall>("glVertexAttribPointer");
                // Vänta inte på skärmen: det skulle hålla fönstrets tråd, och Windows visar ändå bara hela bilder i ett fönster.
                if (wglGetProcAddress("wglSwapIntervalEXT") is var swap and not 0) Marshal.GetDelegateForFunctionPointer<StatusCall>(swap)(0);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private static T Load<T>(string name) where T : Delegate
        {
            var address = wglGetProcAddress(name);
            // Vissa drivrutiner svarar 1, 2, 3 eller -1 när funktionen saknas.
            if (address is >= -1 and <= 3) throw new NotSupportedException($"{name} saknas.");
            return Marshal.GetDelegateForFunctionPointer<T>(address);
        }

        /// <summary>Riktar anropen till det här fönstret. Falskt om grafikkortet inte längre går att använda.</summary>
        public bool MakeCurrent() => _context != 0 && wglMakeCurrent(_hdc, _context);

        /// <summary>Visar den ritade bilden i fönstret.</summary>
        public bool Swap() => SwapBuffers(_hdc);

        /// <summary>Släpper allt som ligger på grafikkortet för fönstret. Texturer, buffertar och program försvinner med det.</summary>
        public void Dispose()
        {
            if (_context != 0)
            {
                wglMakeCurrent(0, 0);
                wglDeleteContext(_context);
                _context = 0;
                ReleaseDC(_window, _hdc);
            }
        }

        // ---- Det som behövs lite enklare ----

        public uint GenBuffer() => One(_genBuffers);
        public uint GenFramebuffer() => One(_genFramebuffers);
        public uint GenVertexArray() => One(_genVertexArrays);

        private static uint One(NamesCall call)
        {
            var names = new uint[1];
            call(1, names);
            return names[0];
        }

        public void DeleteFramebuffer(uint name) => _deleteFramebuffers(1, [name]);

        /// <summary>En textur utan mjuk övergång mellan pixlarna, som en bild kan ritas i.</summary>
        public static uint Target(int internalFormat, int width, int height, uint format, uint type)
        {
            uint name = GenTexture();
            glBindTexture(Texture2D, name);
            glTexImage2D(Texture2D, 0, internalFormat, width, height, 0, format, type, 0);
            glTexParameteri(Texture2D, 0x2800, 0x2600); // GL_TEXTURE_MAG_FILTER: GL_NEAREST
            glTexParameteri(Texture2D, 0x2801, 0x2600);
            glTexParameteri(Texture2D, 0x2802, 0x812F); // GL_TEXTURE_WRAP_S: GL_CLAMP_TO_EDGE
            glTexParameteri(Texture2D, 0x2803, 0x812F);
            return name;
        }

        public static uint GenTexture()
        {
            glGenTextures(1, out uint name);
            return name;
        }

        public static void DeleteTexture(uint name) => glDeleteTextures(1, ref name);

        /// <summary>Ett program för grafikkortet, av en del som placerar formerna och en som räknar varje pixel.</summary>
        public uint Program(string vertex, string fragment)
        {
            uint program = _createProgram();
            foreach (var (kind, source) in new[] { (0x8B31u, vertex), (0x8B30u, fragment) })
            {
                uint shader = CreateShader(kind);
                _shaderSource(shader, 1, [source], 0);
                CompileShader(shader);
                Check(_getShader, _getShaderLog, shader, 0x8B81);
                AttachShader(program, shader);
                DeleteShader(shader); // försvinner med programmet
            }
            LinkProgram(program);
            Check(_getProgram, _getProgramLog, program, 0x8B82);
            return program;

            static void Check(GetCall get, LogCall getLog, uint name, uint status)
            {
                get(name, status, out int ok);
                if (ok != 0) return;
                var log = new byte[4096];
                getLog(name, log.Length, out int length, log);
                throw new NotSupportedException(System.Text.Encoding.ASCII.GetString(log, 0, length));
            }
        }

        public int Location(uint program, string name) => _getUniformLocation(program, name);

        // ---- OpenGL ----

        public const uint Texture2D = 0x0DE1, ArrayBuffer = 0x8892, Framebuffer = 0x8D40, Float = 0x1406, TriangleStrip = 5, Triangles = 4;
        public const uint DepthTest = 0x0B71, Blend = 0x0BE2;

        public delegate void OneUint(uint a);
        public delegate void TwoUint(uint a, uint b);
        public delegate uint StatusCall(uint a);
        public delegate void BufferDataCall(uint target, IntPtr size, float[] data, uint usage);
        public delegate void DrawCall(uint mode, int first, int count, int instances);
        public delegate void DrawBuffersCall(int count, uint[] buffers);
        public delegate void AttachCall(uint target, uint attachment, uint textureTarget, uint texture, int level);
        public delegate void Uniform1Call(int location, float x);
        public delegate void Uniform1iCall(int location, int x);
        public delegate void Uniform2Call(int location, float x, float y);
        public delegate void Uniform3Call(int location, float x, float y, float z);
        public delegate void MatrixCall(int location, int count, byte transpose, float[] values);
        public delegate void PointerCall(uint index, int size, uint type, byte normalized, int stride, IntPtr offset);
        private delegate uint CreateCall();
        private delegate void NamesCall(int count, [In, Out] uint[] names);
        private delegate void GetCall(uint name, uint what, out int value);
        private delegate void LogCall(uint name, int size, out int length, [Out] byte[] log);
        private delegate int LocationCall(uint program, [MarshalAs(UnmanagedType.LPStr)] string name);
        private delegate void SourceCall(uint shader, int count, [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPStr)] string[] source, IntPtr length);

        public readonly OneUint ActiveTexture = null!, BindVertexArray = null!, CompileShader = null!, DeleteShader = null!, EnableVertexAttribArray = null!, LinkProgram = null!, UseProgram = null!;
        public readonly TwoUint AttachShader = null!, BindBuffer = null!, BindFramebuffer = null!, VertexAttribDivisor = null!;
        public readonly StatusCall CheckFramebufferStatus = null!, CreateShader = null!;
        public readonly BufferDataCall BufferData = null!;
        public readonly DrawCall DrawArraysInstanced = null!;
        public readonly DrawBuffersCall DrawBuffers = null!;
        public readonly AttachCall FramebufferTexture2D = null!;
        public readonly Uniform1Call Uniform1 = null!;
        public readonly Uniform1iCall Uniform1i = null!;
        public readonly Uniform2Call Uniform2 = null!;
        public readonly Uniform3Call Uniform3 = null!;
        public readonly MatrixCall UniformMatrix3 = null!;
        public readonly PointerCall VertexAttribPointer = null!;
        private readonly CreateCall _createProgram = null!;
        private readonly NamesCall _genBuffers = null!, _genFramebuffers = null!, _genVertexArrays = null!, _deleteFramebuffers = null!;
        private readonly GetCall _getProgram = null!, _getShader = null!;
        private readonly LogCall _getProgramLog = null!, _getShaderLog = null!;
        private readonly LocationCall _getUniformLocation = null!;
        private readonly SourceCall _shaderSource = null!;

        [DllImport("opengl32.dll")] public static extern void glBindTexture(uint target, uint texture);
        [DllImport("opengl32.dll")] public static extern void glBlendFunc(uint source, uint destination);
        [DllImport("opengl32.dll")] public static extern void glClear(uint mask);
        [DllImport("opengl32.dll")] public static extern void glClearColor(float red, float green, float blue, float alpha);
        [DllImport("opengl32.dll")] public static extern void glClearDepth(double depth);
        [DllImport("opengl32.dll")] public static extern void glDepthFunc(uint function);
        [DllImport("opengl32.dll")] public static extern void glDisable(uint what);
        [DllImport("opengl32.dll")] public static extern void glDrawArrays(uint mode, int first, int count);
        [DllImport("opengl32.dll")] public static extern void glEnable(uint what);
        [DllImport("opengl32.dll")] public static extern uint glGetError();
        [DllImport("opengl32.dll")] public static extern void glTexImage2D(uint target, int level, int internalFormat, int width, int height, int border, uint format, uint type, IntPtr pixels);
        [DllImport("opengl32.dll")] public static extern void glTexParameteri(uint target, uint name, int value);
        [DllImport("opengl32.dll")] public static extern void glViewport(int x, int y, int width, int height);
        [DllImport("opengl32.dll")] private static extern void glDeleteTextures(int count, ref uint texture);
        [DllImport("opengl32.dll")] private static extern void glGenTextures(int count, out uint texture);
        [DllImport("opengl32.dll")] private static extern IntPtr glGetString(uint name);
        [DllImport("opengl32.dll")] private static extern IntPtr wglCreateContext(IntPtr hdc);
        [DllImport("opengl32.dll")] private static extern bool wglDeleteContext(IntPtr context);
        [DllImport("opengl32.dll")] private static extern bool wglMakeCurrent(IntPtr hdc, IntPtr context);
        [DllImport("opengl32.dll", CharSet = CharSet.Ansi)] private static extern IntPtr wglGetProcAddress(string name);
        [DllImport("gdi32.dll")] private static extern int ChoosePixelFormat(IntPtr hdc, ref PixelFormatDescriptor format);
        [DllImport("gdi32.dll")] private static extern bool SetPixelFormat(IntPtr hdc, int index, ref PixelFormatDescriptor format);
        [DllImport("gdi32.dll")] private static extern bool SwapBuffers(IntPtr hdc);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr hdc);

        [StructLayout(LayoutKind.Sequential)]
        private struct PixelFormatDescriptor
        {
            public short Size, Version;
            public int Flags;
            public byte PixelType, ColorBits, RedBits, RedShift, GreenBits, GreenShift, BlueBits, BlueShift, AlphaBits, AlphaShift;
            public byte AccumBits, AccumRedBits, AccumGreenBits, AccumBlueBits, AccumAlphaBits, DepthBits, StencilBits, AuxBuffers, LayerType, Reserved;
            public int LayerMask, VisibleMask, DamageMask;
        }
    }
}

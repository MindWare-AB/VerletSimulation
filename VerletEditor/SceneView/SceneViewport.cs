using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Kameran i SceneView: vilken vy som visas, zoom och mitt, och omräkningen mellan meter i scenen och pixlar på skärmen.</summary>
    internal sealed class SceneViewport
    {
        private readonly SceneView _owner;

        internal SceneViewport(SceneView owner) => _owner = owner;

        public EditorView View
        {
            get => _view;
            set { _view = value; ResetRotation(); FitToScene(resetZoom: false); }
        }

        private EditorView _view = EditorView.Side;

        private float _halfExtent = 5f;        // halva bredden av det som syns, i meter

        // ---- Koordinater ----

        /// <summary>Pixlar per meter: så att scenen ryms vid zoom 1, gånger zoomen.</summary>
        internal float PixelsPerMeter => MathF.Max(1, MathF.Min(_owner.ClientSize.Width, _owner.ClientSize.Height)) / 2f / _halfExtent * _zoom;

        /// <summary>Minsta och största zoom, som faktor mot den som visar hela scenen.</summary>
        public const float MinZoom = ViewStatusBar.MinZoom, MaxZoom = ViewStatusBar.MaxZoom;

        /// <summary>Zoomen: 1 visar hela scenen, större förstorar och mindre förminskar. Vyns mitt ligger kvar.</summary>
        public float Zoom
        {
            get => _zoom;
            set
            {
                float zoom = Math.Clamp(value, MinZoom, MaxZoom);
                if (zoom == _zoom) return;
                _zoom = zoom;
                _owner.Invalidate();
                _owner.RaiseViewChanged(EventArgs.Empty);
            }
        }

        private float _zoom = 1f;

        /// <summary>
        /// Vyns mitt i meter, med x åt höger och y nedåt på skärmen: (x, z) ovanifrån och (x, −y) från sidan.
        /// Rullningslisterna flyttar den; inga Verlets flyttas.
        /// </summary>
        public Vector2 ViewCenter
        {
            get => _center;
            set
            {
                if (value == _center) return;
                _center = value;
                _owner.Invalidate();
                _owner.RaiseViewChanged(EventArgs.Empty);
            }
        }

        private Vector2 _center;

        /// <summary>Hur stor del av scenen som syns, i meter, på bredden och höjden.</summary>
        public SizeF VisibleSize => new(_owner.ClientSize.Width / PixelsPerMeter, _owner.ClientSize.Height / PixelsPerMeter);

        /// <summary>Scenens utsträckning i meter åt varje håll från origo, minst 5 m. Rullningslisterna går så långt.</summary>
        public float ContentExtent { get; private set; } = 5f;

        // ---- Vridning ----

        /// <summary>
        /// Vridningen kring skärmens lodräta axel, i radianer: kring y från sidan och kring z ovanifrån. Ett vågrätt drag
        /// med musen där ingen Verlet finns ändrar den, se <see cref="RotateBy"/>.
        /// </summary>
        public float Yaw { get; private set; }

        /// <summary>Vridningen kring skärmens vågräta axel, x, i radianer, efter <see cref="Yaw"/>. Ett lodrätt drag ändrar den.</summary>
        public float Pitch { get; private set; }

        /// <summary>Hur många radianer vyn vrids per pixel som musen dras.</summary>
        private const float RotatePerPixel = 0.008f;

        /// <summary>Från scenen till skärmens axlar, med vridningen: x åt höger, y uppåt och z mot betraktaren.</summary>
        private Matrix4x4 _toScreenAxes = Matrix4x4.Identity;

        /// <summary>Vridningen till skärmens axlar, för 3D-vyn; se <see cref="ScreenAxes"/>.</summary>
        internal Matrix4x4 ScreenAxesMatrix => _toScreenAxes;

        /// <summary>Från skärmens axlar tillbaka till scenen: den transponerade, eftersom det är en ren vridning.</summary>
        private Matrix4x4 _fromScreenAxes = Matrix4x4.Identity;

        /// <summary>
        /// Vrider vyn som när musen dras <paramref name="dx"/> och <paramref name="dy"/> pixlar: åt höger vrids scenen åt
        /// höger kring skärmens lodräta axel, nedåt tippas den kring x. Vridningen sker kring <paramref name="pivot"/>,
        /// som ligger kvar på samma plats på skärmen.
        /// </summary>
        internal void RotateBy(float dx, float dy, Vector3 pivot)
        {
            if (dx == 0f && dy == 0f) return;
            var before = PlaneOf(pivot);
            Yaw = Wrap(Yaw + dx * RotatePerPixel);
            Pitch = Wrap(Pitch + dy * RotatePerPixel);
            UpdateRotation();
            var after = PlaneOf(pivot);
            _center += new Vector2(after.X - before.X, Sign * (after.Y - before.Y));
            _owner.Invalidate();
            _owner.RaiseViewChanged(EventArgs.Empty);
        }

        /// <summary>
        /// Vridningen i scenen som får ett objekt att se ut att vridas precis som när <see cref="RotateBy"/> vrider vyn lika mycket.
        /// </summary>
        internal Quaternion TurnBy(float dx, float dy) => Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(
            AxesFor(Yaw + dx * RotatePerPixel, Pitch + dy * RotatePerPixel) * _fromScreenAxes));

        /// <summary>Tar bort vridningen, så att vyn visar rakt ovanifrån eller från sidan igen.</summary>
        internal void ResetRotation()
        {
            Yaw = Pitch = 0f;
            UpdateRotation();
        }

        private static float Wrap(float angle) => MathF.IEEERemainder(angle, 2f * MathF.PI);

        private void UpdateRotation()
        {
            _toScreenAxes = AxesFor(Yaw, Pitch);
            _fromScreenAxes = Matrix4x4.Transpose(_toScreenAxes);
        }

        private Matrix4x4 AxesFor(float yaw, float pitch)
        {
            // Scenens axlar uttryckta i skärmens: från sidan x, y, z; ovanifrån x, −z (z går nedåt) och y (mot betraktaren).
            Matrix4x4 baseAxes = _view == EditorView.Top
                ? new Matrix4x4(1, 0, 0, 0, 0, 0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1)
                : Matrix4x4.Identity;
            // System.Numerics multiplicerar radvektorer: först grundvyn, sedan kring skärmens y och sist kring skärmens x.
            return baseAxes * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateRotationX(pitch);
        }

        /// <summary>En punkt eller riktning i scenen uttryckt i skärmens axlar: x åt höger, y uppåt och z mot betraktaren.</summary>
        internal Vector3 ScreenAxes(Vector3 p) => Vector3.Transform(p, _toScreenAxes);

        /// <summary>Tillbaka från skärmens axlar till scenen.</summary>
        internal Vector3 FromScreenAxes(Vector3 p) => Vector3.Transform(p, _fromScreenAxes);

        /// <summary>Om kameran är vriden, så att scenen visas från ett annat håll än rakt ovanifrån eller från sidan.</summary>
        internal bool IsRotated => Yaw != 0f || Pitch != 0f;

        /// <summary>Var en punkt i scenen hamnar på skärmen, med kamerans vridning.</summary>
        internal PointF ToScreen(Vector3 world) => ToScreen(PlaneOf(world));

        /// <summary>
        /// De två koordinater som syns i vyn: (x, z) ovanifrån och (x, y) från sidan, med vyns vridning. Utan vridning är
        /// de precis scenens koordinater.
        /// </summary>
        internal Vector2 PlaneOf(Vector3 p)
        {
            var s = ScreenAxes(p);
            return new(s.X, -Sign * s.Y);
        }

        /// <summary>Byter ut de två synliga koordinaterna och behåller den dolda, i vyns vridning.</summary>
        internal Vector3 WithPlane(Vector3 p, Vector2 plane)
        {
            var s = ScreenAxes(p);
            return Vector3.Transform(new Vector3(plane.X, -Sign * plane.Y, s.Z), _fromScreenAxes);
        }

        /// <summary>z nedåt ovanifrån, y uppåt från sidan.</summary>
        private float Sign => _view == EditorView.Top ? 1f : -1f;

        internal PointF ToScreen(Vector2 plane)
        {
            float s = PixelsPerMeter;
            return new PointF(_owner.ClientSize.Width / 2f + (plane.X - _center.X) * s,
                              _owner.ClientSize.Height / 2f + (Sign * plane.Y - _center.Y) * s);
        }

        internal PointF ToScreen(SceneVerlet verlet) => ToScreen(PlaneOf(verlet.Position));

        internal float ScreenRadius(SceneVerlet verlet) => MathF.Max(2f, verlet.Radius * PixelsPerMeter);

        internal Vector2 ToPlane(Point screen) => ToPlane((PointF)screen);

        internal Vector2 ToPlane(PointF screen)
        {
            float s = PixelsPerMeter;
            return new Vector2((screen.X - _owner.ClientSize.Width / 2f) / s + _center.X,
                               Sign * ((screen.Y - _owner.ClientSize.Height / 2f) / s + _center.Y));
        }

        /// <summary>Den dolda koordinaten sorterar Verlets så att de närmaste ritas sist.</summary>
        internal float NearDepth(Vector3 p) => ScreenAxes(p).Z;

        /// <summary>Den dolda koordinaten, mot betraktaren: y ovanifrån, z från sidan, med vyns vridning.</summary>
        private float HiddenOf(Vector3 p) => ScreenAxes(p).Z;

        /// <summary>
        /// Ställer in skalan så att hela scenen syns vid zoom 1, minst 5 m åt varje håll, och lägger vyns mitt
        /// i origo. Med <paramref name="resetZoom"/> blir zoomen 1 igen, som när en scen öppnas.
        /// </summary>
        public void FitToScene(bool resetZoom = true)
        {
            GrowToFit();
            _halfExtent = ContentExtent;
            _center = Vector2.Zero;
            if (resetZoom) _zoom = 1f;
            _owner.Invalidate();
            _owner.RaiseViewChanged(EventArgs.Empty);
        }

        /// <summary>
        /// Vyn med zoom, mitt och vridning, som sparas med scenen. Skalan vid zoom 1 ingår, eftersom den annars räknas
        /// ur scenens storlek när filen öppnas, och samma zoom då kunde visa en annan storlek.
        /// </summary>
        internal SceneCamera Camera
        {
            get => new()
            {
                View = _view == EditorView.Top ? "top" : "side",
                Zoom = _zoom, HalfExtent = _halfExtent, CenterX = _center.X, CenterY = _center.Y, Yaw = Yaw, Pitch = Pitch
            };
            set
            {
                if (!value.IsValid()) return;
                _view = value.View == "top" ? EditorView.Top : EditorView.Side;
                Yaw = Wrap(value.Yaw);
                Pitch = Wrap(value.Pitch);
                UpdateRotation();
                GrowToFit();
                _halfExtent = value.HalfExtent;
                _zoom = Math.Clamp(value.Zoom, MinZoom, MaxZoom);
                _center = new Vector2(value.CenterX, value.CenterY);
                _owner.Invalidate();
                _owner.RaiseViewChanged(EventArgs.Empty);
            }
        }

        /// <summary>
        /// Räknar om hur långt scenen sträcker sig, så att rullningslisterna når allt, även det som flyttats
        /// utanför det som syns. Skalan ändras inte; det gör bara zoomen.
        /// </summary>
        internal void GrowToFit()
        {
            float extent = 5f;
            if (_owner.Scene != null)
                foreach (var v in _owner.Scene.Verlets)
                {
                    var p = PlaneOf(v.Position);
                    extent = MathF.Max(extent, (MathF.Max(MathF.Abs(p.X), MathF.Abs(p.Y)) + v.Radius) * 1.15f);
                }
            if (extent == ContentExtent) return;
            ContentExtent = extent;
            _owner.RaiseViewChanged(EventArgs.Empty);
        }
    }
}

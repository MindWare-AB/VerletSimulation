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
            set { _view = value; FitToScene(resetZoom: false); }
        }

        private EditorView _view = EditorView.Side;

        private float _halfExtent = 5f;        // halva bredden av det som syns, i meter

        // ---- Koordinater ----

        /// <summary>Pixlar per meter: så att scenen ryms vid zoom 1, gånger zoomen.</summary>
        internal float PixelsPerMeter => MathF.Max(1, MathF.Min(_owner.ClientSize.Width, _owner.ClientSize.Height)) / 2f / _halfExtent * _zoom;

        /// <summary>Minsta och största zoom, som faktor mot den som visar hela scenen.</summary>
        public const float MinZoom = 1f / 16f, MaxZoom = 16f;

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

        /// <summary>De två koordinater som syns i vyn: (x, z) ovanifrån och (x, y) från sidan.</summary>
        internal Vector2 PlaneOf(Vector3 p) => _view == EditorView.Top ? new(p.X, p.Z) : new(p.X, p.Y);

        /// <summary>Byter ut de två synliga koordinaterna och behåller den dolda.</summary>
        internal Vector3 WithPlane(Vector3 p, Vector2 plane) =>
            _view == EditorView.Top ? new(plane.X, p.Y, plane.Y) : new(plane.X, plane.Y, p.Z);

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
        internal float NearDepth(Vector3 p) => _view == EditorView.Top ? p.Y : p.Z;

        /// <summary>Den dolda koordinaten: y ovanifrån, z från sidan.</summary>
        private float HiddenOf(Vector3 p) => _view == EditorView.Top ? p.Y : p.Z;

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
        /// Zoomar och lägger vyns mitt så att en cirkel med mittpunkten <paramref name="center"/> och radien
        /// <paramref name="radius"/>, i meter, syns helt, med lite marginal.
        /// </summary>
        public void FrameCircle(Vector3 center, float radius)
        {
            if (radius > 0f) _zoom = Math.Clamp(0.9f * _halfExtent / radius, MinZoom, MaxZoom);
            CenterOn(center);
            _owner.Invalidate();
            _owner.RaiseViewChanged(EventArgs.Empty);
        }

        /// <summary>Lägger vyns mitt på <paramref name="p"/>, med zoomen oförändrad.</summary>
        public void CenterOn(Vector3 p)
        {
            var plane = PlaneOf(p);
            ViewCenter = new(plane.X, Sign * plane.Y);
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

        /// <summary>
        /// Rutnätets steg i meter, i serien … 0,1, 0,2, 0,5, 1, 2, 5, 10 …: det minsta steg som blir minst
        /// 24 pixlar på skärmen, så att det alltid finns ett lämpligt rutnät, hur mycket man än zoomar.
        /// </summary>
        public float GridStep
        {
            get
            {
                float minMeters = 24f * _owner.DeviceDpi / 96f / PixelsPerMeter;
                float decade = MathF.Pow(10f, MathF.Floor(MathF.Log10(minMeters)));
                foreach (float f in new[] { 1f, 2f, 5f })
                    if (decade * f >= minMeters) return decade * f;
                return decade * 10f;
            }
        }
    }
}

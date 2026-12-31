using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Kamera utan perspektiv, som editorns vy, som kretsar runt en punkt. Yaw vrider runt Y-axeln, Pitch är
    /// vinkeln ovanför horisontalplanet och Distance är avståndet till punkten: ju mindre, desto större syns allt.
    /// </summary>
    public class Camera
    {
        public Vector3 Target
        {
            get => _target;
            set => Set(ref _target, value);
        }
        private Vector3 _target;

        /// <summary>Kameran har flyttats, vridits eller zoomats.</summary>
        public event Action? Changed;

        private void Set<T>(ref T field, T value) where T : struct
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            Changed?.Invoke();
        }

        /// <summary>Vridning runt Y-axeln i radianer.</summary>
        public float Yaw
        {
            get => _yaw;
            set => Set(ref _yaw, value);
        }
        private float _yaw = 0.6f;

        /// <summary>Vinkel ovanför horisontalplanet i radianer; positiv tittar snett ovanifrån.</summary>
        public float Pitch
        {
            get => _pitch;
            set => Set(ref _pitch, Math.Clamp(value, -1.5f, 1.5f));
        }
        private float _pitch = 0.55f;

        public float Distance
        {
            get => _distance;
            set => Set(ref _distance, Math.Clamp(value, MinDistance, MaxDistance));
        }
        private float _distance = 12f;

        /// <summary>Avståndet där hela scenen syns, som är zoomen 1; se <see cref="ShowWhole"/>.</summary>
        private float _wholeDistance = 12f;

        /// <summary>Zoomen, som i editorn: 1 visar hela scenen, större förstorar och mindre förminskar. Målet ligger kvar mitt i vyn.</summary>
        public float Zoom
        {
            get => _wholeDistance / Distance;
            set => Distance = _wholeDistance / value;
        }

        /// <summary>
        /// Visar hela scenen: riktar kameran mot <paramref name="center"/> på avståndet <paramref name="distance"/>, som blir zoomen 1.
        /// Gränserna för zoomen är som i editorn, se <see cref="ViewStatusBar.MinZoom"/>.
        /// </summary>
        public void ShowWhole(Vector3 center, float distance)
        {
            _wholeDistance = distance;
            MinDistance = distance / ViewStatusBar.MaxZoom;
            MaxDistance = distance / ViewStatusBar.MinZoom;
            Target = center;
            Distance = distance;
            Changed?.Invoke(); // zoomen kan ha ändrats fast avståndet är detsamma
        }

        public float MinDistance { get; set; } = 1f;
        public float MaxDistance { get; set; } = 100f;

        /// <summary>Vertikalt synfält i radianer.</summary>
        public float FieldOfView { get; set; } = 50f * MathF.PI / 180f;

        /// <summary>Riktningen från målet till kameran.</summary>
        private Vector3 Backward => new(
            MathF.Cos(Pitch) * MathF.Sin(Yaw),
            MathF.Sin(Pitch),
            MathF.Cos(Pitch) * MathF.Cos(Yaw));

        public Vector3 Forward => -Backward;
        public Vector3 Right => Vector3.Normalize(Vector3.Cross(Forward, Vector3.UnitY));
        public Vector3 Up => Vector3.Cross(Right, Forward);

        /// <summary>Brännvidd i pixlar för en rityta med höjden <paramref name="viewHeight"/>.</summary>
        public float FocalLength(float viewHeight) => viewHeight / 2f / MathF.Tan(FieldOfView / 2f);

        /// <summary>Pixlar per meter i en rityta med höjden <paramref name="viewHeight"/>, lika på alla djup: som på avståndet <see cref="Distance"/> med synfältet.</summary>
        public float PixelsPerMeter(float viewHeight) => FocalLength(viewHeight) / Distance;

        /// <summary>Var en punkt i scenen hamnar i ritytan.</summary>
        public PointF Project(Vector3 point, SizeF view)
        {
            float scale = PixelsPerMeter(view.Height);
            Vector3 rel = point - Target;
            return new PointF(view.Width / 2f + Vector3.Dot(rel, Right) * scale, view.Height / 2f - Vector3.Dot(rel, Up) * scale);
        }

        /// <summary>
        /// Från scenen till skärmens axlar, för radvektorer: x åt höger, y uppåt och z mot betraktaren; se <see cref="IScene3DView.ScreenAxes"/>.
        /// </summary>
        public Matrix4x4 ScreenAxes
        {
            get
            {
                Vector3 r = Right, u = Up, f = Forward;
                return new Matrix4x4(r.X, u.X, -f.X, 0f, r.Y, u.Y, -f.Y, 0f, r.Z, u.Z, -f.Z, 0f, 0f, 0f, 0f, 1f);
            }
        }

        /// <summary>
        /// Vridningen i scenen som får ett objekt att se ut att vridas precis som när kameran i stället vrids så här mycket, i radianer, medan den
        /// står still. Till skillnad från <see cref="Pitch"/> har den ingen gräns.
        /// </summary>
        public Quaternion TurnBy(float yaw, float pitch) => Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(
            Matrix4x4.CreateRotationY(-(Yaw + yaw)) * Matrix4x4.CreateRotationX(Pitch + pitch) * Matrix4x4.Transpose(ScreenAxes)));

        /// <summary>
        /// Strålen genom en punkt på skärmen: startpunkt och normerad riktning. Alla strålar är parallella med blickriktningen
        /// och börjar <see cref="RayStart"/> meter framför målet, så att allt som syns ligger framför startpunkten.
        /// </summary>
        public (Vector3 origin, Vector3 direction) ScreenRay(PointF screen, SizeF view)
        {
            float scale = PixelsPerMeter(view.Height);
            return (Target + Right * ((screen.X - view.Width / 2f) / scale) + Up * ((view.Height / 2f - screen.Y) / scale) - Forward * RayStart, Forward);
        }

        /// <summary>Längre än någon scen, men inte så långt att positionerna tappar i noggrannhet, som de skulle göra på kamerans avstånd.</summary>
        private const float RayStart = 1000f;
    }
}

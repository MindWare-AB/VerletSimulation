using System.Numerics;

namespace VerletSimulation
{
    /// <summary>
    /// Perspektivkamera som kretsar runt en punkt. Yaw vrider runt Y-axeln, Pitch är
    /// vinkeln ovanför horisontalplanet och Distance är avståndet till punkten.
    /// </summary>
    public class Camera
    {
        public Vector3 Target { get; set; } = Vector3.Zero;

        /// <summary>Vridning runt Y-axeln i radianer.</summary>
        public float Yaw { get; set; } = 0.6f;

        /// <summary>Vinkel ovanför horisontalplanet i radianer; positiv tittar snett ovanifrån.</summary>
        public float Pitch
        {
            get => _pitch;
            set => _pitch = Math.Clamp(value, -1.5f, 1.5f);
        }
        private float _pitch = 0.55f;

        public float Distance
        {
            get => _distance;
            set => _distance = Math.Clamp(value, MinDistance, MaxDistance);
        }
        private float _distance = 12f;

        public float MinDistance { get; set; } = 1f;
        public float MaxDistance { get; set; } = 100f;

        /// <summary>Vertikalt synfält i radianer.</summary>
        public float FieldOfView { get; set; } = 50f * MathF.PI / 180f;

        /// <summary>Punkter närmare kameran än så här ritas inte.</summary>
        public float NearPlane { get; set; } = 0.05f;

        public Vector3 Eye => Target + Distance * new Vector3(
            MathF.Cos(Pitch) * MathF.Sin(Yaw),
            MathF.Sin(Pitch),
            MathF.Cos(Pitch) * MathF.Cos(Yaw));

        public Vector3 Forward => Vector3.Normalize(Target - Eye);
        public Vector3 Right => Vector3.Normalize(Vector3.Cross(Forward, Vector3.UnitY));
        public Vector3 Up => Vector3.Cross(Right, Forward);

        /// <summary>Brännvidd i pixlar för en rityta med höjden <paramref name="viewHeight"/>.</summary>
        public float FocalLength(float viewHeight) => viewHeight / 2f / MathF.Tan(FieldOfView / 2f);

        /// <summary>Avstånd längs kamerans blickriktning, används för djupsortering.</summary>
        public float Depth(Vector3 point) => Vector3.Dot(point - Eye, Forward);

        /// <summary>
        /// Projicerar en punkt till skärmen. Returnerar false om punkten ligger bakom kameran.
        /// <paramref name="scale"/> är hur många pixlar en meter blir på det djupet.
        /// </summary>
        public bool Project(Vector3 point, SizeF view, out PointF screen, out float scale)
        {
            Vector3 rel = point - Eye;
            float depth = Vector3.Dot(rel, Forward);
            if (depth < NearPlane)
            {
                screen = PointF.Empty;
                scale = 0f;
                return false;
            }

            scale = FocalLength(view.Height) / depth;
            screen = new PointF(
                view.Width / 2f + Vector3.Dot(rel, Right) * scale,
                view.Height / 2f - Vector3.Dot(rel, Up) * scale);
            return true;
        }

        /// <summary>Strålen från kameran genom en punkt på skärmen: startpunkt och normerad riktning.</summary>
        public (Vector3 origin, Vector3 direction) ScreenRay(PointF screen, SizeF view)
        {
            float f = FocalLength(view.Height);
            Vector3 direction = Forward
                + Right * ((screen.X - view.Width / 2f) / f)
                + Up * ((view.Height / 2f - screen.Y) / f);
            return (Eye, Vector3.Normalize(direction));
        }
    }
}

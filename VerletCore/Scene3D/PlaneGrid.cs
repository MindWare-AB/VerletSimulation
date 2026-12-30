using System.Numerics;

namespace VerletCore
{
    /// <summary>View > Show Grid 2D i VerletEditor och VerletSimulation: ett rutnät i ett plan genom scenens origo, bakom allt i scenen.</summary>
    public static class PlaneGrid
    {
        /// <summary>Så stor del av vyn, medelvärdet av bredden och höjden, som en ruta ungefär är.</summary>
        private const float Share = 0.1f;

        /// <summary>
        /// Rutans sida i meter: det av 1, 2 och 5, gånger en tiopotens, som är närmast en tiondel av vyn, så att rutorna är
        /// ungefär lika stora på skärmen vid varje zoom och alltid har ett jämnt mått.
        /// </summary>
        public static float StepOf(Size view, float pixelsPerMeter)
        {
            float wanted = Share * (view.Width + view.Height) / 2f / pixelsPerMeter;
            float ten = MathF.Pow(10f, MathF.Floor(MathF.Log10(wanted)));
            return new[] { 1f, 2f, 5f, 10f }.Select(s => s * ten).MinBy(s => MathF.Abs(MathF.Log(s / wanted)));
        }

        /// <summary>
        /// Linjerna i planet genom x-axeln och <paramref name="secondAxis"/>, klippta till vyn. Rutnätet ligger i scenen, så det
        /// följer med när vyn rullas, zoomas och vrids, och tar aldrig slut. Vrids vyn tills planet ses från kanten ligger
        /// linjerna för tätt, och då är bara den genom origo kvar. <paramref name="turn"/> är hur planet har vridits i scenen,
        /// se <see cref="SceneTurn.Plane"/>.
        /// </summary>
        public static IReadOnlyList<BackdropLine> LinesOf(IScene3DView view, Vector3 secondAxis, Matrix4x4 turn)
        {
            var lines = new List<BackdropLine>();
            float width = view.ClientSize.Width, height = view.ClientSize.Height;
            if (width <= 0f || height <= 0f) return lines;

            var toScreenAxes = view.ScreenAxes;
            var origin = Vector3.Transform(turn.Translation, toScreenAxes) * view.PixelsPerMeter;
            var o = new Vector2(view.OriginOnScreen.X + origin.X, view.OriginOnScreen.Y - origin.Y);
            float cell = StepOf(view.ClientSize, view.PixelsPerMeter) * view.PixelsPerMeter;
            Vector2 first = CellSide(Vector3.UnitX), second = CellSide(secondAxis);
            Add(first, second);
            Add(second, first);
            return lines;

            // En rutas sida längs en axel, i pixlar.
            Vector2 CellSide(Vector3 axis)
            {
                var s = Vector3.Transform(Vector3.TransformNormal(axis, turn), toScreenAxes) * cell;
                return new Vector2(s.X, -s.Y);
            }

            // Linjerna längs along, en för varje steg across från origo.
            void Add(Vector2 across, Vector2 along)
            {
                float area = Cross(across, along), length = along.Length();
                if (length < 1e-3f) return;
                if (MathF.Abs(area) / length < 4f * view.DeviceDpi / 96f)
                {
                    AddLine(0);
                    return;
                }
                float min = float.PositiveInfinity, max = float.NegativeInfinity;
                foreach (var corner in new Vector2[] { new(0f, 0f), new(width, 0f), new(0f, height), new(width, height) })
                {
                    float at = Cross(corner - o, along) / area;
                    min = MathF.Min(min, at);
                    max = MathF.Max(max, at);
                }
                for (int i = (int)MathF.Ceiling(min); i <= (int)MathF.Floor(max); i++) AddLine(i);

                void AddLine(int i)
                {
                    if (Clip(o + across * i, along / length, width, height) is { } line)
                        lines.Add(new BackdropLine(line.A, line.B, i == 0));
                }
            }

            static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
        }

        /// <summary>Den del av en oändlig linje som är i vyn, eller null.</summary>
        private static (PointF A, PointF B)? Clip(Vector2 point, Vector2 direction, float width, float height)
        {
            float from = float.NegativeInfinity, to = float.PositiveInfinity;
            if (!Limit(point.X, direction.X, width) || !Limit(point.Y, direction.Y, height) || from >= to) return null;
            return (new PointF(point + direction * from), new PointF(point + direction * to));

            bool Limit(float at, float speed, float size)
            {
                if (MathF.Abs(speed) < 1e-6f) return at >= 0f && at <= size;
                float a = -at / speed, b = (size - at) / speed;
                from = MathF.Max(from, MathF.Min(a, b));
                to = MathF.Min(to, MathF.Max(a, b));
                return true;
            }
        }
    }
}

using System.Numerics;

namespace VerletEditor
{
    internal sealed partial class SceneRenderer
    {
        /// <summary>Så stor del av vyn, medelvärdet av bredden och höjden, som en ruta i planets rutnät ungefär är.</summary>
        private const float PlaneGridShare = 0.1f;

        /// <summary>
        /// Rutans sida i meter i View > Show Grid 2D: det av 1, 2 och 5, gånger en tiopotens, som är närmast en tiondel av vyn,
        /// så att rutorna är lika stora på skärmen vid varje zoom och alltid har ett jämnt mått.
        /// </summary>
        internal float PlaneGridStep
        {
            get
            {
                float wanted = PlaneGridShare * (_owner.ClientSize.Width + _owner.ClientSize.Height) / 2f / _owner.Viewport.PixelsPerMeter;
                float ten = MathF.Pow(10f, MathF.Floor(MathF.Log10(wanted)));
                return new[] { 1f, 2f, 5f, 10f }.Select(s => s * ten).MinBy(s => MathF.Abs(MathF.Log(s / wanted)));
            }
        }

        /// <summary>
        /// Linjerna i View > Show Grid 2D, klippta till vyn: xy-planet med z = 0 i From Side och xz-planet med y = 0 i From Top. Rutnätet
        /// ligger i scenen, så det följer med när vyn rullas, zoomas och vrids, och tar aldrig slut. Vrids vyn tills planet ses
        /// från kanten ligger linjerna för tätt, och då är bara den genom origo kvar.
        /// </summary>
        internal IReadOnlyList<BackdropLine> PlaneGridLines()
        {
            var lines = new List<BackdropLine>();
            float width = _owner.ClientSize.Width, height = _owner.ClientSize.Height;
            if (!_owner.ShowPlaneGrid || width <= 0f || height <= 0f) return lines;

            var origin = _owner.Viewport.ToScreen(Vector3.Zero);
            var o = new Vector2(origin.X, origin.Y);
            float step = PlaneGridStep;
            Vector2 first = CellSide(Vector3.UnitX), second = CellSide(_owner.View == EditorView.Top ? Vector3.UnitZ : Vector3.UnitY);
            Add(first, second);
            Add(second, first);
            return lines;

            // En rutas sida längs en axel, i pixlar.
            Vector2 CellSide(Vector3 axis)
            {
                var s = _owner.Viewport.ScreenAxes(axis) * (step * _owner.Viewport.PixelsPerMeter);
                return new Vector2(s.X, -s.Y);
            }

            // Linjerna längs along, en för varje steg across från origo.
            void Add(Vector2 across, Vector2 along)
            {
                float area = Cross(across, along), length = along.Length();
                if (length < 1e-3f) return;
                if (MathF.Abs(area) / length < 4f * _owner.DeviceDpi / 96f)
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

        /// <summary>Ritar rutnätet i 2D, bakom allt annat. I 3D ritar Scene3DRenderer samma linjer på bakgrunden.</summary>
        private void DrawPlaneGrid(Graphics g)
        {
            float width = MathF.Max(1f, MathF.Round(_owner.DeviceDpi / 96f));
            using var line = new Pen(ColorScheme.PlaneGrid, width);
            using var axis = new Pen(ColorScheme.PlaneGridAxis, width);
            foreach (var l in PlaneGridLines().OrderBy(l => l.IsAxis)) g.DrawLine(l.IsAxis ? axis : line, l.A, l.B);
        }
    }
}

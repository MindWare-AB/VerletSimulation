using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// En platt triangel sedd längs z. Var i triangeln en punkt (x, y) ligger, och djupet där, är linjära i x och y, så talen räknas ut
    /// en gång per triangel.
    /// </summary>
    public readonly struct FlatTriangle
    {
        private readonly Vector3 _a;
        private readonly float _edgeB, _edgeC; // djupet från A till B och till C

        /// <summary>Hur mycket vikterna för B och C ändras per meter i x och i y.</summary>
        public readonly float Bx, Cx, By, Cy;

        /// <summary>Vinkelrätt mot ytan, mot betraktaren.</summary>
        public readonly Vector3 Normal;

        /// <summary>Falskt om triangeln ses rakt från kanten, och då inte syns.</summary>
        public readonly bool Visible;

        public FlatTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 e = b - a, f = c - a, normal = Vector3.Cross(e, f);
            float size = normal.Length();
            _a = a;
            (_edgeB, _edgeC) = (e.Z, f.Z);
            Visible = float.IsFinite(size) && MathF.Abs(normal.Z) > 1e-5f * size;
            if (!Visible) return;
            (Bx, Cx, By, Cy) = (f.Y / normal.Z, -e.Y / normal.Z, -f.X / normal.Z, e.X / normal.Z);
            Normal = normal / (normal.Z < 0f ? -size : size);
        }

        /// <summary>Om (x, y) är i triangeln. Ger då vikterna för B och C, och djupet.</summary>
        public bool Contains(float x, float y, out float b, out float c, out float z)
        {
            const float Edge = 1e-5f; // så att det inte blir någon springa mellan två trianglar
            float dx = x - _a.X, dy = y - _a.Y;
            b = Bx * dx + By * dy;
            c = Cx * dx + Cy * dy;
            z = _a.Z + b * _edgeB + c * _edgeC;
            return Visible && b >= -Edge && c >= -Edge && b + c <= 1f + Edge;
        }
    }
}

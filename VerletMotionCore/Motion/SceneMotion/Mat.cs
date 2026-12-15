using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletMotionCore
{
    /// <summary>3×3-matris som verkar på kolumnvektorer.</summary>
    internal readonly struct Mat
    {
        private readonly double[] _m; // radvis

        private Mat(double[] m) => _m = m;

        public static Mat Identity => new([1, 0, 0, 0, 1, 0, 0, 0, 1]);

        private static Mat Rotation(char axis, double degrees)
        {
            double a = degrees * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            return axis switch
            {
                'X' => new([1, 0, 0, 0, c, -s, 0, s, c]),
                'Y' => new([c, 0, s, 0, 1, 0, -s, 0, c]),
                _ => new([c, -s, 0, s, c, 0, 0, 0, 1])
            };
        }

        /// <summary>
        /// Vridningar kring x, y och z (vinklarna i den ordningen), utförda i <paramref name="order"/>:
        /// för "XYZ" först kring x, sedan y och sist z, som i ASF/AMC-formatet.
        /// </summary>
        public static Mat Euler(IReadOnlyList<double> xyz, string order)
        {
            var result = Identity;
            foreach (char axis in order.ToUpperInvariant())
            {
                int i = axis - 'X';
                if (i is < 0 or > 2) continue;
                result = Rotation(axis, xyz[i]) * result;
            }
            return result;
        }

        public Mat Transposed => new([_m[0], _m[3], _m[6], _m[1], _m[4], _m[7], _m[2], _m[5], _m[8]]);

        public static Mat operator *(Mat a, Mat b)
        {
            var r = new double[9];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    r[i * 3 + j] = a._m[i * 3] * b._m[j] + a._m[i * 3 + 1] * b._m[3 + j] + a._m[i * 3 + 2] * b._m[6 + j];
            return new(r);
        }

        public static Vec operator *(Mat a, Vec v) => new(
            a._m[0] * v.X + a._m[1] * v.Y + a._m[2] * v.Z,
            a._m[3] * v.X + a._m[4] * v.Y + a._m[5] * v.Z,
            a._m[6] * v.X + a._m[7] * v.Y + a._m[8] * v.Z);
    }
}

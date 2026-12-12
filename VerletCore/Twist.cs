using System.Numerics;

namespace VerletCore
{
    /// <summary>En axel i kroppens lokala koordinatsystem, se <see cref="TwistGeometry.Frame"/>.</summary>
    public enum BodyAxis { X, Y, Z }

    /// <summary>
    /// Mäter vridvinkeln i en vinkel: riktningen led → B kring axeln led → A, från en referensriktning som
    /// följer kroppen. Referensen är en axel i kroppens lokala koordinatsystem, som byggs av tre Verlets:
    /// x går från höger till vänster, y från mitten mellan dem mot ursprunget och z framåt. För ett skelett
    /// är de roten och de båda höfterna.
    /// </summary>
    public static class TwistGeometry
    {
        /// <summary>
        /// Minsta sinus för vinkeln mellan axeln och B, och mellan axeln och referensen, för att vridningen ska
        /// räknas. Närmare axeln än så (ungefär 2 grader) saknar vridningen betydelse: en rak led har ingen.
        /// </summary>
        public const float MinSine = 0.035f;

        /// <summary>Kroppens lokala axlar, eller null om de tre Verlets ligger på en linje.</summary>
        public static (Vector3 X, Vector3 Y, Vector3 Z)? Frame(Vector3 origin, Vector3 left, Vector3 right)
        {
            Vector3 x = left - right, up = origin - (left + right) / 2f;
            float lx = x.Length();
            if (lx < 1e-6f) return null;
            x /= lx;
            up -= x * Vector3.Dot(up, x);
            float ly = up.Length();
            if (ly < 1e-4f * lx) return null;
            up /= ly;
            return (x, up, Vector3.Cross(x, up));
        }

        public static Vector3 AxisOf((Vector3 X, Vector3 Y, Vector3 Z) frame, BodyAxis axis) =>
            axis switch { BodyAxis.X => frame.X, BodyAxis.Y => frame.Y, _ => frame.Z };

        /// <summary>
        /// Vridvinkeln i radianer, från -π till π, positiv enligt högerhandsregeln kring riktningen från leden
        /// mot A, eller NaN om riktningen mot B eller referensen nästan sammanfaller med axeln.
        /// </summary>
        public static float Twist(Vector3 a, Vector3 joint, Vector3 b, Vector3 reference)
        {
            Vector3 u = a - joint, c = b - joint;
            float lu = u.Length(), lc = c.Length();
            if (lu < 1e-6f || lc < 1e-6f) return float.NaN;
            u /= lu;
            Vector3 cp = c - u * Vector3.Dot(c, u), rp = reference - u * Vector3.Dot(reference, u);
            if (cp.Length() < MinSine * lc || rp.Length() < MinSine) return float.NaN;
            return MathF.Atan2(Vector3.Dot(Vector3.Cross(rp, cp), u), Vector3.Dot(rp, cp));
        }

        /// <summary>Vinkeln i grader omräknad till intervallet -180 till 180.</summary>
        public static float Wrap(float degrees)
        {
            degrees %= 360f;
            return degrees > 180f ? degrees - 360f : degrees < -180f ? degrees + 360f : degrees;
        }
    }
}

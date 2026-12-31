using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// A stannar mot en yta, triangeln mellan tre hörn, med sin egen yta mot den. Det gäller bara
    /// själva triangeln: bredvid den är vägen fri, och mot en kant eller ett hörn knuffas A bort från den närmaste punkten där. Båda sidorna är
    /// lika, och A stannar på den sida den kommer från. B är det första hörnet.
    /// </summary>
    public class SurfaceConstraint(Verlet a, IReadOnlyList<Verlet> corners, float bounce = TouchConstraint.DefaultBounce) : TouchConstraint(a, corners, bounce)
    {
        internal override TouchConstraint For(Verlet a, float bounce) => new SurfaceConstraint(a, Corners, bounce);

        /// <summary>
        /// Avståndet från triangeln till A:s mitt, riktningen dit från den närmaste punkten, och hörnens andelar i den punkten. Har mitten gått
        /// igenom ytan i det här delsteget är avståndet negativt, och riktningen mot den sida den kom från.
        /// </summary>
        public override (Vector3 normal, float distance, Vector4 shares) Contact(int face)
        {
            Vector3 p = A.Position, p0 = Corners[0].Position, p1 = Corners[1].Position, p2 = Corners[2].Position;
            var (foot, shares) = Closest(p, p0, p1, p2);
            var plane = FigureShape.NormalOf(p0, p1, p2);

            Vector3 from = Before(A), q0 = Before(Corners[0]), q1 = Before(Corners[1]), q2 = Before(Corners[2]);
            float height = Vector3.Dot(plane, p - p0), before = Vector3.Dot(FigureShape.NormalOf(q0, q1, q2), from - q0);
            if (height * before < 0f)
            {
                // Mitten har bytt sida av planet. Gick den genom triangeln, eller förbi den?
                float t = before / (before - height);
                Vector3 r0 = Vector3.Lerp(q0, p0, t), r1 = Vector3.Lerp(q1, p1, t), r2 = Vector3.Lerp(q2, p2, t), at = Vector3.Lerp(from, p, t);
                float size = MathF.Max(Vector3.DistanceSquared(r0, r1), Vector3.DistanceSquared(r0, r2));
                if (Vector3.DistanceSquared(Closest(at, r0, r1, r2).point, at) <= 1e-6f * size) return (before > 0f ? plane : -plane, -MathF.Abs(height), new Vector4(shares, 0f));
            }

            float distance = Vector3.Distance(p, foot);
            return (distance > 1e-6f ? (p - foot) / distance : before < 0f ? -plane : plane, distance, new Vector4(shares, 0f));
        }

        /// <summary>Den punkt i triangeln a, b, c som är närmast p, inuti, på en kant eller i ett hörn, och hörnens andelar i den, som tillsammans är 1.</summary>
        public static (Vector3 point, Vector3 shares) Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, normal = Vector3.Cross(ab, ac);
            float area = normal.LengthSquared();
            if (area > 1e-20f)
            {
                float forB = Vector3.Dot(Vector3.Cross(p - a, ac), normal) / area, forC = Vector3.Dot(Vector3.Cross(ab, p - a), normal) / area;
                if (forB >= 0f && forC >= 0f && forB + forC <= 1f) return (a + ab * forB + ac * forC, new Vector3(1f - forB - forC, forB, forC));
            }
            // Utanför triangeln är den närmaste punkten på en av kanterna.
            float ofAb = Along(a, b), ofBc = Along(b, c), ofCa = Along(c, a);
            Vector3 onAb = Vector3.Lerp(a, b, ofAb), onBc = Vector3.Lerp(b, c, ofBc), onCa = Vector3.Lerp(c, a, ofCa);
            float dAb = Vector3.DistanceSquared(p, onAb), dBc = Vector3.DistanceSquared(p, onBc), dCa = Vector3.DistanceSquared(p, onCa);
            if (dAb <= dBc && dAb <= dCa) return (onAb, new Vector3(1f - ofAb, ofAb, 0f));
            return dBc <= dCa ? (onBc, new Vector3(0f, 1f - ofBc, ofBc)) : (onCa, new Vector3(ofCa, 0f, 1f - ofCa));

            float Along(Vector3 from, Vector3 to)
            {
                var edge = to - from;
                float length = edge.LengthSquared();
                return length > 1e-20f ? Math.Clamp(Vector3.Dot(p - from, edge) / length, 0f, 1f) : 0f;
            }
        }
    }
}

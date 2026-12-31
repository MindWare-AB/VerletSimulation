using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// A stannar mot en volym, tetraedern mellan fyra hörn, och studsar: mot insidan i <see cref="VolumeInsideConstraint"/> eller mot utsidan i
    /// <see cref="VolumeOutsideConstraint"/>. Vad som är utåt räknas från det hörn som inte är med i triangeln, så att det stämmer också om
    /// volymen vänds ut och in. Är den helt platt finns ingen insida, och då gör constrainten inget.
    /// </summary>
    public abstract class VolumeConstraint(Verlet a, IReadOnlyList<Verlet> corners, float bounce) : TouchConstraint(a, corners, bounce)
    {
        /// <summary>De fyra trianglarna: tre hörn var, och det fjärde, som är på insidan.</summary>
        protected static readonly (int I, int J, int K, int Inner)[] Sides =
            [.. FigureShape.Triangles<int>([0, 1, 2, 3]).Select(t => (t[0], t[1], t[2], 6 - t[0] - t[1] - t[2]))];

        /// <summary>Riktningen ut från en av trianglarna, noll om volymen är platt, och hur långt utanför den en punkt är, negativt på insidan.</summary>
        protected static (Vector3 normal, float height) Outward(ReadOnlySpan<Vector3> corners, int side, Vector3 point)
        {
            var (i, j, k, inner) = Sides[side];
            var normal = FigureShape.NormalOf(corners[i], corners[j], corners[k]);
            float inwards = Vector3.Dot(normal, corners[inner] - corners[i]);
            if (MathF.Abs(inwards) < 1e-6f) return (Vector3.Zero, 0f);
            if (inwards > 0f) normal = -normal;
            return (normal, Vector3.Dot(normal, point - corners[i]));
        }

        /// <summary>Den punkt på en av trianglarna som är närmast, och de fyra hörnens andelar i den.</summary>
        protected static (Vector3 point, Vector4 shares) Closest(ReadOnlySpan<Vector3> corners, int side, Vector3 point)
        {
            var (i, j, k, _) = Sides[side];
            var (foot, on) = SurfaceConstraint.Closest(point, corners[i], corners[j], corners[k]);
            var shares = Vector4.Zero;
            (shares[i], shares[j], shares[k]) = (on.X, on.Y, on.Z);
            return (foot, shares);
        }

        /// <summary>Den punkt på volymens yta som är närmast, dit strecket ritas.</summary>
        public static Vector3 Closest(Vector3 point, ReadOnlySpan<Vector3> corners)
        {
            var best = Closest(corners, 0, point).point;
            for (int side = 1; side < Sides.Length; side++)
                if (Closest(corners, side, point).point is var foot && Vector3.DistanceSquared(foot, point) < Vector3.DistanceSquared(best, point)) best = foot;
            return best;
        }

        /// <summary>Radien, i meter, för det största klot som får plats i volymen, eller noll om den är platt.</summary>
        public static float Room(ReadOnlySpan<Vector3> c)
        {
            float area = 0f;
            foreach (var (i, j, k, _) in Sides) area += Vector3.Cross(c[j] - c[i], c[k] - c[i]).Length() / 2f;
            float volume = MathF.Abs(Vector3.Dot(Vector3.Cross(c[1] - c[0], c[2] - c[0]), c[3] - c[0])) / 6f;
            return area > 0f ? 3f * volume / area : 0f;
        }
    }

    /// <summary>
    /// A hålls helt inuti volymen och studsar mot insidan. Den är alltid på rätt sida om alla fyra trianglar, så den kommer inte ut hur fort den
    /// än rör sig, och är den utanför från början flyttas den in.
    /// </summary>
    public sealed class VolumeInsideConstraint(Verlet a, IReadOnlyList<Verlet> corners, float bounce = TouchConstraint.DefaultBounce) : VolumeConstraint(a, corners, bounce)
    {
        public override int Faces => Sides.Length;

        internal override TouchConstraint For(Verlet a, float bounce) => new VolumeInsideConstraint(a, Corners, bounce);

        public override (Vector3 normal, float distance, Vector4 shares) Contact(int face)
        {
            ReadOnlySpan<Vector3> now = [Corners[0].Position, Corners[1].Position, Corners[2].Position, Corners[3].Position];
            var (outward, height) = Outward(now, face, A.Position);
            return outward == Vector3.Zero ? default : (-outward, -height, Closest(now, face, A.Position).shares);
        }
    }

    /// <summary>
    /// A hålls helt utanför volymen, som är solid, och studsar mot utsidan. Vid en kant eller ett hörn knuffas den från den närmaste punkten där.
    /// Går mitten in i eller tvärs igenom volymen i ett delsteg läggs den tillbaka utanför den triangel den gick in genom. Är den inuti från
    /// början flyttas den ut genom den närmaste.
    /// </summary>
    public sealed class VolumeOutsideConstraint(Verlet a, IReadOnlyList<Verlet> corners, float bounce = TouchConstraint.DefaultBounce) : VolumeConstraint(a, corners, bounce)
    {
        internal override TouchConstraint For(Verlet a, float bounce) => new VolumeOutsideConstraint(a, Corners, bounce);

        public override (Vector3 normal, float distance, Vector4 shares) Contact(int face)
        {
            ReadOnlySpan<Vector3> now = [Corners[0].Position, Corners[1].Position, Corners[2].Position, Corners[3].Position];
            ReadOnlySpan<Vector3> before = [Before(Corners[0]), Before(Corners[1]), Before(Corners[2]), Before(Corners[3])];
            Vector3 p = A.Position, from = Before(A);

            // Vägen i delsteget, sedd från volymen: när den passerar in genom den sista av trianglarnas plan, och ut genom den första.
            float enter = 0f, leave = 1f;
            int entered = -1, nearest = 0;
            float highest = float.NegativeInfinity;
            for (int side = 0; side < Sides.Length; side++)
            {
                var (normal, height) = Outward(now, side, p);
                var (normalBefore, start) = Outward(before, side, from);
                if (normal == Vector3.Zero || normalBefore == Vector3.Zero) return default;
                if (height > highest) (highest, nearest) = (height, side);
                if (start > 0f && height > 0f) leave = -1f; // utanför samma plan hela vägen
                else if (start > 0f && start / (start - height) >= enter) (enter, entered) = (start / (start - height), side);
                else if (start <= 0f && height > 0f) leave = MathF.Min(leave, start / (start - height));
            }
            if (entered >= 0 && enter <= leave || highest <= 0f)
            {
                int side = entered >= 0 && enter <= leave ? entered : nearest;
                var (normal, height) = Outward(now, side, p);
                return (normal, height, Closest(now, side, p).shares);
            }

            var (foot, shares) = Closest(now, 0, p);
            for (int side = 1; side < Sides.Length; side++)
                if (Closest(now, side, p) is var other && Vector3.DistanceSquared(other.point, p) < Vector3.DistanceSquared(foot, p)) (foot, shares) = other;
            float distance = Vector3.Distance(p, foot);
            return (distance > 1e-6f ? (p - foot) / distance : Outward(now, nearest, p).normal, distance, shares);
        }
    }
}

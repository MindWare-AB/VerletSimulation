using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// A hålls på ett avstånd från planet genom en ytas tre hörn. Avståndet räknas från A:s mitt till planet genom hörnens mittpunkter, och
    /// är positivt på ytans utsida och negativt på dess insida. Med <paramref name="atLeast"/> får A vara längre bort, men inte närmare eller på
    /// andra sidan. Planet fortsätter utanför ytans kanter. B är det första hörnet.
    /// </summary>
    public class PlaneConstraint(Verlet a, IReadOnlyList<Verlet> corners, float distance, bool atLeast) : Constraint(a, corners[0])
    {
        public IReadOnlyList<Verlet> Corners { get; } = corners;
        public float Distance { get; } = distance;
        public bool AtLeast { get; } = atLeast;

        /// <summary>Hur mycket avståndet ska öka, i meter, för att det ska stämma; negativt om det ska minska. Noll om hörnen ligger på en linje.</summary>
        public float Error
        {
            get
            {
                var (normal, _, height) = PlaneAt();
                if (normal == Vector3.Zero) return 0f;
                float error = Distance - height;
                return AtLeast && (Distance >= 0f ? error <= 0f : error >= 0f) ? 0f : error;
            }
        }

        private (Vector3 normal, Vector3 middle, float height) PlaneAt()
        {
            Vector3 p0 = Corners[0].Position, p1 = Corners[1].Position, p2 = Corners[2].Position;
            var normal = FigureShape.NormalOf(p0, p1, p2);
            var middle = (p0 + p1 + p2) / 3f;
            return (normal, middle, Vector3.Dot(normal, A.Position - middle));
        }

        /// <summary>Avståndet från <paramref name="point"/> till planet genom hörnen, med tecken, och punkten i planet mitt för den.</summary>
        public static (float distance, Vector3 foot) Measure(Vector3 point, Vector3 p0, Vector3 p1, Vector3 p2)
        {
            Vector3 normal = FigureShape.NormalOf(p0, p1, p2), middle = (p0 + p1 + p2) / 3f;
            float height = Vector3.Dot(normal, point - middle);
            return (height, normal == Vector3.Zero ? middle : point - normal * height);
        }

        /// <summary>
        /// Knuffar A och hörnen åt var sitt håll längs planets normal. Hörnen delar på knuffen så att den verkar där A är: de närmaste får mest, och
        /// ytan börjar rotera när A trycker på den långt från mitten.
        /// </summary>
        public override void Solve()
        {
            float error = Error;
            if (error == 0f) return;
            var (normal, middle, _) = PlaneAt();

            // Hörnens andelar: plan ur minsta kvadratmetoden, i planets två axlar. Summan är 1.
            var u = Vector3.Normalize(Vector3.Cross(MathF.Abs(normal.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX, normal));
            var v = Vector3.Cross(normal, u);
            Span<Vector2> at = stackalloc Vector2[SceneFigure.SurfaceCorners];
            float uu = 0f, uv = 0f, vv = 0f;
            for (int i = 0; i < at.Length; i++)
            {
                var r = Corners[i].Position - middle;
                at[i] = new Vector2(Vector3.Dot(r, u), Vector3.Dot(r, v));
                (uu, uv, vv) = (uu + at[i].X * at[i].X, uv + at[i].X * at[i].Y, vv + at[i].Y * at[i].Y);
            }
            float determinant = uu * vv - uv * uv;
            var offset = A.Position - middle;
            var a = new Vector2(Vector3.Dot(offset, u), Vector3.Dot(offset, v));
            var slope = determinant > 1e-6f * (uu + vv) * (uu + vv) ? new Vector2(vv * a.X - uv * a.Y, uu * a.Y - uv * a.X) / determinant : Vector2.Zero;

            Span<float> share = stackalloc float[SceneFigure.SurfaceCorners];
            float sum = A.InverseMass;
            for (int i = 0; i < share.Length; i++)
            {
                share[i] = 1f / share.Length + Vector2.Dot(at[i], slope);
                sum += share[i] * share[i] * Corners[i].InverseMass;
            }
            if (sum <= 0f) return;
            var push = normal * (error / sum);
            A.Position += push * A.InverseMass;
            for (int i = 0; i < share.Length; i++) Corners[i].Position -= push * (share[i] * Corners[i].InverseMass);
        }
    }
}

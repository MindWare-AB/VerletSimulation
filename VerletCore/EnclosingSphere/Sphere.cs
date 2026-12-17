using System.Numerics;

namespace VerletCore
{
    public static partial class EnclosingSphere
    {
        /// <summary>Ett klot i beräkningen: medelpunkt och radie. En negativ radie betyder ingen sfär.</summary>
        private readonly record struct Sphere(Vector3 Center, float Radius);
    }
}

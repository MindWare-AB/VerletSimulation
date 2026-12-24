using System.Numerics;

namespace VerletCore
{
    public static partial class SceneRoot
    {
        private readonly record struct Ball(Vector3 Center, float Radius);
    }
}

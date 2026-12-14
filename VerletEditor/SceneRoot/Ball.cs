using System.Numerics;

namespace VerletEditor
{
    public static partial class SceneRoot
    {
        private readonly record struct Ball(Vector3 Center, float Radius);
    }
}

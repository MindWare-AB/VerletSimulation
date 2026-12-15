using VerletMotionCore;

namespace VerletMotion;

public partial class Form1
{
    /// <summary>En kropp i skålen: vilken Verlet i scenen varje led är, och rörelsen den dras mot.</summary>
    private sealed record Body(Dictionary<string, int> Joints, SceneMotion Motion);
}

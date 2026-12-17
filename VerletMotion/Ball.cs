using VerletMotionCore;

namespace VerletMotion;

public partial class Form1
{
    /// <summary>
    /// En kropp i skålen: vilken Verlet i scenen varje led är, id för dess omslutande Verlet, rörelsen den dras mot
    /// och filen den lades till från.
    /// </summary>
    private sealed record Ball(Dictionary<string, int> Joints, int Ring, SceneMotion Motion, string Source);
}

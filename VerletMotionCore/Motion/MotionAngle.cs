using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletMotionCore
{
    /// <summary>
    /// En vinkel vid en led mellan två ben: ändpunkterna A och B och ledpunkten Joint, med namn som i
    /// <see cref="MotionJoint"/>, gränserna för böjningen i grader och för vridningen, om den har några.
    /// </summary>
    public sealed record MotionAngle(string A, string Joint, string B, double Min, double Max, MotionTwist? Twist);
}

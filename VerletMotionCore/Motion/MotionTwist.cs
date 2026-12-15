using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VerletMotionCore
{
    /// <summary>Gränserna för vridningen i grader, referensaxeln och de tre leder som kroppens koordinatsystem byggs av.</summary>
    public sealed record MotionTwist(double Min, double Max, VerletCore.BodyAxis Axis, string Origin, string Left, string Right);
}

using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>
    /// Gränserna för vridningen i en vinkel: riktningen mot B kring axeln mot A, i grader från referensaxeln i
    /// koordinatsystemet som tre Verlets i kroppen bildar, se <see cref="TwistGeometry"/>.
    /// </summary>
    public class SceneTwist
    {
        /// <summary>Minsta vridvinkel i grader, -180 till 180.</summary>
        public float Min { get; set; }

        /// <summary>Största vridvinkel i grader, högst 360 över den minsta; över 180 när intervallet går förbi 180.</summary>
        public float Max { get; set; }

        /// <summary>Id för de tre Verlets som kroppens koordinatsystem byggs av, t.ex. roten och vänster och höger höft.</summary>
        public int Origin { get; set; }
        public int Left { get; set; }
        public int Right { get; set; }

        /// <summary>Axeln i kroppens koordinatsystem som vridningen mäts från.</summary>
        public BodyAxis Axis { get; set; }
    }
}


namespace VerletCore;

/// <summary>
/// En kropp i en sparad VerletSimulation-fil: vilken Verlet i scenen varje led är, dess omslutande Verlet, rörelsen den
/// dras mot och om den har startats. Position, riktning, bildruta och varv sparas också, så att filen går att läsa;
/// File > Open får dem ur Verlets och tiden.
/// </summary>
public sealed class SavedBody
{
    /// <summary>Filen som kroppen lades till från.</summary>
    public string Source { get; set; } = "";

    /// <summary>Vilken Verlet i scenen varje led är, efter ledens namn.</summary>
    public Dictionary<string, int> Joints { get; set; } = [];

    /// <summary>Id för kroppens omslutande Verlet.</summary>
    public int Ring { get; set; }

    /// <summary>
    /// Om kroppen har startats, så att den redan har lyfts in i skålen. En kropp som inte har startats lyfts in när
    /// Body > Iterate startar simuleringen.
    /// </summary>
    public bool Started { get; set; }

    /// <summary>Rotens position, x, y och z i meter.</summary>
    public float[] Position { get; set; } = [0, 0, 0];

    /// <summary>Riktningen kroppen är vänd åt, i grader från z-axeln mot x-axeln.</summary>
    public double HeadingDegrees { get; set; }

    /// <summary>Aktuell bildruta i rörelsen, räknat från 1.</summary>
    public int Frame { get; set; }

    /// <summary>Aktuellt varv genom rörelsen, räknat från 1.</summary>
    public long Loop { get; set; }

    /// <summary>Hur mycket rörelsen är vriden efter kroppen, i radianer, se MotionConstraint.Steer; 0 för en kropp som hålls i sitt plan.</summary>
    public float Steer { get; set; }

    /// <summary>Fötternas grepp: farten x, y och z och hur länge underlaget har burit, se MotionConstraint.GripState.</summary>
    public float[] Grip { get; set; } = [0, 0, 0, 0];

    /// <summary>Rörelsen kroppen dras mot, med skelettet och alla bildrutor.</summary>
    public SceneMotion? Motion { get; set; }
}

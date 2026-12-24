namespace VerletCore;

/// <summary>Kamerans läge i en sparad VerletSimulation-fil.</summary>
public sealed class SavedCamera
{
    /// <summary>Punkten kameran tittar på, x, y och z i meter.</summary>
    public float[] Target { get; set; } = [0, 0, 0];

    /// <summary>Vridningen i grader.</summary>
    public double Yaw { get; set; }

    /// <summary>Lutningen i grader.</summary>
    public double Pitch { get; set; }

    /// <summary>Avståndet till punkten i meter.</summary>
    public float Distance { get; set; }

    /// <summary>Det minsta avståndet i meter.</summary>
    public float MinDistance { get; set; }

    /// <summary>Det största avståndet i meter.</summary>
    public float MaxDistance { get; set; }

    /// <summary>Synfältet i grader.</summary>
    public double FieldOfViewDegrees { get; set; }
}

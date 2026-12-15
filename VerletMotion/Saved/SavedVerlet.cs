namespace VerletMotion;

/// <summary>En Verlet i simuleringen i en sparad VerletMotion-fil: var den är, var den var, hur snabbt den rör sig och om den är tung.</summary>
public sealed class SavedVerlet
{
    /// <summary>Positionen, x, y och z i meter.</summary>
    public float[] Position { get; set; } = [0, 0, 0];

    /// <summary>Positionen före senaste delsteget.</summary>
    public float[] PreviousPosition { get; set; } = [0, 0, 0];

    /// <summary>Hastigheten i m/s.</summary>
    public float[] Velocity { get; set; } = [0, 0, 0];

    /// <summary>Om den är tung, så att ingenting flyttar den.</summary>
    public bool Heavy { get; set; }
}

namespace VerletCore;

/// <summary>En Verlet i simuleringen i en sparad VerletSimulation-fil: var den är, var den var, hur snabbt den rör sig och om den är tung.</summary>
public sealed class SavedVerlet
{
    /// <summary>Positionen, x, y och z i meter.</summary>
    public float[] Position { get; set; } = [0, 0, 0];

    /// <summary>Positionen före senaste delsteget.</summary>
    public float[] PreviousPosition { get; set; } = [0, 0, 0];

    /// <summary>Hastigheten i m/s.</summary>
    public float[] Velocity { get; set; } = [0, 0, 0];

    /// <summary>Om den är fäst (pinned), så att ingenting flyttar den. Hette förut Heavy.</summary>
    public bool Pinned { get; set; }

    /// <summary>
    /// Läser "heavy" ur äldre filer, från innan egenskapen bytte namn till <see cref="Pinned"/>: true gör Verleten
    /// fäst. Skrivs aldrig, eftersom värdet alltid läses som null.
    /// </summary>
    [System.Text.Json.Serialization.JsonPropertyName("heavy")]
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? PinnedFromHeavy
    {
        get => null;
        set { if (value == true) Pinned = true; }
    }
}

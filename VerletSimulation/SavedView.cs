namespace VerletSimulation;

/// <summary>
/// Vyn av en scen: vad kameran ser på, vridningen, zoomen och området som rullningslisterna går över, som klotet med mitten i
/// Middle och radien Extent. WholeDistance är kamerans avstånd vid zoom 1. Talvektorer är x, y och z.
/// </summary>
public record SavedView(float[] Target, float Yaw, float Pitch, float Zoom, float WholeDistance, float[] Middle, float Extent)
{
    /// <summary>Om alla värden finns och går att visa; filen kan ha ändrats för hand.</summary>
    public bool IsValid() =>
        Target is { Length: 3 } && Middle is { Length: 3 } && Target.Concat(Middle).Append(Yaw).Append(Pitch).All(float.IsFinite)
        && float.IsFinite(Zoom) && Zoom > 0f && float.IsFinite(WholeDistance) && WholeDistance > 0f && float.IsFinite(Extent) && Extent > 0f;
}

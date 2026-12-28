namespace VerletCore
{
    /// <summary>
    /// Ett streck på bakgrunden, bakom allt i scenen, i vyns pixlar. <paramref name="IsAxis"/> är de mörkare strecken genom origo.
    /// </summary>
    public readonly record struct BackdropLine(PointF A, PointF B, bool IsAxis);
}

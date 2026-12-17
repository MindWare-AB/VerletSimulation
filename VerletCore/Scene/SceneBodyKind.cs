namespace VerletCore
{
    /// <summary>Vilken sorts Body en Verlet i en scen är, se <see cref="SceneVerlet.Body"/>.</summary>
    public enum SceneBodyKind
    {
        /// <summary>En <see cref="InnerBody"/>: den minsta cirkeln som omsluter sina Verlets.</summary>
        Inner,
        /// <summary>En <see cref="OuterBody"/>: den största tomma cirkeln mellan sina Verlets, som måste vara minst tre.</summary>
        Outer
    }
}

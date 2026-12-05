namespace VerletSimulation
{
    /// <summary>
    /// Label som ritas dubbelbuffrat, så att text som ändras ofta inte flimrar
    /// eller syns halvritad medan resten av fönstret ritas om.
    /// </summary>
    public class BufferedLabel : Label
    {
        public BufferedLabel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }
    }
}

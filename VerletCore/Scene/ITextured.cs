namespace VerletCore
{
    /// <summary>Något i scenen som ritas med en bild i 3D, eller med sin vanliga färg när den är null.</summary>
    public interface ITextured
    {
        /// <summary>
        /// Om <paramref name="texture"/> är namnet på en bild som följer med VerletEditor som resurs, och inte en fil: ett enda
        /// ord, som head. En bildfil har alltid en filändelse eller en mapp.
        /// </summary>
        static bool IsResource(string texture) => texture.IndexOfAny(['.', '/', '\\', ':']) < 0;

        /// <summary>Hela sökvägen till en bildfil, eller namnet på en resurs, se <see cref="IsResource"/>.</summary>
        string? Texture { get; set; }
    }
}

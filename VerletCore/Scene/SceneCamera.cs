namespace VerletCore
{
    /// <summary>
    /// Hur VerletEditor visade scenen när den sparades, så att den öppnas med samma zoom, position och vridning.
    /// Påverkar bara editorns vy; simuleringen bryr sig inte om den.
    /// </summary>
    public sealed record SceneCamera
    {
        /// <summary>Vyn: "side" från sidan eller "top" ovanifrån.</summary>
        public string View { get; set; } = "side";

        /// <summary>Zoomen, där 1 visar <see cref="HalfExtent"/> meter åt varje håll från mitten.</summary>
        public float Zoom { get; set; } = 1f;

        /// <summary>Halva bredden, i meter, av det som syns vid zoom 1.</summary>
        public float HalfExtent { get; set; }

        /// <summary>Vyns mitt i meter, med x åt höger och y nedåt på skärmen.</summary>
        public float CenterX { get; set; }
        public float CenterY { get; set; }

        /// <summary>Vyns vridning i radianer, kring skärmens lodräta och vågräta axel.</summary>
        public float Yaw { get; set; }
        public float Pitch { get; set; }

        /// <summary>Om värdena går att använda, t.ex. i en fil som har ändrats för hand.</summary>
        public bool IsValid() =>
            Zoom > 0f && HalfExtent > 0f && float.IsFinite(Zoom) && float.IsFinite(HalfExtent) &&
            float.IsFinite(CenterX) && float.IsFinite(CenterY) && float.IsFinite(Yaw) && float.IsFinite(Pitch);
    }
}

namespace VerletCore
{
    /// <summary>Mapparna med filer i projektets mapp Data, där programmens fildialoger startar.</summary>
    public static class DataFolder
    {
        /// <summary>Scenerna som görs i VerletEditor (verlet), se <see cref="SceneFileName"/>.</summary>
        public const string EditorScenes = "VerletEditor";

        /// <summary>Scenerna som sparas i VerletSimulation (scen).</summary>
        public const string SimulationScenes = "VerletSimulation";

        /// <summary>Rörelsefilerna (asf och amc).</summary>
        public const string Motions = "MotionData";

        /// <summary>Bilderna som Verlets och fast avstånd kan ritas med i 3D (ITextured).</summary>
        public const string Textures = "TextureData";

        /// <summary>Mappen i Data, som ligger bredvid projekten och letas uppåt från programmets mapp, eller null om den inte finns.</summary>
        public static string? Find(string name)
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "Data", name);
                if (Directory.Exists(candidate)) return candidate;
            }
            return null;
        }
    }
}

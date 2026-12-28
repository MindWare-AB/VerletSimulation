using System.Text.Json.Nodes;

namespace VerletCore;

/// <summary>
/// Allt i VerletSimulations fönster som File > Save sparar och File > Open återskapar: scenen med skålen och kropparna,
/// varje kropp med sin rörelse, bildruta och varv, simuleringens tillstånd med varje Verlet, och kameran.
/// </summary>
public sealed class SavedScene
{
    /// <summary>Märker filen som en VerletSimulation-fil, så att File > Open känner igen den: <see cref="SavedSceneFile.FormatName"/>.</summary>
    public string Format { get; set; } = "";

    /// <summary>Filformatets version.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Scenen med skålen och kropparna, som simuleringen byggs ur, i VerletCores scenformat.</summary>
    public JsonNode? Scene { get; set; }

    /// <summary>Skålens id i scenen, eller 0 om den inte har någon skål.</summary>
    public int Bowl { get; set; }

    /// <summary>Kropparna, i den ordning de lades till.</summary>
    public List<SavedBody> Bodies { get; set; } = [];

    // ---- Simuleringen ----

    /// <summary>Simuleringens tid i sekunder.</summary>
    public double Time { get; set; }

    /// <summary>Det senaste delstegets längd i sekunder, som hastigheten räknas om efter.</summary>
    public float LastSubStep { get; set; }

    /// <summary>Gravitationen, x, y och z i m/s².</summary>
    public float[] Gravity { get; set; } = [0, -9.81f, 0];

    /// <summary>Delsteg per steg.</summary>
    public int SubSteps { get; set; }

    /// <summary>Varv per delsteg som constraints löses.</summary>
    public int SolverIterations { get; set; }

    /// <summary>Om simuleringen gick när filen sparades.</summary>
    public bool Running { get; set; }

    /// <summary>Varje Verlet i simuleringen, i simuleringens ordning, som är scenens.</summary>
    public List<SavedVerlet> Verlets { get; set; } = [];

    /// <summary>Kamerans läge.</summary>
    public SavedCamera? Camera { get; set; }
}

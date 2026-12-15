using System.Numerics;

namespace VerletMotion;

/// <summary>
/// Huvudfönstret: en skål som i testfönstret i VerletEditor, med samma storlek och utseende. Den är en tung
/// Verlet som ritas som trådnät av VerletSimulations SimulationView, och kameran står rakt från sidan,
/// med litet synfält, så att hela skålen syns.
/// </summary>
public partial class Form1 : Form
{
    /// <summary>Skålens radie i meter, samma som skålen som VerletEditors Import Motion lägger till.</summary>
    private const float BowlRadius = 32f;

    /// <summary>Skålens mitt: rakt ovanför origo, så att botten ligger vid y = 0.</summary>
    private static readonly Vector3 BowlCenter = new(0f, BowlRadius, 0f);

    /// <summary>
    /// Synfältet i grader, som i VerletEditors testfönster: så litet att bilden nästan blir en parallellprojektion,
    /// utan perspektivets böjda ringar.
    /// </summary>
    private const float FieldOfViewDegrees = 0.2f;

    private readonly Simulation _simulation = new();

    public Form1()
    {
        InitializeComponent();

        // Skålen är tung, så att ingenting flyttar den. Färgen syns inte: SimulationView ritar skålar i sina egna blå toner.
        var bowl = new Verlet(BowlCenter.X, BowlCenter.Y, BowlCenter.Z, BowlRadius, 0f, Color.FromArgb(70, 150, 230))
        {
            IsHeavy = true
        };
        _simulation.Verlets.Add(bowl);
        simulationView.Containers = new HashSet<Verlet> { bowl };
        SetStartView(simulationView.Camera, BowlCenter, BowlRadius);
        simulationView.Simulation = _simulation;
    }

    // ---- File-menyn ----

    // New, Open och Save gör ännu ingenting: det finns inget dokument att skapa, öppna eller spara.
    private void NewMenuItem_Click(object? sender, EventArgs e) { }

    private void OpenMenuItem_Click(object? sender, EventArgs e) { }

    private void SaveMenuItem_Click(object? sender, EventArgs e) { }

    /// <summary>File > Exit stänger fönstret och därmed programmet.</summary>
    private void ExitMenuItem_Click(object? sender, EventArgs e) => Close();

    /// <summary>
    /// Fönstret skalas med skärmens DPI och kan då bli större än skärmen. Det krymps i så fall så att det får plats
    /// på arbetsytan, utan aktivitetsfältet, och centreras där.
    /// </summary>
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var area = Screen.FromControl(this).WorkingArea;
        if (Width <= area.Width && Height <= area.Height) return;
        Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
        Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
    }

    /// <summary>
    /// Startvyn, som i VerletEditors testfönster (TestCamera.SetStartView): vågrätt längs x-axeln, med z åt höger
    /// och y uppåt, riktad mot <paramref name="focus"/> så att en sfär med radien <paramref name="focusRadius"/> fyller höjden.
    /// </summary>
    private static void SetStartView(Camera camera, Vector3 focus, float focusRadius)
    {
        camera.Yaw = -MathF.PI / 2f;
        camera.Pitch = 0f;
        camera.Target = focus;
        camera.FieldOfView = FieldOfViewDegrees * MathF.PI / 180f;
        float distance = focusRadius * 1.15f / MathF.Tan(camera.FieldOfView / 2f); // med lite marginal
        camera.MinDistance = distance * 0.1f;
        camera.MaxDistance = distance * 20f;
        camera.Distance = distance;
    }
}

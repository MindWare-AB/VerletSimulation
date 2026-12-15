using System.Diagnostics;
using System.Numerics;
using VerletMotionCore;

namespace VerletMotion;

/// <summary>
/// Huvudfönstret: en skål som i testfönstret i VerletEditor, med samma storlek och utseende, och kropparna som
/// Body > Add lägger i den. Skålen och kropparna är en scen, som simuleringen byggs ur med SceneBuilder, och
/// kropparna byggs, dras mot sin rörelse och kolliderar som i editorns testfönster, med VerletMotionCore.
/// Body > Iterate startar simuleringen, som Test > Iterate i editorn.
/// </summary>
public partial class Form1 : Form
{
    /// <summary>
    /// Synfältet i grader, som i VerletEditors testfönster: så litet att bilden nästan blir en parallellprojektion,
    /// utan perspektivets böjda ringar.
    /// </summary>
    private const float FieldOfViewDegrees = 0.2f;

    /// <summary>Hur stor del av fönstrets höjd och bredd kroppen fyller när Body > Add har zoomat in på den.</summary>
    private const float BodyShareOfView = 0.8f;

    /// <summary>Hur stor del av fönstrets höjd kroppen tar upp när Body > Iterate startar, som i editorns testfönster.</summary>
    private const float BodyShareOfHeightWhenRunning = 0.5f;

    // Scenen med skålen och kropparna. Simuleringen byggs om ur den när en kropp läggs till.
    private readonly Scene _scene = new();
    private readonly SceneVerlet _bowl;
    private readonly List<Body> _bodies = [];

    // Kroppar som inte har lyfts in i skålen än; det görs när simuleringen startar, se TestScene.LiftIntoBowl.
    private readonly HashSet<Body> _notStarted = [];

    private Simulation _simulation = new();

    // Simuleringen stegas med samma timer och samma längsta steg som i VerletSimulations fönster.
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly Stopwatch _clock = new();

    public Form1()
    {
        InitializeComponent();

        // Skålen är tung, så att ingenting flyttar den, och lika stor som den som editorns Import Motion lägger till.
        _bowl = new SceneVerlet
        {
            Id = _scene.NextId(),
            Position = TestScene.BowlCenter,
            Radius = TestScene.BowlRadius,
            Heavy = true
        };
        _scene.Verlets.Add(_bowl);
        // Kroppens ben, constraints för fast avstånd, som röda streck mellan mittpunkterna, som i editorns testfönster.
        simulationView.ShowConstraints = true;
        Rebuild();
        SetStartView(simulationView.Camera, TestScene.BowlCenter, TestScene.BowlRadius);

        _timer.Tick += OnTick;
        FormClosed += (_, _) => _timer.Dispose();
    }

    // ---- File-menyn ----

    // New, Open och Save gör ännu ingenting: det finns inget dokument att skapa, öppna eller spara.
    private void NewMenuItem_Click(object? sender, EventArgs e) { }

    private void OpenMenuItem_Click(object? sender, EventArgs e) { }

    private void SaveMenuItem_Click(object? sender, EventArgs e) { }

    /// <summary>File > Exit stänger fönstret och därmed programmet.</summary>
    private void ExitMenuItem_Click(object? sender, EventArgs e) => Close();

    // ---- Body-menyn ----

    /// <summary>
    /// Body > Add: väljer en scenfil, som walk.json eller Human.json, i en fildialog som startar i MotionData,
    /// och lägger kroppen ur rörelsen i den i skålen med <see cref="AddBody"/>.
    /// </summary>
    private void AddBodyMenuItem_Click(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Lägg till kropp",
            Filter = "JSON-filer (*.json)|*.json|Alla filer (*.*)|*.*",
            InitialDirectory = FindMotionDataFolder() ?? "",
            RestoreDirectory = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        string name = Path.GetFileName(dialog.FileName);
        try
        {
            if (SceneMotion.ReadFrom(dialog.FileName) is not { } motion)
            {
                MessageBox.Show(this, $"{name} har ingen rörelse att bygga en kropp av.", "Body > Add",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            AddBody(MotionBody.FromMotion(motion));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException
                                       or InvalidDataException or InvalidOperationException or KeyNotFoundException
                                       or FormatException or ArgumentException)
        {
            MessageBox.Show(this, $"Kroppen kunde inte läsas in från {name}:\n{ex.Message}",
                            "Body > Add", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// Lägger kroppen i skålen som editorns testfönster gör, med TestScene.AddBodyAsComposite: med den lägsta
    /// leden vid skålens botten, i en omslutande Verlet, åt sidan om det redan står en kropp där. Simuleringen
    /// byggs om, med kollisionerna och dragningen mot rörelsen, och kameran zoomar in på den nya kroppen.
    /// </summary>
    private void AddBody(MotionBody motionBody)
    {
        var joints = TestScene.AddBodyAsComposite(_scene, motionBody, _bowl);
        var body = new Body(joints, motionBody.Motion);
        _bodies.Add(body);
        _notStarted.Add(body);
        Rebuild();
        FrameBody(JointsOf(body));
    }

    /// <summary>
    /// Body > Iterate (F6): startar simuleringen, som Test > Iterate i editorn. Kroppar som inte har startats
    /// lyfts in i skålen, och kameran riktas mot skålens botten, där kroppen står, så att den senast tillagda
    /// kroppen tar upp halva fönstrets höjd. Går simuleringen redan händer ingenting.
    /// </summary>
    private void IterateBodyMenuItem_Click(object? sender, EventArgs e)
    {
        if (_timer.Enabled) return;
        foreach (var body in _notStarted) TestScene.LiftIntoBowl(JointsOf(body), _bowl.Position, _bowl.Radius);
        _notStarted.Clear();
        if (_bodies.Count > 0)
        {
            TestScene.FrameBowlBottom(simulationView.Camera, _bowl.Position, _bowl.Radius, TestScene.Height(JointsOf(_bodies[^1])),
                                      BodyShareOfHeightWhenRunning, FieldOfViewDegrees);
        }
        _clock.Restart();
        _timer.Start();
        simulationView.Invalidate();
    }

    /// <summary>Ett steg i simuleringen, som i VerletSimulations fönster: lika långt som tiden sedan förra steget, högst 1/30 s.</summary>
    private void OnTick(object? sender, EventArgs e)
    {
        float dt = (float)_clock.Elapsed.TotalSeconds;
        _clock.Restart();
        // Begränsa steget så att simuleringen inte exploderar efter t.ex. fönsterflytt eller minimering.
        dt = Math.Min(dt, 1f / 30f);
        if (WindowState != FormWindowState.Minimized) _simulation.Step(dt);
        simulationView.Invalidate();
    }

    /// <summary>
    /// Bygger simuleringen ur scenen, som editorns testfönster: SceneBuilder, kollisionerna i TestCollisions och en
    /// MotionDrive för varje kropp. Verlets som redan fanns behåller sina positioner och hastigheter, och tiden
    /// behålls, så att kroppar som redan rör sig fortsätter. De omslutande Verlets ritas som ringar.
    /// </summary>
    private void Rebuild()
    {
        var old = _simulation;
        var built = SceneBuilder.Build(_scene);
        var simulation = new Simulation();
        simulation.Verlets.AddRange(built.Verlets);
        simulation.Constraints.AddRange(built.Constraints);
        // Scenens Verlets läggs bara till sist, så de som fanns har samma plats i listan.
        for (int i = 0; i < Math.Min(old.Verlets.Count, simulation.Verlets.Count); i++)
        {
            simulation.Verlets[i].Position = old.Verlets[i].Position;
            simulation.Verlets[i].PreviousPosition = old.Verlets[i].PreviousPosition;
            simulation.Verlets[i].Velocity = old.Verlets[i].Velocity;
        }
        simulation.SetTime(old.Time);
        simulation.LastSubStep = old.LastSubStep;

        // Kollisioner i två steg, mellan sammansatta Verlets och mellan vanliga; se TestCollisions.
        if (!TestCollisions.Install(simulation, _scene) && _bodies.Count > 0)
            MessageBox.Show(this, "Simuleringen körs utan kollisioner, eftersom de inte gick att lägga till.",
                            "Body", MessageBoxButtons.OK, MessageBoxIcon.Information);
        foreach (var body in _bodies)
            TestScene.DriveTowardsMotion(simulation, _scene, body.Joints, body.Motion, MotionDrive.DefaultStrength);

        _simulation = simulation;
        simulationView.Containers = built.Containers;
        simulationView.Rings = _scene.Verlets
            .Select((v, i) => (v, i))
            .Where(x => x.v.Enclosing)
            .Select(x => simulation.Verlets[x.i])
            .ToHashSet();
        simulationView.Simulation = simulation;
        simulationView.Invalidate();
    }

    /// <summary>Simuleringens Verlets för kroppens leder.</summary>
    private List<Verlet> JointsOf(Body body) =>
        body.Joints.Values.Select(id => TestScene.Find(_simulation, _scene, id)).OfType<Verlet>().ToList();

    /// <summary>
    /// Riktar kameran mot kroppen, i samma sidvy som startvyn, med kroppens mitt mitt i bilden och så nära att
    /// kroppen fyller <see cref="BodyShareOfView"/> av fönstrets höjd eller bredd, det som tar slut först.
    /// </summary>
    private void FrameBody(List<Verlet> body)
    {
        if (body.Count == 0) return;
        var camera = simulationView.Camera;
        camera.Yaw = -MathF.PI / 2f;
        camera.Pitch = 0f;
        camera.FieldOfView = FieldOfViewDegrees * MathF.PI / 180f;
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var v in body)
        {
            var r = new Vector3(v.Radius);
            min = Vector3.Min(min, v.Position - r);
            max = Vector3.Max(max, v.Position + r);
        }
        camera.Target = (min + max) / 2f;
        // I sidvyn är z bredden och y höjden. Det synliga på avståndet d är 2·d·tan(synfält/2) högt.
        float aspect = simulationView.ClientSize.Height > 0
            ? (float)simulationView.ClientSize.Width / simulationView.ClientSize.Height : 16f / 9f;
        float height = MathF.Max(max.Y - min.Y, (max.Z - min.Z) / aspect);
        float distance = MathF.Max(height, 0.01f) / BodyShareOfView / 2f / MathF.Tan(camera.FieldOfView / 2f);
        camera.MinDistance = MathF.Min(camera.MinDistance, distance * 0.1f);
        camera.MaxDistance = MathF.Max(camera.MaxDistance, distance * 20f);
        camera.Distance = distance;
        simulationView.Invalidate();
    }

    /// <summary>Mappen MotionData, som letas efter uppåt från programmets mapp, som i VerletEditor. Null om den inte finns.</summary>
    private static string? FindMotionDataFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "MotionData");
            if (Directory.Exists(candidate)) return candidate;
        }
        return null;
    }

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

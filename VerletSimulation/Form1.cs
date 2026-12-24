using System.Diagnostics;
using System.Numerics;

namespace VerletSimulation;

/// <summary>
/// Huvudfönstret: en skål som i testfönstret i VerletEditor, med samma storlek och utseende, och kropparna som
/// Body > Add lägger i den. Skålen och kropparna är en scen, som simuleringen byggs ur med SceneBuilder, och
/// kropparna byggs, dras mot sin rörelse och kolliderar som i editorn, med samma kod ur VerletCore.
/// Body > Iterate startar simuleringen, som Test > Iterate i editorn. Simulation > Balls visar bollarna i stället.
/// </summary>
public partial class Form1 : Form
{
    /// <summary>
    /// Synfältet i grader, som i VerletEditors testfönster: så litet att bilden nästan blir en parallellprojektion,
    /// utan perspektivets böjda ringar.
    /// </summary>
    private const float FieldOfViewDegrees = 0.2f;

    /// <summary>
    /// Hur stor del av fönstrets höjd och bredd kroppen högst fyller när den har lagts till: så liten att hela kroppen syns med
    /// skålen runt omkring och plats för fler bredvid.
    /// </summary>
    private const float BodyShareOfView = 0.4f;

    // Scenen med skålen och kropparna. Simuleringen byggs om ur den när en kropp läggs till.
    private Scene _scene = new();
    private SceneVerlet _bowl;
    private readonly List<Body> _bodies = [];

    // Kroppar som inte har lyfts in i skålen än; det görs när simuleringen startar, se TestScene.LiftIntoBowl.
    private readonly HashSet<Body> _notStarted = [];

    private Simulation _simulation = new();

    // Simuleringen stegas med samma timer och samma längsta steg som i SceneSimulation.
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly Stopwatch _clock = new();

    // Statusraden, som i editorn: antal, musens position, bilder per sekund och zoom.
    private readonly ViewStatusBar _statusBar;

    /// <param name="scenePath">En scenfil att visa och simulera från start, eller null för skålen med kroppar.</param>
    public Form1(string? scenePath = null)
    {
        InitializeComponent();
        _statusBar = new ViewStatusBar(statusStrip, () => _balls is { Visible: true } ? _balls.Running : _timer.Enabled);
        _statusBar.Follow(simulationView, simulationView.WorldAt);
        _statusBar.ZoomChosen += zoom => ShownView.Camera.Zoom = zoom;
        simulationView.Camera.Changed += UpdateZoom;

        // Skålen är tung, så att ingenting flyttar den, och lika stor som den som editorns Import Motion lägger till.
        _bowl = new SceneVerlet
        {
            Id = _scene.NextId(),
            Position = TestScene.BowlCenter,
            Radius = TestScene.BowlRadius,
            Pinned = true
        };
        _scene.Verlets.Add(_bowl);
        // Kroppens ben, constraints för fast avstånd, som cylindrar mellan lederna, som i editorns 3D-vy.
        simulationView.ShowConstraints = true;
        // Shift + drag flyttar en kropp, som i editorns testfönster; vilken väljs när draget börjar.
        simulationView.MouseDown += (_, _) => _dragged = null;
        simulationView.ShiftDragged += OnShiftDragged;
        // Ett klick i skålen lägger till en kropp till.
        simulationView.RayClicked += OnRayClicked;
        Rebuild();
        SetStartView(simulationView.Camera, TestScene.BowlCenter, TestScene.BowlRadius);
        UpdateStatus();

        _timer.Tick += OnTick;
        FormClosed += (_, _) => _timer.Dispose();
        if (scenePath != null) Shown += (_, _) => ShowBalls(scenePath);
    }

    // ---- Simulation-menyn ----

    // Bollarna eller en scenfil, i stället för kropparna. Skapas första gången de visas.
    private SceneSimulation? _balls;

    // Om kropparna gick när bollarna visades, så att de går vidare när de visas igen.
    private bool _bodiesWereRunning;

    private void BallsMenuItem_Click(object? sender, EventArgs e) => ShowBalls(null);

    private void BodiesMenuItem_Click(object? sender, EventArgs e) => ShowBodies();

    /// <summary>
    /// Simulation > Balls: visar <see cref="SceneSimulation"/> i stället för kropparna, som står still så länge. Första
    /// gången laddas <paramref name="scenePath"/>, eller standardscenen med 100 bollar; sedan går den vidare där den var.
    /// </summary>
    private void ShowBalls(string? scenePath)
    {
        if (_balls is { Visible: true }) return;
        _bodiesWereRunning = _timer.Enabled;
        _timer.Stop();
        _dragged = null;
        bool first = _balls == null;
        if (_balls == null)
        {
            _balls = new SceneSimulation();
            _balls.SceneLoaded += (_, _) => UpdateTitle();
            _balls.SceneLoaded += (_, _) => UpdateStatus();
            _balls.View.Camera.Changed += UpdateZoom;
            _balls.View.Show3D = simulationView.Show3D;
            Controls.Add(_balls);
            // Dockas först när den har skalats efter skärmens DPI, som annars gör den större än fönstret.
            _balls.PerformAutoScale();
            _balls.Dock = DockStyle.Fill;
            _balls.BringToFront(); // sist i dockningen, så att den fyller ytan under menyraden
        }
        _balls.Visible = true;
        simulationView.Visible = false;
        if (first) _balls.Start(scenePath);
        else _balls.Running = true;
        UpdateSimulationMenu();
    }

    /// <summary>Simulation > Bodies: visar kropparna igen, och bollarna står still. Gick kropparna förut går de vidare.</summary>
    private void ShowBodies()
    {
        if (_balls is not { Visible: true }) return;
        _balls.Running = false;
        simulationView.Visible = true;
        _balls.Visible = false;
        if (_bodiesWereRunning)
        {
            _clock.Restart();
            _timer.Start();
        }
        UpdateSimulationMenu();
    }

    private void UpdateSimulationMenu()
    {
        bool balls = _balls is { Visible: true };
        ballsMenuItem.Checked = balls;
        bodiesMenuItem.Checked = !balls;
        saveMenuItem.Enabled = !balls; // File > Save sparar bara kropparna
        UpdateTitle();
        _statusBar.Follow(ShownView, ShownView.WorldAt);
        UpdateStatus();
    }

    // ---- View-menyn ----

    private void View2DMenuItem_Click(object? sender, EventArgs e) => Show3D(false);

    private void View3DMenuItem_Click(object? sender, EventArgs e) => Show3D(true);

    /// <summary>View > 2D och 3D: hur både kropparna och bollarna ritas. Zoomen och simuleringen påverkas inte.</summary>
    private void Show3D(bool show)
    {
        simulationView.Show3D = show;
        if (_balls != null) _balls.View.Show3D = show;
        view2DMenuItem.Checked = !show;
        view3DMenuItem.Checked = show;
    }

    // ---- Statusraden ----

    /// <summary>Vyn som visas: kropparnas eller bollarnas.</summary>
    private SimulationView ShownView => _balls is { Visible: true } ? _balls.View : simulationView;

    /// <summary>Visar den visade vyns zoom, och punkten i scenen som musen nu är över.</summary>
    private void UpdateZoom()
    {
        _statusBar.ShowZoom(ShownView.Camera.Zoom);
        _statusBar.UpdateMousePosition();
    }

    /// <summary>Visar antalet Verlets och constraints och, för kropparna, vad man kan göra härnäst.</summary>
    private void UpdateStatus()
    {
        if (_balls is { Visible: true }) _statusBar.ShowText(_balls.Scene, "");
        else _statusBar.ShowText(_scene, _bodies.Count == 0 ? "Klicka i skålen för att lägga till en kropp."
                                       : _timer.Enabled ? "Simuleringen går. Klicka i skålen för att lägga till fler kroppar."
                                       : "Body > Iterate (F6) startar simuleringen.");
        UpdateZoom();
    }

    private void UpdateTitle() =>
        Text = _balls is { Visible: true } ? $"VerletSimulation - {_balls.SceneName}"
             : _path != null ? $"VerletSimulation - {Path.GetFileName(_path)}" : "VerletSimulation";

    /// <summary>C och V visar constraints och vinklar bland bollarna, se <see cref="SceneSimulation.HandleKey"/>.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        _balls is { Visible: true } && _balls.HandleKey(keyData) || base.ProcessCmdKey(ref msg, keyData);

    // ---- File-menyn ----

    /// <summary>
    /// File > New: tar bort alla kroppar, så att bara skålen är kvar. Simuleringen stoppas och börjar om från
    /// tiden 0 med samma inställningar, kameran visar startvyn med hela skålen, och nästa Save föreslår ingen fil.
    /// </summary>
    private void NewMenuItem_Click(object? sender, EventArgs e)
    {
        ShowBodies();
        _timer.Stop();
        _dragged = null;
        _bodies.Clear();
        _notStarted.Clear();
        simulationView.Facing.Clear();
        _scene.Verlets.RemoveAll(v => v != _bowl);
        _scene.Constraints.Clear();
        // En tom simulering, så att Rebuild inte för över något från den gamla, med samma inställningar.
        _simulation = new Simulation
        {
            Gravity = _simulation.Gravity,
            SubSteps = _simulation.SubSteps,
            SolverIterations = _simulation.SolverIterations
        };
        Rebuild();
        SetStartView(simulationView.Camera, _bowl.Position, _bowl.Radius);
        _path = null;
        UpdateTitle();
        UpdateStatus();
        simulationView.Invalidate();
    }

    // Filen som senast sparades eller öppnades, som Save och Open föreslår nästa gång.
    private string? _path;

    /// <summary>
    /// File > Save: sparar skålen och alla kroppar i en JSON-fil som väljs i en fildialog, med allt som behövs för
    /// att File > Open ska återskapa exakt samma scen; se <see cref="SaveState"/>.
    /// </summary>
    private void SaveMenuItem_Click(object? sender, EventArgs e)
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Spara scen",
            Filter = "JSON-filer (*.json)|*.json|Alla filer (*.*)|*.*",
            DefaultExt = "json",
            InitialDirectory = Path.GetDirectoryName(_path) ?? DataFolder.Find(DataFolder.Scenes) ?? "",
            FileName = Path.GetFileName(_path) ?? "",
            RestoreDirectory = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            SavedSceneFile.Save(dialog.FileName, SaveState());
            _path = dialog.FileName;
            UpdateTitle();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            MessageBox.Show(this, $"Scenen kunde inte sparas i {Path.GetFileName(dialog.FileName)}:\n{ex.Message}",
                            "File > Save", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// File > Open: läser en fil som File > Save har sparat och återskapar exakt samma scen, se
    /// <see cref="Restore"/>. Kropparna som finns tas bort först. Går filen inte att läsa ändras ingenting.
    /// </summary>
    private void OpenMenuItem_Click(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Öppna scen",
            Filter = "JSON-filer (*.json)|*.json|Alla filer (*.*)|*.*",
            InitialDirectory = DataFolder.Find(DataFolder.Scenes) ?? "",
            RestoreDirectory = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        string name = Path.GetFileName(dialog.FileName);
        SavedScene saved;
        Scene scene;
        try
        {
            saved = SavedSceneFile.Load(dialog.FileName);
            scene = Scene.FromJson(saved.Scene!.ToJsonString());
            if (scene.Find(saved.Bowl) == null) throw new InvalidDataException("Skålen finns inte i scenen.");
            foreach (var body in saved.Bodies)
            {
                if (body.Motion == null || scene.Find(body.Ring) == null || !body.Joints.ContainsKey(SceneMotion.RootName)
                    || body.Joints.Values.Any(id => scene.Find(id) == null))
                    throw new InvalidDataException("En kropp stämmer inte med scenen.");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException
                                       or InvalidDataException or NotSupportedException)
        {
            MessageBox.Show(this, $"Scenen kunde inte läsas in från {name}:\n{ex.Message}",
                            "File > Open", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        ShowBodies();
        Restore(saved, scene);
        _kind = null; // ett klick lägger till en likadan som den sista i filen
        _path = dialog.FileName;
        UpdateTitle();
    }

    /// <summary>
    /// Allt som File > Save sparar: scenen med skålen och kropparna; för varje kropp lederna, den omslutande
    /// Verleten, rörelsen och om den har startats, och som upplysning rotens position, riktningen, bildrutan och
    /// varvet; simuleringens tid, inställningar och varje Verlets position, förra position, hastighet och tyngd;
    /// om simuleringen gick; och kameran.
    /// </summary>
    private SavedScene SaveState()
    {
        static float[] A(Vector3 v) => [v.X, v.Y, v.Z];
        var drives = _simulation.Constraints.OfType<MotionConstraint>().ToList();
        var saved = new SavedScene
        {
            Format = SavedSceneFile.FormatName,
            Scene = System.Text.Json.Nodes.JsonNode.Parse(_scene.ToJson()),
            Bowl = _bowl.Id,
            Time = _simulation.Time,
            LastSubStep = _simulation.LastSubStep,
            Gravity = A(_simulation.Gravity),
            SubSteps = _simulation.SubSteps,
            SolverIterations = _simulation.SolverIterations,
            Running = _timer.Enabled,
            Verlets = [.. _simulation.Verlets.Select(v => new SavedVerlet
            {
                Position = A(v.Position),
                PreviousPosition = A(v.PreviousPosition),
                Velocity = A(v.Velocity),
                Pinned = v.IsPinned
            })],
            Camera = new SavedCamera
            {
                Target = A(simulationView.Camera.Target),
                Yaw = simulationView.Camera.Yaw * 180 / Math.PI,
                Pitch = simulationView.Camera.Pitch * 180 / Math.PI,
                Distance = simulationView.Camera.Distance,
                MinDistance = simulationView.Camera.MinDistance,
                MaxDistance = simulationView.Camera.MaxDistance,
                FieldOfViewDegrees = simulationView.Camera.FieldOfView * 180 / Math.PI
            }
        };
        for (int i = 0; i < _bodies.Count; i++)
        {
            var body = _bodies[i];
            var root = TestScene.Find(_simulation, _scene, body.Joints[SceneMotion.RootName]);
            // Kroppens dragning mot rörelsen är den vars rot är kroppens rot.
            var drive = drives.FirstOrDefault(d => d.Body.First().Verlet == root);
            saved.Bodies.Add(new SavedBody
            {
                Source = body.Source,
                Joints = new(body.Joints),
                Ring = body.Ring,
                Started = !_notStarted.Contains(body),
                Position = A(root?.Position ?? Vector3.Zero),
                HeadingDegrees = Heading(body),
                Frame = (drive?.FrameIndex ?? 0) + 1,
                Loop = (drive?.Loop ?? 0) + 1,
                Motion = body.Motion
            });
        }
        return saved;
    }

    /// <summary>
    /// Riktningen kroppen är vänd åt, i grader från z-axeln mot x-axeln, som i editorns sparade testfönster:
    /// vinkelrätt mot linjen från höger till vänster höft, i vågplanet.
    /// </summary>
    private double Heading(Body body)
    {
        Vector3? Of(string name) => body.Joints.TryGetValue(name, out int id) ? TestScene.Find(_simulation, _scene, id)?.Position : null;
        if (Of("lhipjoint") is not { } left || Of("rhipjoint") is not { } right) return 0;
        var across = left - right;
        var forward = Vector3.Cross(new Vector3(across.X, 0f, across.Z), Vector3.UnitY);
        return forward.LengthSquared() > 1e-12f ? Math.Atan2(forward.X, forward.Z) * 180 / Math.PI : 0;
    }

    /// <summary>
    /// Återskapar scenen i <paramref name="saved"/>: simuleringen stoppas och kropparna som finns tas bort, scenen
    /// med skålen och kropparna byggs om, och varje Verlet ställs där den var, lika snabb, med samma tid, så att
    /// varje kropp står i samma bildruta och samma varv som när filen sparades. Kroppar som inte hade startats lyfts
    /// in i skålen när Body > Iterate startar. Kameran riktas med FrameAllBodies, och simuleringen startar om den gick.
    /// </summary>
    private void Restore(SavedScene saved, Scene scene)
    {
        static Vector3 V(float[] a) => a is { Length: >= 3 } ? new(a[0], a[1], a[2]) : Vector3.Zero;
        _timer.Stop();
        _dragged = null;
        _bodies.Clear();
        _notStarted.Clear();
        simulationView.Facing.Clear();
        _scene = scene;
        _bowl = scene.Find(saved.Bowl)!;
        foreach (var s in saved.Bodies)
        {
            var body = new Body(new(s.Joints), s.Ring, s.Motion!, s.Source);
            _bodies.Add(body);
            if (!s.Started) _notStarted.Add(body);
        }

        // En tom simulering, så att Rebuild inte för över något från den gamla, med de sparade inställningarna.
        _simulation = new Simulation { Gravity = V(saved.Gravity) };
        if (saved.SubSteps > 0) _simulation.SubSteps = saved.SubSteps;
        if (saved.SolverIterations > 0) _simulation.SolverIterations = saved.SolverIterations;
        Rebuild();
        _simulation.SetTime(saved.Time);
        _simulation.LastSubStep = saved.LastSubStep;
        if (saved.Verlets.Count == _simulation.Verlets.Count)
        {
            for (int i = 0; i < saved.Verlets.Count; i++)
            {
                var (v, s) = (_simulation.Verlets[i], saved.Verlets[i]);
                v.Position = V(s.Position);
                v.PreviousPosition = V(s.PreviousPosition);
                v.Velocity = V(s.Velocity);
                v.IsPinned = s.Pinned;
            }
        }

        // Kameran ställs inte som den sparades, utan så att skålen är mitt i bilden och alla kroppar syns.
        FrameAllBodies();

        if (saved.Running)
        {
            _clock.Restart();
            _timer.Start();
        }
        UpdateStatus();
        simulationView.Invalidate();
    }

    /// <summary>File > Exit stänger fönstret och därmed programmet.</summary>
    private void ExitMenuItem_Click(object? sender, EventArgs e) => Close();

    // ---- Body-menyn ----

    /// <summary>
    /// Body > Add: väljer en scenfil, som Human.json, med <see cref="ChooseBody"/> och lägger kroppen ur rörelsen i den i
    /// skålen med <see cref="AddBody"/>. Klick i skålen lägger sedan till fler likadana.
    /// </summary>
    private void AddBodyMenuItem_Click(object? sender, EventArgs e) => TryAdd(() =>
    {
        if (ChooseBody("Lägg till kropp") is not { } kind) return;
        AddBody(kind.Body, kind.Source);
        _kind = kind;
    });

    /// <summary>Kroppen ur rörelsen i en scenfil som väljs i en fildialog, som startar i VerletData med Human.json ifylld, eller null.</summary>
    private (MotionBody Body, string Source)? ChooseBody(string title)
    {
        string folder = DataFolder.Find(DataFolder.Scenes) ?? "";
        using var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = "JSON-filer (*.json)|*.json|Alla filer (*.*)|*.*",
            InitialDirectory = folder,
            FileName = File.Exists(Path.Combine(folder, "Human.json")) ? "Human.json" : "",
            RestoreDirectory = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return null;
        string name = Path.GetFileName(dialog.FileName);
        if (MotionBody.ReadFrom(dialog.FileName) is { } body) return (body, name);
        MessageBox.Show(this, $"{name} har ingen rörelse att bygga en kropp av.", "Body > Add",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
        return null;
    }

    /// <summary>Kör <paramref name="add"/> och visar varför om kroppen inte går att läsa eller lägga till.</summary>
    private void TryAdd(Action add)
    {
        try
        {
            add();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException
                                       or InvalidDataException or InvalidOperationException or KeyNotFoundException
                                       or FormatException or ArgumentException)
        {
            MessageBox.Show(this, $"Kroppen kunde inte läggas till:\n{ex.Message}",
                            "Body > Add", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// Lägger kroppen i skålen som editorns testfönster gör, med TestScene.AddBodyAsComposite: med den lägsta
    /// leden vid skålens botten, i en omslutande Verlet, åt sidan om det redan står en kropp där. Simuleringen
    /// byggs om, med kollisionerna och dragningen mot rörelsen. Med <paramref name="center"/> läggs den omslutande Verletens
    /// mitt där i stället. Kameran står still, så att den valda zoomen är kvar, om hela den nya kroppen syns. Går simuleringen börjar kroppen gå direkt.
    /// </summary>
    private void AddBody(MotionBody motionBody, string source, Vector3? center = null)
    {
        ShowBodies();
        var joints = TestScene.AddBodyAsComposite(_scene, motionBody, _bowl);
        // Lederna pekar på sin omslutande Verlet med Parent.
        int ring = _scene.Find(joints[SceneMotion.RootName])!.Parent!.Value;
        // Finns det redan kroppar ställs den vid skålens botten där det är ledigt, så att den alltid hamnar inuti skålen.
        if (center == null && _bodies.Count > 0)
        {
            float radius = _scene.Find(ring)!.Radius;
            center = FreeSpot(_bowl.Position - Vector3.UnitY * (_bowl.Radius - radius), radius);
        }
        if (center is { } at)
        {
            var move = at - _scene.Find(ring)!.Position;
            foreach (int id in joints.Values.Append(ring)) _scene.Find(id)!.Position += move;
        }
        var body = new Body(joints, ring, motionBody.Motion, source);
        _bodies.Add(body);
        _notStarted.Add(body);
        Rebuild();
        if (_timer.Enabled)
        {
            TestScene.LiftIntoBowl(JointsOf(body), _bowl.Position, _bowl.Radius);
            _notStarted.Remove(body);
        }
        if (!IsInView(JointsOf(body))) FrameBody(JointsOf(body));
        UpdateStatus();
    }

    // Kroppen som ett klick i skålen lägger till, och filen den kom från: den som senast valdes, med Body > Add eller vid ett klick.
    private (MotionBody Body, string Source)? _kind;

    /// <summary>
    /// Ett klick i skålen, utan drag, lägger till en kropp där muspekaren är, eller på den närmaste lediga platsen. Det
    /// är en likadan som den som senast valdes med Body > Add, annars som den sista i skålen. Har ingen valts frågar det
    /// första klicket efter filen, och de följande lägger till likadana.
    /// </summary>
    private async void OnRayClicked(Vector3 origin, Vector3 direction)
    {
        if (_asking || (ModifierKeys & (Keys.Shift | Keys.Control | Keys.Alt)) != 0) return;
        if (PointInBowl(origin, direction) is not { } point) return;
        if (_kind == null && _bodies.Count == 0)
        {
            // Fildialogen öppnas över skålen. Vid ett dubbelklick skulle det andra klicket hamna i dess lista och välja en
            // annan fil än Human.json, så den öppnas först när ett sådant klick har hunnit komma.
            _asking = true;
            await Task.Delay(SystemInformation.DoubleClickTime);
            if (IsDisposed) return;
        }
        try { AddClicked(point); }
        finally { _asking = false; }
    }

    // Medan det första klicket väntar på fildialogen, så att ett klick till inte öppnar en dialog till.
    private bool _asking;

    private void AddClicked(Vector3 point) => TryAdd(() =>
    {
        if (_kind == null && _bodies.Count > 0)
            _kind = (MotionBody.FromMotion(_bodies[^1].Motion) with { Look = new BodyLook(_scene, _bodies[^1].Joints) }, _bodies[^1].Source);
        _kind ??= ChooseBody("Välj kroppen som varje klick i skålen lägger till");
        if (_kind is not { } kind) return;
        float radius = SceneRoot.Enclosing(kind.Body.Joints.Select(j => (j.position, kind.Body.RadiusOf(j.name)))).radius;
        if (FreeSpot(point, radius) is { } center) AddBody(kind.Body, kind.Source, center);
    });

    /// <summary>
    /// Punkten i skålen som ett klick pekar på, eller null utanför den. Från sidan ligger den i det lodräta plan genom
    /// skålens mitt som är vänt mot kameran, och snett uppifrån på skålens insida, där strålen går ut ur den.
    /// </summary>
    private Vector3? PointInBowl(Vector3 origin, Vector3 direction)
    {
        var toCenter = _bowl.Position - origin;
        float along = Vector3.Dot(toCenter, direction), inside = _bowl.Radius * _bowl.Radius - (toCenter - direction * along).LengthSquared();
        if (inside < 0f || along <= 0f) return null;
        if (direction.Y < -0.5f) return origin + direction * (along + MathF.Sqrt(inside));
        var normal = new Vector3(direction.X, 0f, direction.Z);
        if (normal.LengthSquared() < 1e-6f) return null;
        return origin + direction * (Vector3.Dot(toCenter, normal) / Vector3.Dot(direction, normal));
    }

    /// <summary>
    /// Den lediga plats närmast <paramref name="wanted"/>, åt sidan och i höjdled på skärmen, där en omslutande Verlet med
    /// radien <paramref name="radius"/> ligger helt i skålen och inte överlappar någon annan kropp där den är nu. Null om
    /// det inte finns någon.
    /// </summary>
    private Vector3? FreeSpot(Vector3 wanted, float radius)
    {
        float reach = _bowl.Radius - radius;
        if (reach <= 0f) return null;
        var fromCenter = wanted - _bowl.Position;
        if (fromCenter.Length() > reach) wanted = _bowl.Position + fromCenter * (reach / fromCenter.Length());
        var rings = _bodies.Select(b => TestScene.Find(_simulation, _scene, b.Ring)).OfType<Verlet>().ToList();
        const int steps = 60;
        float step = radius / 4f;
        var right = simulationView.Camera.Right;
        var spots = from i in Enumerable.Range(-steps, 2 * steps + 1)
                    from j in Enumerable.Range(-steps, 2 * steps + 1)
                    orderby i * i + j * j
                    select wanted + right * (i * step) + Vector3.UnitY * (j * step);
        foreach (var spot in spots)
            if (Vector3.Distance(spot, _bowl.Position) <= reach + 1e-3f
                && rings.All(r => Vector3.Distance(r.Position, spot) >= r.Radius + radius + TestScene.BodyGap)) return spot;
        return null;
    }

    /// <summary>
    /// Body > Iterate (F6): startar simuleringen, som Test > Iterate i editorn. Kroppar som inte har startats
    /// lyfts in i skålen. Syns inte skålens botten, där kroppen landar, riktas kameran dit, med den senast tillagda
    /// kroppen lika stor som när den lades till. Går simuleringen redan händer ingenting.
    /// </summary>
    private void IterateBodyMenuItem_Click(object? sender, EventArgs e)
    {
        ShowBodies();
        if (_timer.Enabled) return;
        foreach (var body in _notStarted) TestScene.LiftIntoBowl(JointsOf(body), _bowl.Position, _bowl.Radius);
        _notStarted.Clear();
        if (_bodies.Count > 0)
        {
            // Kameran flyttas bara om platsen där kroppen landar inte syns, så att den valda zoomen annars är kvar.
            float height = TestScene.Height(JointsOf(_bodies[^1]));
            var bottom = _bowl.Position - Vector3.UnitY * _bowl.Radius;
            var view = new RectangleF(PointF.Empty, simulationView.ClientSize);
            if (!view.Contains(simulationView.Camera.Project(bottom, view.Size)) || !view.Contains(simulationView.Camera.Project(bottom + Vector3.UnitY * height, view.Size)))
                TestScene.FrameBowlBottom(simulationView.Camera, _bowl.Position, _bowl.Radius, height, BodyShareOfView, FieldOfViewDegrees);
        }
        _clock.Restart();
        _timer.Start();
        UpdateStatus();
        simulationView.Invalidate();
    }

    /// <summary>Ett steg i simuleringen, som i SceneSimulation: lika långt som tiden sedan förra steget, högst 1/30 s.</summary>
    private void OnTick(object? sender, EventArgs e)
    {
        float dt = (float)_clock.Elapsed.TotalSeconds;
        _clock.Restart();
        // Begränsa steget så att simuleringen inte exploderar efter t.ex. fönsterflytt eller minimering.
        dt = Math.Min(dt, 1f / 30f);
        if (WindowState != FormWindowState.Minimized)
        {
            var before = _bodies.Select(MiddleOf).ToList();
            _simulation.Step(dt);
            // Huvudet pekar dit kroppen verkligen rörde sig, som i editorn: en rörelse flyttar den utan att det blir en hastighet.
            if (dt > 0f)
                for (int i = 0; i < _bodies.Count; i++)
                    simulationView.Facing.Update(_bodies[i].Ring, (MiddleOf(_bodies[i]) - before[i]) / dt, dt);
        }
        simulationView.Invalidate();
    }

    /// <summary>Medelvärdet av kroppens leders positioner.</summary>
    private Vector3 MiddleOf(Body body)
    {
        var joints = JointsOf(body);
        return joints.Aggregate(Vector3.Zero, (sum, v) => sum + v.Position) / Math.Max(1, joints.Count);
    }

    /// <summary>
    /// Bygger simuleringen ur scenen, som editorns testfönster: SceneBuilder, kollisionerna i TestCollisions och en
    /// MotionConstraint för varje kropp. Verlets som redan fanns behåller sina positioner och hastigheter, och tiden
    /// behålls, så att kroppar som redan rör sig fortsätter. De omslutande Verlets ritas som tunt glas.
    /// </summary>
    private void Rebuild()
    {
        var old = _simulation;
        var built = SceneBuilder.Build(_scene);
        // Gravitationen, delstegen och constraint-varven behålls, som tiden.
        var simulation = new Simulation { Gravity = old.Gravity, SubSteps = old.SubSteps, SolverIterations = old.SolverIterations };
        simulation.Verlets.AddRange(built.Verlets);
        simulation.Constraints.AddRange(built.Constraints);
        // Scenens Verlets läggs bara till sist, så de som fanns har samma plats i listan.
        void KeepOld()
        {
            for (int i = 0; i < Math.Min(old.Verlets.Count, simulation.Verlets.Count); i++)
            {
                simulation.Verlets[i].Position = old.Verlets[i].Position;
                simulation.Verlets[i].PreviousPosition = old.Verlets[i].PreviousPosition;
                simulation.Verlets[i].Velocity = old.Verlets[i].Velocity;
            }
        }
        KeepOld();
        simulation.SetTime(old.Time);
        simulation.LastSubStep = old.LastSubStep;

        // Kollisioner i två steg, mellan sammansatta Verlets och mellan vanliga; se TestCollisions. Kropparna får stöta i varandra.
        if (!TestCollisions.Install(simulation, _scene, bodiesTouch: true) && _bodies.Count > 0)
            MessageBox.Show(this, "Simuleringen körs utan kollisioner, eftersom de inte gick att lägga till.",
                            "Body", MessageBoxButtons.OK, MessageBoxIcon.Information);
        foreach (var body in _bodies)
            TestScene.DriveTowardsMotion(simulation, _scene, body.Joints, body.Motion, MotionConstraint.DefaultStrength);
        KeepOld(); // en ny MotionConstraint kan ställa om lederna, och kroppar som redan går ska inte hoppa till

        _simulation = simulation;
        simulationView.Scene = _scene;
        simulationView.Bowl = _bowl;
        simulationView.Simulation = simulation;
        simulationView.Invalidate();
    }

    // Kroppen som flyttas med Shift + drag, vald när draget började; null mellan dragen.
    private Body? _dragged;

    /// <summary>
    /// Shift + drag med vänster musknapp flyttar en kropp, som i editorns testfönster: alla dess leder och dess
    /// omslutande Verlet, åt sidan och upp och ner på skärmen, se TestScene.DragInViewPlane. Kroppen är den vars
    /// omslutande Verlet muspekaren var över när draget började, annars den vars omslutande Verlet var närmast
    /// muspekaren. Det går både när simuleringen står still och när den går.
    /// </summary>
    private void OnShiftDragged((Vector3 Origin, Vector3 Direction) from, (Vector3 Origin, Vector3 Direction) to)
    {
        if (_bodies.Count == 0) return;
        _dragged ??= BodyAt(from);
        if (_dragged == null) return;
        var verlets = JointsOf(_dragged);
        if (TestScene.Find(_simulation, _scene, _dragged.Ring) is { } ring) verlets.Add(ring);
        TestScene.DragInViewPlane(simulationView.Camera, verlets, from, to);
    }

    /// <summary>
    /// Kroppen vars omslutande Verlet strålen träffar först, annars den vars omslutande Verlet har sin mitt närmast
    /// strålen. Null om det inte finns några kroppar.
    /// </summary>
    private Body? BodyAt((Vector3 Origin, Vector3 Direction) ray)
    {
        var rings = _bodies
            .Select(b => (body: b, ring: TestScene.Find(_simulation, _scene, b.Ring)))
            .Where(x => x.ring != null)
            .ToDictionary(x => x.ring!, x => x.body);
        if (rings.Count == 0) return null;
        if (Simulation.FirstHit(rings.Keys, ray.Origin, ray.Direction) is { } hit) return rings[hit];
        var direction = Vector3.Normalize(ray.Direction);
        float DistanceToRay(Verlet v)
        {
            var offset = v.Position - ray.Origin;
            return (offset - direction * Vector3.Dot(offset, direction)).Length();
        }
        return rings[rings.Keys.MinBy(DistanceToRay)!];
    }

    /// <summary>Hur stor del av fönstrets höjd eller bredd kropparna högst fyller efter File > Open.</summary>
    private const float BodiesShareOfView = 0.9f;

    /// <summary>
    /// Riktar kameran som efter File > Open: i sidvyn, med skålens mitt i sidled mitt i fönstret och kropparna mitt
    /// i höjdled, och så nära att alla kroppar, med sina omslutande Verlets, ryms i fönstret. Eftersom skålen står
    /// i mitten ryms kropparna på båda sidor om den: bredden räknas från skålens mitt till den kropp som är längst
    /// bort, åt vilket håll som helst. Utan kroppar blir det startvyn, med hela skålen.
    /// </summary>
    private void FrameAllBodies()
    {
        var verlets = _bodies.SelectMany(b =>
        {
            var list = JointsOf(b);
            if (TestScene.Find(_simulation, _scene, b.Ring) is { } ring) list.Add(ring);
            return list;
        }).ToList();
        var camera = simulationView.Camera;
        SetStartView(camera, _bowl.Position, _bowl.Radius); // zoomen 1 är hela skålen
        if (verlets.Count == 0) return;

        // I sidvyn är x bredden och y höjden.
        float minY = verlets.Min(v => v.Position.Y - v.Radius);
        float maxY = verlets.Max(v => v.Position.Y + v.Radius);
        float halfWidth = verlets.Max(v => MathF.Abs(v.Position.X - _bowl.Position.X) + v.Radius);
        camera.Target = new Vector3(_bowl.Position.X, (minY + maxY) / 2f, _bowl.Position.Z);
        float aspect = simulationView.ClientSize.Height > 0
            ? (float)simulationView.ClientSize.Width / simulationView.ClientSize.Height : 16f / 9f;
        float height = MathF.Max(maxY - minY, 2f * halfWidth / aspect);
        float distance = MathF.Max(height, 0.01f) / BodiesShareOfView / 2f / MathF.Tan(camera.FieldOfView / 2f);
        camera.Distance = distance;
        simulationView.Invalidate();
    }

    /// <summary>Om hela kroppen syns i vyn.</summary>
    private bool IsInView(List<Verlet> body)
    {
        var view = new RectangleF(PointF.Empty, simulationView.ClientSize);
        return body.All(v => view.Contains(simulationView.Camera.Project(v.Position, view.Size)));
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
        camera.Yaw = 0f;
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
        // I sidvyn är x bredden och y höjden. Det synliga på avståndet d är 2·d·tan(synfält/2) högt.
        float aspect = simulationView.ClientSize.Height > 0
            ? (float)simulationView.ClientSize.Width / simulationView.ClientSize.Height : 16f / 9f;
        float height = MathF.Max(max.Y - min.Y, (max.X - min.X) / aspect);
        float distance = MathF.Max(height, 0.01f) / BodyShareOfView / 2f / MathF.Tan(camera.FieldOfView / 2f);
        camera.Distance = distance;
        simulationView.Invalidate();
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
    /// Startvyn, som från sidan i VerletEditor: vågrätt längs z-axeln, med x åt höger, dit en kropp i 2D går,
    /// och y uppåt, riktad mot <paramref name="focus"/> så att en sfär med radien <paramref name="focusRadius"/> fyller höjden.
    /// </summary>
    private static void SetStartView(Camera camera, Vector3 focus, float focusRadius)
    {
        camera.Yaw = 0f;
        camera.Pitch = 0f;
        camera.FieldOfView = FieldOfViewDegrees * MathF.PI / 180f;
        camera.ShowWhole(focus, focusRadius * 1.15f / MathF.Tan(camera.FieldOfView / 2f)); // med lite marginal
    }
}

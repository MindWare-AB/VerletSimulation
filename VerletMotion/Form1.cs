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
    private Scene _scene = new();
    private SceneVerlet _bowl;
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
        // Shift + drag flyttar en kropp, som i editorns testfönster; vilken väljs när draget börjar.
        simulationView.MouseDown += (_, _) => _dragged = null;
        simulationView.ShiftDragged += OnShiftDragged;
        Rebuild();
        SetStartView(simulationView.Camera, TestScene.BowlCenter, TestScene.BowlRadius);

        _timer.Tick += OnTick;
        FormClosed += (_, _) => _timer.Dispose();
    }

    // ---- File-menyn ----

    /// <summary>
    /// File > New: tar bort alla kroppar, så att bara skålen är kvar. Simuleringen stoppas och börjar om från
    /// tiden 0 med samma inställningar, kameran visar startvyn med hela skålen, och nästa Save föreslår ingen fil.
    /// </summary>
    private void NewMenuItem_Click(object? sender, EventArgs e)
    {
        _timer.Stop();
        _dragged = null;
        _bodies.Clear();
        _notStarted.Clear();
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
        Text = "VerletMotion";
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
            InitialDirectory = Path.GetDirectoryName(_path) ?? FindMotionDataFolder() ?? "",
            FileName = Path.GetFileName(_path) ?? "",
            RestoreDirectory = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            SavedSceneFile.Save(dialog.FileName, SaveState());
            _path = dialog.FileName;
            Text = $"VerletMotion - {Path.GetFileName(_path)}";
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
            InitialDirectory = Path.GetDirectoryName(_path) ?? FindMotionDataFolder() ?? "",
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
        Restore(saved, scene);
        _path = dialog.FileName;
        Text = $"VerletMotion - {name}";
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
        var drives = _simulation.Constraints.OfType<MotionDrive>().ToList();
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
                Heavy = v.IsHeavy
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
                v.IsHeavy = s.Heavy;
            }
        }

        // Kameran ställs inte som den sparades, utan så att skålen är mitt i bilden och alla kroppar syns.
        FrameAllBodies();

        if (saved.Running)
        {
            _clock.Restart();
            _timer.Start();
        }
        simulationView.Invalidate();
    }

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
            AddBody(MotionBody.FromMotion(motion), name);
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
    private void AddBody(MotionBody motionBody, string source)
    {
        // Scenen får kropparnas nuvarande platser, så att den nya kroppen ställs bredvid där de står nu.
        for (int i = 0; i < Math.Min(_scene.Verlets.Count, _simulation.Verlets.Count); i++)
        {
            var s = _scene.Verlets[i];
            if (s.Heavy) continue;
            s.Position = _simulation.Verlets[i].Position;
            if (s.Enclosing) s.Radius = _simulation.Verlets[i].Radius;
        }
        // Allt sker i 2D: lederna ställs i planet x = 0 och vridningsgränserna, som kräver 3D, tas bort.
        motionBody = motionBody with
        {
            Joints = [.. motionBody.Joints.Select(j => (j.name, DepthLock.Flat(j.position), j.color))],
            Angles = [.. motionBody.Angles.Select(a => a with { Twist = null })]
        };
        var joints = TestScene.AddBodyAsComposite(_scene, motionBody, _bowl);
        // Lederna pekar på sin omslutande Verlet med Parent.
        int ring = _scene.Find(joints[SceneMotion.RootName])!.Parent!.Value;
        var body = new Body(joints, ring, motionBody.Motion, source);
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

    /// <summary>
    /// Body > Stop (F7): stoppar simuleringen, så att alla rörelser stannar där de är. Body > Iterate startar den
    /// igen, och kropparna fortsätter då som de var, i samma bildruta och lika snabba. Står den redan still händer
    /// ingenting.
    /// </summary>
    private void StopBodyMenuItem_Click(object? sender, EventArgs e)
    {
        _timer.Stop();
        simulationView.Invalidate();
    }

    /// <summary>Ett steg i simuleringen, som i VerletSimulations fönster: lika långt som tiden sedan förra steget, högst 1/30 s.</summary>
    private void OnTick(object? sender, EventArgs e)
    {
        float dt = (float)_clock.Elapsed.TotalSeconds;
        _clock.Restart();
        // Begränsa steget så att simuleringen inte exploderar efter t.ex. fönsterflytt eller minimering.
        dt = Math.Min(dt, 1f / 30f);
        if (WindowState != FormWindowState.Minimized)
        {
            _collisions?.ResetCounts();
            _simulation.Step(dt);
            FlattenAll();
            ShowCollisions();
        }
        simulationView.Invalidate();
    }

    /// <summary>
    /// Ställer alla Verlets i simuleringen i planet x = 0, sidvyns plan, med position, förra position och hastighet;
    /// se <see cref="DepthLock"/>. Görs efter varje steg, så att allt sker i 2D.
    /// </summary>
    private void FlattenAll()
    {
        foreach (var verlet in _simulation.Verlets.SelectMany(v => v.SelfAndDescendants())) DepthLock.Flatten(verlet);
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
        // Gravitationen, delstegen och constraint-varven behålls, som tiden.
        var simulation = new Simulation { Gravity = old.Gravity, SubSteps = old.SubSteps, SolverIterations = old.SolverIterations };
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
        // Den omslutande Verleten är bara en förkontroll: det är kropparnas leder som stöter i varandra.
        if (!TestCollisions.Install(simulation, _scene, enclosingAsSphere: false) && _bodies.Count > 0)
            MessageBox.Show(this, "Simuleringen körs utan kollisioner, eftersom de inte gick att lägga till.",
                            "Body", MessageBoxButtons.OK, MessageBoxIcon.Information);
        var collisions = simulation.Constraints.OfType<TestCollisions>().FirstOrDefault();
        foreach (var body in _bodies)
        {
            if (TestScene.DriveTowardsMotion(simulation, _scene, body.Joints, body.Motion, MotionDrive.DefaultStrength) is { } drive)
                drive.LockDepth = true;
            // Rötterna ger knuffriktningen när två leder i olika kroppar står nästan på samma plats.
            if (collisions != null && TestScene.Find(simulation, _scene, body.Ring) is { } ring
                && TestScene.Find(simulation, _scene, body.Joints[SceneMotion.RootName]) is { } root)
                collisions.SetRoot(ring, root);
        }

        // Allt sker i 2D, i sidvyns plan x = 0: låset ligger efter dragningen mot rörelsen, som ligger först, och
        // före kollisionerna, som ligger sist, så att kollisionerna räknas i planet i varje constraint-varv.
        var all = simulation.Verlets.SelectMany(v => v.SelfAndDescendants()).ToList();
        foreach (var verlet in all) DepthLock.Flatten(verlet);
        if (all.Count > 0)
        {
            int at = collisions != null ? simulation.Constraints.IndexOf(collisions) : simulation.Constraints.Count;
            simulation.Constraints.Insert(at, new DepthLock(all));
        }

        _simulation = simulation;
        _collisions = collisions;
        simulationView.Containers = built.Containers;
        simulationView.Rings = _scene.Verlets
            .Select((v, i) => (v, i))
            .Where(x => x.v.Enclosing)
            .Select(x => simulation.Verlets[x.i])
            .ToHashSet();
        // De omslutande Verlets som överlappar en annan, så att förkontrollen slår till, ritas röda.
        simulationView.RedRings = collisions?.OverlappingEnclosing ?? new HashSet<Verlet>();
        simulationView.Simulation = simulation;
        ShowCollisions();
        simulationView.Invalidate();
    }

    // Kollisionerna i simuleringen, för att visa hur många inre kollisioner varje steg hittar.
    private TestCollisions? _collisions;

    /// <summary>
    /// Visar i statusraden längst ner hur många gånger leder i olika kroppar hittades överlappa och knuffades isär
    /// i det senaste steget, i alla delsteg och constraint-varv, hur många olika ledpar det var, och hur många
    /// omslutande Verlets som överlappar, så att man ser att förkontrollen slår till och att kollisionerna hittas.
    /// </summary>
    private void ShowCollisions()
    {
        if (_collisions == null)
        {
            collisionStatusLabel.Text = "Inre kollisioner: inga kroppar";
            return;
        }
        collisionStatusLabel.Text =
            $"Inre kollisioner senaste steget: {_collisions.JointContacts} ({_collisions.JointContactPairs} olika ledpar)" +
            $"   ·   Ringar som överlappar: {_collisions.OverlappingEnclosing.Count}" +
            $"   ·   Tid: {_simulation.Time:F2} s";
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
        if (verlets.Count == 0)
        {
            SetStartView(camera, _bowl.Position, _bowl.Radius);
            simulationView.Invalidate();
            return;
        }

        // I sidvyn är z bredden och y höjden.
        float minY = verlets.Min(v => v.Position.Y - v.Radius);
        float maxY = verlets.Max(v => v.Position.Y + v.Radius);
        float halfWidth = verlets.Max(v => MathF.Abs(v.Position.Z - _bowl.Position.Z) + v.Radius);
        camera.Yaw = -MathF.PI / 2f;
        camera.Pitch = 0f;
        camera.FieldOfView = FieldOfViewDegrees * MathF.PI / 180f;
        camera.Target = new Vector3(_bowl.Position.X, (minY + maxY) / 2f, _bowl.Position.Z);
        float aspect = simulationView.ClientSize.Height > 0
            ? (float)simulationView.ClientSize.Width / simulationView.ClientSize.Height : 16f / 9f;
        float height = MathF.Max(maxY - minY, 2f * halfWidth / aspect);
        float distance = MathF.Max(height, 0.01f) / BodiesShareOfView / 2f / MathF.Tan(camera.FieldOfView / 2f);
        camera.MinDistance = MathF.Min(camera.MinDistance, distance * 0.1f);
        camera.MaxDistance = MathF.Max(camera.MaxDistance, distance * 20f);
        camera.Distance = distance;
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

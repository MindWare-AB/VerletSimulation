using System.Diagnostics;

namespace VerletSimulation;

/// <summary>
/// Fönstret i VerletSimulation: öppnar en scen från VerletEditor, ändrar den med egna skript (<see cref="SceneScript"/>), simulerar den som
/// Test > Iterate i editorn och sparar den igen. Byggs helt i kod, utan formulärdesignern.
/// </summary>
[System.ComponentModel.DesignerCategory("Code")]
public class SimulationForm : Form
{
    private readonly SimulationView _view = new() { Dock = DockStyle.Fill, ShowConstraints = true };
    private readonly HScrollBar _hScroll = new() { Dock = DockStyle.Bottom };
    private readonly VScrollBar _vScroll = new() { Dock = DockStyle.Left };
    private readonly StatusStrip _statusStrip = new();
    private readonly ViewStatusBar _statusBar;
    private readonly ToolStripMenuItem _save, _saveAs, _iterate, _reset, _center;
    private readonly ToolStripMenuItem _scripts = new("&Script");

    private Scene _scene = new();
    private Simulation _simulation = new();

    // Klotet runt scenen när den öppnades, som rullningslisterna går över, och om de just nu ställs efter vyn.
    private Vector3 _middle;
    private float _extent = 1f;
    private bool _updatingScroll;
    private const int ScrollResolution = 100_000;

    // Filen som scenen öppnades från eller senast sparades i, och om Save får skriva över den utan att fråga efter namn.
    private string? _path;
    private bool _canOverwrite;
    private bool _changed;

    // Vyn som varje fil lämnades med, se RememberView.
    private readonly SavedViews _views;

    // Scenen som den var när simuleringen startade, som Reset ställer tillbaka, eller null om den inte har gått.
    private string? _beforeIterate;

    // Hur scenen var vriden med Shift eller Alt när den visades, som Reset också ställer tillbaka.
    private SceneTurn.State _shownTurn = SceneTurn.State.None;

    // Skriptet som senast kördes på den öppna scenen, och som får klicken i vyn, eller null.
    private SceneScript? _active;

    // Om användaren har valt att simulera den öppna scenen utan skript, så att varningen inte kommer igen.
    private bool _withoutScript;

    // Om simuleringen har startat sedan scenen visades, så att skriptets Start bara körs från början och inte efter en paus.
    private bool _started;

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly Stopwatch _clock = new();
    private const float MaxStep = 1f / 30f; // sekunder, som i editorn

    /// <param name="path">Scenen som öppnas från start, eller null.</param>
    /// <param name="viewsFile">Var vyerna sparas, eller null för <see cref="SavedViews.DefaultFile"/>.</param>
    public SimulationForm(string? path = null, string? viewsFile = null)
    {
        _views = new SavedViews(viewsFile ?? SavedViews.DefaultFile);

        // Måtten gäller 100 % och skalas med skärmen.
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = LogicalToDeviceUnits(new Size(1150, 620));
        StartPosition = FormStartPosition.CenterScreen;

        static ToolStripMenuItem Item(string text, Keys keys, Action action)
        {
            var item = new ToolStripMenuItem(text) { ShortcutKeys = keys };
            item.Click += (_, _) => action();
            return item;
        }
        static ToolStripMenuItem Toggle(string text, Action<bool> show)
        {
            var item = new ToolStripMenuItem(text) { CheckOnClick = true };
            item.CheckedChanged += (_, _) => show(item.Checked);
            return item;
        }
        var file = new ToolStripMenuItem("&File");
        file.DropDownItems.AddRange([
            Item("&Open…", Keys.Control | Keys.O, OpenWithDialog),
            _save = Item("&Save", Keys.Control | Keys.S, () => Save()),
            _saveAs = Item("Save &As…", Keys.Control | Keys.Shift | Keys.S, () => SaveAs()),
            new ToolStripSeparator(),
            Item("E&xit", Keys.None, Close)]);
        foreach (var script in SceneScript.All())
        {
            var item = Item(script.Name, Keys.None, () => RunScript(script));
            item.Tag = script;
            _scripts.DropDownItems.Add(item);
        }
        var simulation = new ToolStripMenuItem("S&imulation");
        simulation.DropDownItems.AddRange([
            _iterate = Item("&Iterate", Keys.F5, ToggleIterate),
            _reset = Item("&Reset", Keys.F7, Reset),
            new ToolStripSeparator(),
            _center = Item("&Center", Keys.None, CenterView)]);
        _center.ToolTipText = "Ställer vyn utan rotation, med zoom 1 och origo mitt i vyn";
        var view = new ToolStripMenuItem("&View");
        view.DropDownItems.AddRange([
            Toggle("Show Grid &2D", show => _view.ShowPlaneGrid = show),
            Toggle("Show &Grid 3D", show => _view.ShowSphereGrids = show)]);
        var menu = new MenuStrip();
        menu.Items.AddRange([file, view, _scripts, simulation]);

        Controls.AddRange([_view, _vScroll, _hScroll, _statusStrip, menu]);
        MainMenuStrip = menu;

        _statusBar = new ViewStatusBar(_statusStrip, () => _timer.Enabled);
        _statusBar.Follow(_view, _view.WorldAt);
        _statusBar.ZoomChosen += zoom => _view.Camera.Zoom = zoom;
        _view.Camera.Changed += () => { _statusBar.ShowZoom(_view.Camera.Zoom); _statusBar.UpdateMousePosition(); UpdateScroll(); };
        _view.Resize += (_, _) => UpdateScroll();
        _hScroll.ValueChanged += (_, _) => ApplyScroll();
        _vScroll.ValueChanged += (_, _) => ApplyScroll();
        _view.RayClicked += OnRayClicked;
        _view.Turning += OnTurning;
        _view.TurnCancelled += OnTurnCancelled;
        _timer.Tick += (_, _) => Step();
        FormClosing += (_, e) =>
        {
            e.Cancel = !MayDiscard();
            if (!e.Cancel) RememberView();
        };
        FormClosed += (_, _) => _timer.Dispose();

        Show(new Scene(), "File > Open öppnar en scen från VerletEditor.");
        ShowWholeScene();
        if (path != null) Shown += (_, _) => Open(path);
    }

    // ---- Scenen ----

    /// <summary>
    /// Visar <paramref name="scene"/>, som står still tills Iterate startar den. Kastar om den inte går att simulera.
    /// <paramref name="turn"/> är hur den redan är vriden, eller null för en ny scen.
    /// </summary>
    private void Show(Scene scene, string message, SceneTurn.State? turn = null)
    {
        var simulation = Build(scene);
        _timer.Stop();
        _beforeIterate = null;
        _started = false;
        _scene = scene;
        _simulation = simulation;
        _view.Facing.Clear();
        _view.Turn.Restore(_shownTurn = turn ?? SceneTurn.State.None);
        _view.Scene = scene;
        _view.Simulation = simulation;
        _view.Invalidate();
        UpdateWindow(message);
    }

    /// <summary>Simuleringen av scenen, med kollisioner och rörelser som under Test > Iterate i VerletEditor.</summary>
    private static Simulation Build(Scene scene)
    {
        var built = SceneBuilder.Build(scene);
        var simulation = new Simulation();
        simulation.Verlets.AddRange(built.Verlets);
        simulation.Constraints.AddRange(built.Constraints);
        TestCollisions.Install(simulation, scene);
        TestScene.AddMotionConstraints(simulation, scene);
        return simulation;
    }

    private void ShowWholeScene()
    {
        var (center, radius) = _scene.Verlets.Count == 0 ? (Vector3.Zero, 4f) : SceneRoot.Enclosing(_scene.Verlets);
        radius = MathF.Max(radius, 1f);
        (_middle, _extent) = (center, radius * 1.1f);
        _view.Camera.ShowWhole(center, radius * 3f);
    }

    /// <summary>Sparar rullningen, zoomen och vridningen för den öppna filen, när den lämnas eller programmet stängs.</summary>
    private void RememberView()
    {
        if (_path == null) return;
        var camera = _view.Camera;
        _views.Remember(_path, new SavedView([camera.Target.X, camera.Target.Y, camera.Target.Z], camera.Yaw, camera.Pitch, camera.Zoom,
                                             camera.Zoom * camera.Distance, [_middle.X, _middle.Y, _middle.Z], _extent));
    }

    /// <summary>Ställer vyn som den var när filen lämnades.</summary>
    private void ShowView(SavedView view)
    {
        var camera = _view.Camera;
        (_middle, _extent) = (new Vector3(view.Middle[0], view.Middle[1], view.Middle[2]), view.Extent);
        (camera.Yaw, camera.Pitch) = (view.Yaw, view.Pitch);
        camera.ShowWhole(new Vector3(view.Target[0], view.Target[1], view.Target[2]), view.WholeDistance);
        camera.Zoom = view.Zoom;
    }

    /// <summary>
    /// Simulation > Center: som View > Center i VerletEditor. Vyn ställs utan rotation, med zoom 1 och origo mitt i vyn, i samma skala
    /// som där: scenen syns åt alla håll från origo, minst 5 m. Inga Verlets flyttas, och simuleringen går vidare.
    /// </summary>
    private void CenterView()
    {
        var camera = _view.Camera;
        float extent = 5f;
        foreach (var v in _simulation.Verlets)
            extent = MathF.Max(extent, (MathF.Max(MathF.Abs(v.Position.X), MathF.Abs(v.Position.Y)) + v.Radius) * 1.15f);
        (_middle, _extent) = (Vector3.Zero, extent);
        (camera.Yaw, camera.Pitch) = (0f, 0f);
        float height = Math.Max(1, _view.ClientSize.Height), smallest = Math.Max(1, Math.Min(_view.ClientSize.Width, _view.ClientSize.Height));
        camera.ShowWhole(Vector3.Zero, extent * height / smallest / MathF.Tan(camera.FieldOfView / 2f));
    }

    // ---- Rullningslisterna ----

    /// <summary>
    /// Vyns mitt räknat från scenens, åt höger och nedåt på skärmen, och hur mycket som syns, allt i meter. Rullningslisterna följer
    /// alltså skärmen, hur vyn än är vriden.
    /// </summary>
    private (Vector2 Center, Vector2 Visible) Seen()
    {
        var camera = _view.Camera;
        var from = camera.Target - _middle;
        float scale = camera.PixelsPerMeter(Math.Max(1, _view.ClientSize.Height));
        return (new(Vector3.Dot(from, camera.Right), -Vector3.Dot(from, camera.Up)),
                new Vector2(_view.ClientSize.Width, _view.ClientSize.Height) / scale);
    }

    /// <summary>Det man kan rulla över längs en axel: hela scenen, och alltid det som syns nu, så att listen inte hoppar.</summary>
    private (float Min, float Max) ScrollRange(float center, float visible) =>
        (MathF.Min(-_extent, center - visible / 2f), MathF.Max(_extent, center + visible / 2f));

    /// <summary>Ställer rullningslisterna efter vyn.</summary>
    private void UpdateScroll()
    {
        if (_updatingScroll || _view.ClientSize.Width <= 0 || _view.ClientSize.Height <= 0) return;
        var (center, visible) = Seen();
        _updatingScroll = true;
        try
        {
            Set(_hScroll, center.X, visible.X);
            Set(_vScroll, center.Y, visible.Y);
        }
        finally { _updatingScroll = false; }

        void Set(ScrollBar bar, float middle, float size)
        {
            var (min, max) = ScrollRange(middle, size);
            double total = max - min;
            int large = Math.Clamp((int)Math.Round(size / total * ScrollResolution), 1, ScrollResolution);
            bar.Maximum = ScrollResolution;
            bar.LargeChange = large;
            bar.SmallChange = Math.Max(1, large / 10);
            bar.Value = Math.Clamp((int)Math.Round((middle - size / 2.0 - min) / total * ScrollResolution), 0, ScrollResolution - large + 1);
        }
    }

    /// <summary>En rullningslist har flyttats: flyttar vyn, i skärmens plan. Inga Verlets flyttas.</summary>
    private void ApplyScroll()
    {
        if (_updatingScroll) return;
        var (center, visible) = Seen();
        float x = From(_hScroll, center.X, visible.X) - center.X, y = From(_vScroll, center.Y, visible.Y) - center.Y;
        var camera = _view.Camera;
        // Listen som användaren drar i ställs inte om medan den dras.
        _updatingScroll = true;
        try { camera.Target += camera.Right * x - camera.Up * y; }
        finally { _updatingScroll = false; }

        float From(ScrollBar bar, float middle, float size)
        {
            var (min, max) = ScrollRange(middle, size);
            return (float)(min + bar.Value / (double)ScrollResolution * (max - min) + size / 2.0);
        }
    }

    /// <summary>Flyttar scenens Verlets till där de är i simuleringen, så att det som sparas eller ändras är det som syns.</summary>
    private void TakePositions()
    {
        if (_beforeIterate == null) return;
        // Simuleringens Verlets ligger i samma ordning som scenens.
        for (int i = 0; i < _scene.Verlets.Count; i++)
        {
            _scene.Verlets[i].Position = _simulation.Verlets[i].Position;
            _scene.Verlets[i].Radius = _simulation.Verlets[i].Radius;
        }
    }

    private void UpdateWindow(string message)
    {
        Text = $"{(_changed ? "*" : "")}{(_path == null ? "" : Path.GetFileName(_path) + " - ")}VerletSimulation";
        _save.Enabled = _saveAs.Enabled = _scripts.Enabled = _iterate.Enabled = _center.Enabled = _scene.Verlets.Count > 0;
        _iterate.Checked = _timer.Enabled;
        foreach (ToolStripMenuItem item in _scripts.DropDownItems) item.Checked = item.Tag == _active && _active != null; // det som får klicken
        _reset.Enabled = _beforeIterate != null;
        _statusBar.ShowText(_scene, message);
    }

    private void ShowError(string what, Exception ex) =>
        MessageBox.Show(this, $"{what}\n\n{ex.Message}", "VerletSimulation", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    // ---- Script ----

    /// <summary>Kör skriptet på en kopia av scenen, som visas om skriptet gick bra och resultatet är en giltig scen.</summary>
    private void RunScript(SceneScript script)
    {
        _timer.Stop();
        TakePositions();
        try
        {
            var copy = Scene.FromJson(_scene.ToJson());
            script.Run(copy);
            bool changed = _changed || copy.ToJson() != _scene.ToJson(); // ett skript som inte ändrar något ger inget att spara
            copy.NumberConstraints();
            copy.NumberFigures();
            copy.Validate();
            var before = (_changed, _active);
            (_changed, _active) = (changed, script);
            try { Show(copy, $"{script.Name} är klart. Iterate (F5) simulerar scenen, och Save (Ctrl+S) sparar den.", _view.Turn.Save()); }
            catch { (_changed, _active) = before; throw; }
        }
        // Skriptet är användarens egen kod och kan kasta vad som helst.
        catch (Exception ex)
        {
            UpdateWindow($"{script.Name} avbröts. Scenen är oförändrad.");
            ShowError($"Skriptet {script.Name} avbröts, och scenen är oförändrad.", ex);
        }
    }

    /// <summary>
    /// Ett klick i vyn, utan drag, gäller den första Verleten under muspekaren som inte är fäst. Det går till skriptet som senast
    /// kördes; utan skript, eller om skriptet inte har en egen Click, tappar gubben sin rörelse, se <see cref="RunningScene.ReleaseMotions"/>.
    /// </summary>
    private void OnRayClicked(Vector3 origin, Vector3 direction)
    {
        if (_scene.Verlets.Count == 0) return;
        var movable = _simulation.Verlets.Where((_, i) => !_scene.Verlets[i].Pinned).ToList();
        if (Simulation.FirstHit(movable, origin, direction) is not { } hit)
        {
            UpdateWindow("Klicket träffade ingen rörlig Verlet.");
            return;
        }
        var verlet = _scene.Verlets[_simulation.Verlets.IndexOf(hit)];
        try
        {
            var running = new RunningScene(_scene, _simulation);
            int motions = MotionConstraints.In(_scene).Count();
            string? before = motions > 0 ? _beforeIterate ?? _scene.ToJson() : null;
            if (_active != null) _active.Click(running, verlet);
            else running.ReleaseMotions(verlet);

            string later = _timer.Enabled ? "" : " Det syns när simuleringen går; starta den med Iterate (F5).";
            if (MotionConstraints.In(_scene).Count() < motions)
            {
                (_beforeIterate, _changed) = (before, true); // Reset ger tillbaka rörelsen, även om simuleringen inte har startat
                UpdateWindow($"Gubben tappade sin rörelse. Reset (F7) ger tillbaka den.{later}");
            }
            else if (_active?.GetType().GetMethod(nameof(SceneScript.Click))!.DeclaringType is { } type && type != typeof(SceneScript))
                UpdateWindow($"{_active.Name}: klick på Verlet {verlet.Id}.{later}");
            else UpdateWindow($"Verlet {verlet.Id} har ingen rörelse att tappa.");
        }
        // Skriptet är användarens egen kod och kan kasta vad som helst.
        catch (Exception ex)
        {
            _timer.Stop();
            UpdateWindow($"{_active?.Name ?? "Programmet"} avbröts vid klicket.");
            ShowError(_active == null ? "Klicket gick inte att utföra." : $"Skriptet {_active.Name} avbröts när du klickade.", ex);
        }
    }

    /// <summary>Shift eller Alt och musen vrider den yttersta Verleten. Reset (F7) går tillbaka, även om simuleringen inte har startat.</summary>
    private void OnTurning(SceneVerlet outer)
    {
        _beforeTurning = (_beforeIterate, _changed);
        _beforeIterate ??= _scene.ToJson();
        _changed = true;
        UpdateWindow($"Verlet {outer.Id} vrids med allt inuti. Reset (F7) ställer tillbaka den." +
                     (_timer.Enabled ? "" : " Iterate (F5) låter allt falla mot den nya lägsta punkten."));
    }

    // Det som Reset gick tillbaka till, och om scenen var ändrad, innan musen började vrida.
    private (string? BeforeIterate, bool Changed) _beforeTurning;

    /// <summary>Esc avbröt vridningen. Står allt som innan finns inget nytt att spara eller att gå tillbaka från.</summary>
    private void OnTurnCancelled(bool still)
    {
        if (still) (_beforeIterate, _changed) = _beforeTurning;
        UpdateWindow("Vridningen avbröts med Esc, och allt är som innan musen flyttades.");
    }

    // ---- Simulation ----

    /// <summary>Simulation > Iterate (F5): startar simuleringen, eller stoppar den där den är.</summary>
    private void ToggleIterate()
    {
        if (_timer.Enabled)
        {
            _timer.Stop();
            UpdateWindow("Simuleringen står still. Iterate (F5) fortsätter, och Reset (F7) går tillbaka till före starten.");
            return;
        }
        if (_active == null && !_withoutScript && _scripts.DropDownItems.Count > 0)
        {
            if (MessageBox.Show(this, "Du har inte kört något skript på den här scenen. Välj ett i menyn Script först om du vill ändra scenen.\n\n" +
                                "Vill du starta simuleringen ändå?", "Inget skript har körts", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                UpdateWindow("Välj ett skript i menyn Script, och starta sedan simuleringen med Iterate (F5).");
                return;
            }
            _withoutScript = true;
        }
        _beforeIterate ??= _scene.ToJson();
        _changed = true;
        if (!_started)
        {
            _started = true;
            try { _active?.Start(new RunningScene(_scene, _simulation)); }
            // Skriptet är användarens egen kod och kan kasta vad som helst.
            catch (Exception ex)
            {
                UpdateWindow($"{_active!.Name} avbröts när simuleringen skulle starta.");
                ShowError($"Skriptet {_active.Name} avbröts när simuleringen skulle starta.", ex);
                return;
            }
        }
        _clock.Restart();
        _timer.Start();
        UpdateWindow("Simuleringen går. Iterate (F5) stoppar den, och Reset (F7) går tillbaka till före starten.");
    }

    private void Step()
    {
        float seconds = MathF.Min((float)_clock.Elapsed.TotalSeconds, MaxStep);
        _clock.Restart();
        if (seconds <= 0f || WindowState == FormWindowState.Minimized) return;
        var before = _simulation.Verlets.Select(v => v.Position).ToArray();
        _simulation.Step(seconds);
        UpdateFacing(before, seconds);
        _view.Turn.Roll(_scene.Verlets, _simulation.Verlets);
        _view.Invalidate();
    }

    /// <summary>
    /// Vrider huvudet, och allt annat i varje Verlet med inre Verlets, åt det håll den rör sig, som i VerletEditor. Farten är de inres
    /// medelvärde på alla nivåer, räknad från deras positioner före steget, <paramref name="before"/>: en rörelse flyttar gubben utan
    /// att det blir en hastighet i simuleringen.
    /// </summary>
    private void UpdateFacing(Vector3[] before, float seconds)
    {
        var own = _scene.Verlets.Select((v, i) => (v.Id, Velocity: (_simulation.Verlets[i].Position - before[i]) / seconds)).ToDictionary(v => v.Id, v => v.Velocity);
        var inner = _scene.Verlets.Where(v => v.Parent != null).ToLookup(v => v.Parent!.Value, v => v.Id);
        Vector3 VelocityOf(int id) =>
            inner.Contains(id) ? inner[id].Aggregate(Vector3.Zero, (sum, i) => sum + VelocityOf(i)) / inner[id].Count() : own[id];
        foreach (var group in inner) _view.Facing.Update(group.Key, VelocityOf(group.Key), seconds);
    }

    /// <summary>Simulation > Reset (F7): scenen som den var innan Iterate startade den.</summary>
    private void Reset()
    {
        if (_beforeIterate is { } before) Show(Scene.FromJson(before), "Scenen är som den var innan simuleringen startade.", _shownTurn);
    }

    // ---- File ----

    private void OpenWithDialog()
    {
        if (!MayDiscard()) return;
        using var dialog = new OpenFileDialog { Title = "Open", Filter = SceneFileName.OpenFilter, InitialDirectory = DataFolder.Find(DataFolder.SimulationScenes) ?? "" };
        if (dialog.ShowDialog(this) == DialogResult.OK) Open(dialog.FileName);
    }

    private void Open(string path)
    {
        try
        {
            var opened = EditorSceneFile.Load(path);
            Build(opened.Scene); // kastar innan något har ändrats
            RememberView(); // den förra filens
            _path = path;
            // Bara en .scen skrivs över av Save, se Save.
            _canOverwrite = SceneFileName.IsSimulated(path) && !opened.FromSimulation;
            _changed = false;
            _active = null;
            _withoutScript = false;
            Show(opened.Scene, "Välj ett skript i menyn Script, eller simulera scenen med Iterate (F5).");
            ShowWholeScene();
            if (_views.Find(path) is { } view) ShowView(view);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException
                                       or InvalidOperationException or KeyNotFoundException)
        {
            ShowError($"Kunde inte öppna {Path.GetFileName(path)}:", ex);
        }
    }

    /// <summary>
    /// File > Save: en .scen skrivs över, och en scen från VerletEditor sparas som .scen med samma namn i Data/VerletSimulation, så att
    /// editorns fil är kvar som den var. Finns den .scen-filen redan får användaren välja namnet, eller säga ja till att den skrivs över.
    /// </summary>
    private bool Save()
    {
        if (_path == null) return SaveAs();
        if (_canOverwrite) return SaveTo(_path);
        string simulated = Path.Combine(SaveFolder, Path.ChangeExtension(Path.GetFileName(_path), SceneFileName.SimulatedExtension));
        return File.Exists(simulated) ? SaveAs() : SaveTo(simulated);
    }

    /// <summary>Mappen som scenen sparas i: dess egen när den redan är sparad härifrån, annars Data/VerletSimulation, eller bredvid originalet om den inte finns.</summary>
    private string SaveFolder => (_canOverwrite ? null : DataFolder.Find(DataFolder.SimulationScenes)) ?? Path.GetDirectoryName(_path) ?? "";

    private bool SaveAs()
    {
        using var dialog = SceneFileName.SaveDialog("Save As", _path == null ? "" : Path.ChangeExtension(Path.GetFileName(_path), SceneFileName.SimulatedExtension),
            SaveFolder);
        return dialog.ShowDialog(this) == DialogResult.OK && SaveTo(dialog.FileName);
    }

    /// <summary>Sparar scenen som den ser ut just nu, så att VerletEditor kan öppna den. Farterna följer inte med.</summary>
    private bool SaveTo(string path)
    {
        _timer.Stop();
        TakePositions();
        try { SceneRoot.SaveWithRoot(_scene, path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            UpdateWindow("Scenen sparades inte.");
            ShowError($"Kunde inte spara {Path.GetFileName(path)}:", ex);
            return false;
        }
        RememberView(); // för filen som scenen kom från
        _path = path;
        _canOverwrite = true;
        _changed = false;
        UpdateWindow($"Sparad som {Path.GetFileName(path)}. Öppna den i VerletEditor för att se den där.");
        return true;
    }

    /// <summary>Frågar om en ändrad scen ska sparas innan den försvinner. False om användaren ångrar sig.</summary>
    private bool MayDiscard()
    {
        if (!_changed) return true;
        return MessageBox.Show(this, "Scenen har ändrats. Vill du spara den?", "VerletSimulation", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question) switch
        {
            DialogResult.Yes => Save(),
            DialogResult.No => true,
            _ => false
        };
    }
}

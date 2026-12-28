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
    private readonly StatusStrip _statusStrip = new();
    private readonly ViewStatusBar _statusBar;
    private readonly ToolStripMenuItem _save, _saveAs, _iterate, _reset;
    private readonly ToolStripMenuItem _scripts = new("&Script");

    private Scene _scene = new();
    private Simulation _simulation = new();

    // Filen som scenen öppnades från eller senast sparades i, och om Save får skriva över den utan att fråga efter namn.
    private string? _path;
    private bool _canOverwrite;
    private bool _changed;

    // Scenen som den var när simuleringen startade, som Reset ställer tillbaka, eller null om den inte har gått.
    private string? _beforeIterate;

    // Skriptet som senast kördes på den öppna scenen, och som får klicken i vyn, eller null.
    private SceneScript? _active;

    // Om användaren har valt att simulera den öppna scenen utan skript, så att varningen inte kommer igen.
    private bool _withoutScript;

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly Stopwatch _clock = new();
    private const float MaxStep = 1f / 30f; // sekunder, som i editorn

    public SimulationForm(string? path = null)
    {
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
            _reset = Item("&Reset", Keys.F7, Reset)]);
        var menu = new MenuStrip();
        menu.Items.AddRange([file, _scripts, simulation]);

        Controls.AddRange([_view, _statusStrip, menu]);
        MainMenuStrip = menu;

        _statusBar = new ViewStatusBar(_statusStrip, () => _timer.Enabled);
        _statusBar.Follow(_view, _view.WorldAt);
        _statusBar.ZoomChosen += zoom => _view.Camera.Zoom = zoom;
        _view.Camera.Changed += () => { _statusBar.ShowZoom(_view.Camera.Zoom); _statusBar.UpdateMousePosition(); };
        _view.RayClicked += OnRayClicked;
        _timer.Tick += (_, _) => Step();
        FormClosing += (_, e) => e.Cancel = !MayDiscard();
        FormClosed += (_, _) => _timer.Dispose();

        Show(new Scene(), "File > Open öppnar en scen från VerletEditor.");
        ShowWholeScene();
        if (path != null) Shown += (_, _) => Open(path);
    }

    // ---- Scenen ----

    /// <summary>Visar <paramref name="scene"/>, som står still tills Iterate startar den. Kastar om den inte går att simulera.</summary>
    private void Show(Scene scene, string message)
    {
        var simulation = Build(scene);
        _timer.Stop();
        _beforeIterate = null;
        _scene = scene;
        _simulation = simulation;
        _view.Facing.Clear();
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
        _view.Camera.ShowWhole(center, MathF.Max(radius, 1f) * 3f);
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
        _save.Enabled = _saveAs.Enabled = _scripts.Enabled = _iterate.Enabled = _scene.Verlets.Count > 0;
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
            copy.Validate();
            var before = (_changed, _active);
            (_changed, _active) = (changed, script);
            try { Show(copy, $"{script.Name} är klart. Iterate (F5) simulerar scenen, och Save (Ctrl+S) sparar den."); }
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
    /// Ett klick i vyn, utan drag, går till skriptet som senast kördes, med den första Verleten under muspekaren som inte är fäst.
    /// </summary>
    private void OnRayClicked(Vector3 origin, Vector3 direction)
    {
        if (_active == null)
        {
            if (_scene.Verlets.Count > 0) UpdateWindow("Kör ett skript i menyn Script först; det är skriptet som bestämmer vad ett klick gör.");
            return;
        }
        var movable = _simulation.Verlets.Where((_, i) => !_scene.Verlets[i].Pinned).ToList();
        if (Simulation.FirstHit(movable, origin, direction) is not { } hit)
        {
            UpdateWindow("Klicket träffade ingen rörlig Verlet.");
            return;
        }
        var verlet = _scene.Verlets[_simulation.Verlets.IndexOf(hit)];
        try
        {
            _active.Click(new RunningScene(_scene, _simulation), verlet);
            bool hasClick = _active.GetType().GetMethod(nameof(SceneScript.Click))!.DeclaringType != typeof(SceneScript);
            UpdateWindow(!hasClick ? $"Skriptet {_active.Name} har ingen Click, så ett klick gör ingenting." : $"{_active.Name}: klick på Verlet {verlet.Id}." + (_timer.Enabled ? "" : " Det syns när simuleringen går; starta den med Iterate (F5)."));
        }
        // Skriptet är användarens egen kod och kan kasta vad som helst.
        catch (Exception ex)
        {
            _timer.Stop();
            UpdateWindow($"{_active.Name} avbröts vid klicket.");
            ShowError($"Skriptet {_active.Name} avbröts när du klickade.", ex);
        }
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
            if (MessageBox.Show(this, "Du har inte kört något skript på den här scenen. Välj ett i menyn Script först, annars gör klick på Verletarna ingenting.\n\n" +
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
        if (_beforeIterate is { } before) Show(Scene.FromJson(before), "Scenen är som den var innan simuleringen startade.");
    }

    // ---- File ----

    private void OpenWithDialog()
    {
        if (!MayDiscard()) return;
        using var dialog = new OpenFileDialog { Title = "Open", Filter = SceneFileName.OpenFilter, InitialDirectory = DataFolder.Find(DataFolder.Scenes) ?? "" };
        if (dialog.ShowDialog(this) == DialogResult.OK) Open(dialog.FileName);
    }

    private void Open(string path)
    {
        try
        {
            var opened = EditorSceneFile.Load(path);
            Build(opened.Scene); // kastar innan något har ändrats
            _path = path;
            // En fil som det tidigare VerletSimulation, till och med version 4.20, har sparat har mer än scenen i sig, så den skrivs inte över, och en äldre .json får ett nytt namn.
            _canOverwrite = !opened.FromSimulation && !SceneFileName.IsOld(path);
            _changed = false;
            _active = null;
            _withoutScript = false;
            Show(opened.Scene, "Välj ett skript i menyn Script, eller simulera scenen med Iterate (F5).");
            ShowWholeScene();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException
                                       or InvalidOperationException or KeyNotFoundException)
        {
            ShowError($"Kunde inte öppna {Path.GetFileName(path)}:", ex);
        }
    }

    private bool Save() => _path != null && _canOverwrite ? SaveTo(_path) : SaveAs();

    private bool SaveAs()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Save As", Filter = SceneFileName.SaveFilter, DefaultExt = SceneFileName.Extension, FileName = SceneFileName.Suggest(_path),
            InitialDirectory = Path.GetDirectoryName(_path) ?? DataFolder.Find(DataFolder.Scenes) ?? ""
        };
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

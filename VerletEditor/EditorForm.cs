namespace VerletEditor
{
    /// <summary>
    /// Editor för scener till VerletSimulation. En scen består bara av Verlets och constraints
    /// mellan dem; de placeras och kopplas ihop i 2D, ovanifrån eller från sidan, och sparas som JSON.
    /// </summary>
    public partial class EditorForm : Form
    {
        private const string SceneFileFilter = "Verlet-scen (*.json)|*.json|Alla filer (*.*)|*.*";

        /// <summary>Fler constraints än så av en typ ritas inte från start, eftersom de bara blir ett nystan.</summary>
        private const int MaxShownPerType = 200;

        private Scene _scene = new();
        private string? _path;
        private bool _dirty;

        /// <summary>Texten som visas i ett popup-fönster när programmet startar, en punkt per rad.</summary>
        private static readonly string HelpText = string.Join("\n\n",
        [
            "• Allt i scenen är Verlets.",
            "• Verlet > Add och ett klick placerar en ny. Klickar du inuti en annan Verlet får den nya dess dolda koordinat.",
            "• Constraint > Add: för fast avstånd klickar du på de två Verlets.",
            "• För inuti och utanför klickar du först på den yttre, t.ex. skålen, och sedan på varje Verlet som ska ha en constraint mot den. Esc eller Enter avslutar.",
            "• Klicka på en Verlet eller en constraint-linje för att markera, och dra Verlets för att flytta dem. Esc avmarkerar allt.",
            "• En Verlet som andra ska vara inuti ritas genomskinlig och markeras på kanten eller i mitten.",
            "• Ett kryss betyder att Verleten är tung (Heavy): den rör sig aldrig.",
            "• Utan markering gäller egenskapsfönstret nästa nya Verlet.",
            "• Test > Scene kör scenen i ett simuleringsfönster."
        ]);
        // Egenskaper för nästa nya Verlet, som egenskapsfönstret visar när inget är markerat.
        private readonly SceneVerlet _newVerlet = new();

        // Sant medan menyer, rullningslister och zoomreglaget sätts från koden, så att det inte skrivs tillbaka.
        private bool _updatingControls;

        // Zoomreglagets värde v ger zoomen 2^(v / ZoomTicksPerDoubling).
        private const int ZoomTicksPerDoubling = 4;

        // Rullningslisternas upplösning: hela det område man kan rulla över motsvarar så många steg.
        private const int ScrollResolution = 10000;

        /// <param name="scenePath">En scenfil att öppna från start, eller null för en tom scen.</param>
        public EditorForm(string? scenePath = null)
        {
            InitializeComponent();

            sceneView.NewVerletFactory = () => _newVerlet.CopyProperties();
            sceneView.SelectionChanged += (_, _) => UpdatePanel();
            sceneView.SceneChanged += OnSceneChanged;
            sceneView.StatusMessageChanged += (_, _) => UpdateTitleAndStatus();
            sceneView.ErrorReported += (_, message) =>
                MessageBox.Show(this, message, "Add constraint", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            sceneView.ViewChanged += (_, _) => UpdateViewControls();

            topViewMenuItem.Click += (_, _) => SetView(EditorView.Top);
            sideViewMenuItem.Click += (_, _) => SetView(EditorView.Side);
            testSceneMenuItem.Click += (_, _) => TestScene();
            testMenu.DropDownOpening += (_, _) => testSceneMenuItem.Enabled = _scene.Verlets.Count > 0;
            showDistanceMenuItem.CheckedChanged += (_, _) => UpdateVisibleTypes();
            showInsideMenuItem.CheckedChanged += (_, _) => UpdateVisibleTypes();
            showOutsideMenuItem.CheckedChanged += (_, _) => UpdateVisibleTypes();
            hScrollBar.ValueChanged += (_, _) => ApplyScroll();
            vScrollBar.ValueChanged += (_, _) => ApplyScroll();
            zoomTrackBar.ValueChanged += (_, _) =>
            {
                if (!_updatingControls) sceneView.Zoom = MathF.Pow(2f, zoomTrackBar.Value / (float)ZoomTicksPerDoubling);
            };
            propertyGrid.PropertyValueChanged += OnPropertyValueChanged;

            newMenuItem.Click += (_, _) => { if (ConfirmDiscard()) SetScene(new Scene(), null); };
            openMenuItem.Click += (_, _) => OpenWithDialog();
            saveMenuItem.Click += (_, _) => Save();
            saveAsMenuItem.Click += (_, _) => SaveAs();
            exitMenuItem.Click += (_, _) => Close();

            addVerletMenuItem.Click += (_, _) => sceneView.BeginAddVerlet();
            removeVerletMenuItem.Click += (_, _) => sceneView.DeleteSelected(verlets: true, constraints: false);
            duplicateVerletMenuItem.Click += (_, _) => sceneView.DuplicateSelected();
            importVerletsMenuItem.Click += (_, _) => ImportWithDialog();
            deselectAllVerletsMenuItem.Click += (_, _) => sceneView.DeselectAllVerlets();
            deselectAllConstraintsMenuItem.Click += (_, _) => sceneView.DeselectAllConstraints();
            selectAllVerletsMenuItem.Click += (_, _) => sceneView.SelectAllVerlets();
            selectAllConstraintsMenuItem.Click += (_, _) => sceneView.SelectAllConstraints();
            iterateConstraintsMenuItem.Click += (_, _) => sceneView.IterateConstraints();
            addDistanceMenuItem.Click += (_, _) => sceneView.BeginAddConstraint(SceneConstraintType.Distance);
            addInsideMenuItem.Click += (_, _) => sceneView.BeginAddConstraint(SceneConstraintType.Inside);
            addOutsideMenuItem.Click += (_, _) => sceneView.BeginAddConstraint(SceneConstraintType.Outside);
            removeConstraintMenuItem.Click += (_, _) => sceneView.DeleteSelected(verlets: false, constraints: true);
            verletMenu.DropDownOpening += (_, _) => UpdateMenus();
            constraintMenu.DropDownOpening += (_, _) => UpdateMenus();

            int zoomTicks = (int)MathF.Round(MathF.Log2(SceneView.MaxZoom) * ZoomTicksPerDoubling);
            zoomTrackBar.Minimum = -zoomTicks;
            zoomTrackBar.Maximum = zoomTicks;

            SetScene(new Scene(), null);
            if (scenePath != null) TryOpen(scenePath);
        }

        /// <summary>Visar hjälptexten i ett popup-fönster när fönstret har visats.</summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            BeginInvoke(() => { using var dialog = new InfoDialog(HelpText, "VerletEditor"); dialog.ShowDialog(this); });
        }

        // ---- Test ----

        /// <summary>
        /// Test > Scene: kör scenen i VerletSimulations simuleringsfönster, med gravitation, kollisioner,
        /// constraints och tunga Verlets. Scenen körs som den ser ut i editorn, utan scenens egen ring, och skrivs till
        /// en tillfällig fil som simuleringen bygger egna Verlets ur, så scenen i editorn ändras inte.
        /// </summary>
        private void TestScene()
        {
            if (_scene.Verlets.Count == 0) return;
            string name = _path != null ? Path.GetFileName(_path) : "Namnlös.json";
            string path;
            try
            {
                string folder = Path.Combine(Path.GetTempPath(), "VerletEditor");
                Directory.CreateDirectory(folder);
                path = Path.Combine(folder, name);
                _scene.Save(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, $"Kunde inte förbereda simuleringen:\n\n{ex.Message}", "Test", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var window = new VerletSimulation.Form1(path);
            // Kollisioner i två steg, mellan sammansatta Verlets och mellan vanliga; se TestCollisions.
            if (!TestCollisions.Install(window, _scene))
                MessageBox.Show(this, "Simuleringen körs utan kollisioner, eftersom de inte gick att lägga till.",
                                "Test", MessageBoxButtons.OK, MessageBoxIcon.Information);
            // Klick zoomar in och högerklick zoomar ut, kring punkten man klickar på; se TestZoom.
            TestZoom.Install(window);
            window.Show(this);
        }

        // ---- Vy, rullningslister och zoom ----

        /// <summary>View > Top eller Side: scenen visas ovanifrån (x–z) eller från sidan (x–y).</summary>
        private void SetView(EditorView view)
        {
            sceneView.View = view;
            topViewMenuItem.Checked = view == EditorView.Top;
            sideViewMenuItem.Checked = view == EditorView.Side;
        }

        /// <summary>
        /// Det område man kan rulla över, i meter längs en axel: hela scenen, och alltid det som syns nu,
        /// så att en rullningslist aldrig hoppar när scenen eller zoomen ändras.
        /// </summary>
        private (float min, float max) ScrollRange(float center, float visible)
        {
            float extent = sceneView.ContentExtent;
            return (MathF.Min(-extent, center - visible / 2f), MathF.Max(extent, center + visible / 2f));
        }

        /// <summary>Ställer rullningslisterna och zoomreglaget efter vyn, och visar zoom och rutstorlek.</summary>
        private void UpdateViewControls()
        {
            _updatingControls = true;
            try
            {
                var visible = sceneView.VisibleSize;
                SetScrollBar(hScrollBar, sceneView.ViewCenter.X, visible.Width);
                SetScrollBar(vScrollBar, sceneView.ViewCenter.Y, visible.Height);
                zoomTrackBar.Value = Math.Clamp((int)MathF.Round(MathF.Log2(sceneView.Zoom) * ZoomTicksPerDoubling),
                                                zoomTrackBar.Minimum, zoomTrackBar.Maximum);
                zoomLabel.Text = $"Zoom {sceneView.Zoom * 100f:0} %   ·   rutor om {SceneView.FormatMeters(sceneView.GridStep)}";
            }
            finally
            {
                _updatingControls = false;
            }
        }

        private void SetScrollBar(ScrollBar bar, float center, float visible)
        {
            var (min, max) = ScrollRange(center, visible);
            float total = MathF.Max(1e-6f, max - min);
            int large = Math.Clamp((int)MathF.Round(visible / total * ScrollResolution), 1, ScrollResolution);
            bar.Minimum = 0;
            bar.Maximum = ScrollResolution;
            bar.LargeChange = large;
            bar.SmallChange = Math.Max(1, large / 10);
            int highest = ScrollResolution - large + 1; // det största värde en rullningslist kan få
            bar.Value = Math.Clamp((int)MathF.Round((center - visible / 2f - min) / total * ScrollResolution), 0, Math.Max(0, highest));
        }

        /// <summary>En rullningslist har flyttats: flytta vyns mitt. Inga Verlets flyttas.</summary>
        private void ApplyScroll()
        {
            if (_updatingControls) return;
            var visible = sceneView.VisibleSize;
            var center = sceneView.ViewCenter;
            sceneView.ViewCenter = new(FromScrollBar(hScrollBar, center.X, visible.Width),
                                       FromScrollBar(vScrollBar, center.Y, visible.Height));

            float FromScrollBar(ScrollBar bar, float current, float size)
            {
                var (min, max) = ScrollRange(current, size);
                return min + bar.Value / (float)ScrollResolution * (max - min) + size / 2f;
            }
        }

        // ---- Scen och fil ----

        private void SetScene(Scene scene, string? path)
        {
            _scene = scene;
            _path = path;
            _dirty = false;

            // Väldigt många constraints av en typ (t.ex. utanför mellan alla par i en öppnad scen) döljs från start.
            _updatingControls = true;
            showDistanceMenuItem.Checked = Count(SceneConstraintType.Distance) <= MaxShownPerType;
            showInsideMenuItem.Checked = Count(SceneConstraintType.Inside) <= MaxShownPerType;
            showOutsideMenuItem.Checked = Count(SceneConstraintType.Outside) <= MaxShownPerType;
            _updatingControls = false;
            UpdateVisibleTypes();

            sceneView.Scene = scene;
            UpdatePanel();
            UpdateTitleAndStatus();

            int Count(SceneConstraintType type) => scene.Constraints.Count(c => c.Type == type);
        }

        private void OnSceneChanged(object? sender, EventArgs e)
        {
            _dirty = true;
            UpdatePanel();
            UpdateTitleAndStatus();
        }

        private void UpdateVisibleTypes()
        {
            if (_updatingControls) return;
            var visible = sceneView.VisibleConstraintTypes;
            visible.Clear();
            if (showDistanceMenuItem.Checked) visible.Add(SceneConstraintType.Distance);
            if (showInsideMenuItem.Checked) visible.Add(SceneConstraintType.Inside);
            if (showOutsideMenuItem.Checked) visible.Add(SceneConstraintType.Outside);
            sceneView.Invalidate();
        }

        private bool TryOpen(string path)
        {
            try
            {
                // Scenens egen Verlet tas bort medan scenen redigeras; vyn ritar den och Save lägger tillbaka den.
                var scene = Scene.Load(path);
                SceneRoot.Detach(scene);
                SetScene(scene, path);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                MessageBox.Show(this, $"Kunde inte öppna {Path.GetFileName(path)}:\n\n{ex.Message}",
                                "Öppna scen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        private void OpenWithDialog()
        {
            if (!ConfirmDiscard()) return;
            using var dialog = new OpenFileDialog { Filter = SceneFileFilter, Title = "Öppna scen" };
            if (dialog.ShowDialog(this) == DialogResult.OK)
                TryOpen(dialog.FileName);
        }

        /// <summary>Verlet > Import: väljer en scenfil och lägger till dess Verlets och constraints i den öppna scenen.</summary>
        private void ImportWithDialog()
        {
            using var dialog = new OpenFileDialog { Filter = SceneFileFilter, Title = "Importera Verlets från scen" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            Scene imported;
            try
            {
                imported = Scene.Load(dialog.FileName);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                MessageBox.Show(this, $"Kunde inte importera {Path.GetFileName(dialog.FileName)}:\n\n{ex.Message}",
                                "Importera", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            sceneView.ImportScene(imported, Path.GetFileName(dialog.FileName));
        }

        private bool Save() => _path == null ? SaveAs() : SaveTo(_path);

        private bool SaveAs()
        {
            using var dialog = new SaveFileDialog
            {
                Filter = SceneFileFilter,
                Title = "Spara scen",
                DefaultExt = "json",
                FileName = _path != null ? Path.GetFileName(_path) : "scen.json"
            };
            return dialog.ShowDialog(this) == DialogResult.OK && SaveTo(dialog.FileName);
        }

        private bool SaveTo(string path)
        {
            try
            {
                SceneRoot.SaveWithRoot(_scene, path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, $"Kunde inte spara {Path.GetFileName(path)}:\n\n{ex.Message}",
                                "Spara scen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            // Ett äldre format sparas alltid i den nya versionen.
            _scene.Version = Scene.CurrentVersion;
            _path = path;
            _dirty = false;
            UpdateTitleAndStatus();
            return true;
        }

        /// <summary>Frågar om osparade ändringar ska sparas. Returnerar false om användaren avbryter.</summary>
        private bool ConfirmDiscard()
        {
            if (!_dirty) return true;
            var answer = MessageBox.Show(this, "Scenen har ändringar som inte är sparade. Vill du spara dem?",
                                         "VerletEditor", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            return answer switch
            {
                DialogResult.Yes => Save(),
                DialogResult.No => true,
                _ => false
            };
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel && !ConfirmDiscard()) e.Cancel = true;
        }

        private void UpdateTitleAndStatus()
        {
            string name = _path != null ? Path.GetFileName(_path) : "Namnlös";
            Text = $"VerletEditor – {name}{(_dirty ? " *" : "")}";

            int heavyCount = _scene.Verlets.Count(v => v.Heavy);
            string counts = $"{_scene.Verlets.Count} Verlets ({heavyCount} tunga)   ·   {_scene.Constraints.Count} constraints";
            statusLabel.Text = sceneView.StatusMessage.Length > 0 ? $"{counts}   ·   {sceneView.StatusMessage}" : counts;
        }

        /// <summary>Remove går bara att välja när en Verlet respektive en constraint är markerad.</summary>
        private void UpdateMenus()
        {
            removeVerletMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            duplicateVerletMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            selectAllVerletsMenuItem.Enabled = _scene.Verlets.Count > 0;
            deselectAllVerletsMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            deselectAllConstraintsMenuItem.Enabled = sceneView.SelectedConstraints.Count > 0;
            removeConstraintMenuItem.Enabled = sceneView.SelectedConstraints.Count > 0;
            selectAllConstraintsMenuItem.Enabled = _scene.Constraints.Count > 0;
            iterateConstraintsMenuItem.Enabled = _scene.Constraints.Count > 0;
            addConstraintMenuItem.Enabled = _scene.Verlets.Count >= 2;
        }

        // ---- Markering ----

        /// <summary>
        /// Visar det markerade i egenskapsfönstret och uppdaterar menyerna och statusraden. Utan
        /// markering visar egenskapsfönstret egenskaperna för nästa nya Verlet.
        /// </summary>
        private void UpdatePanel()
        {
            UpdatePropertyGrid();
            UpdateMenus();
            UpdateTitleAndStatus();
        }

        /// <summary>
        /// Byter typ på en constraint, om det går ihop med de andra constraints mellan samma Verlets.
        /// Returnerar ett felmeddelande om det inte går, annars null. Används av
        /// egenskapsfönstret.
        /// </summary>
        private string? TryChangeType(SceneConstraint constraint, SceneConstraintType type)
        {
            var a = _scene.Find(constraint.A);
            var b = _scene.Find(constraint.B);
            if (a == null || b == null) return "Constrainten pekar på en Verlet som inte finns.";
            if (type == constraint.Type) return null;

            string? problem =
                _scene.Constraints.Any(c => c != constraint && c.Type == type && c.Connects(a.Id, b.Id))
                    ? $"Verlet {a.Id} och {b.Id} har redan en constraint {SceneView.NameOf(type)}."
                : type == SceneConstraintType.Inside && a.Radius >= b.Radius
                    ? $"Verlet {a.Id} får inte plats inuti Verlet {b.Id}."
                : type == SceneConstraintType.Outside && _scene.Constraints.Any(c => c != constraint && c.Type == SceneConstraintType.Inside && c.Connects(a.Id, b.Id))
                    ? $"Verlet {a.Id} och {b.Id} har en constraint inuti och kan inte samtidigt vara utanför varandra."
                : null;
            if (problem != null) return problem;

            if (type == SceneConstraintType.Inside)
                _scene.Constraints.RemoveAll(c => c != constraint && c.Type == SceneConstraintType.Outside && c.Connects(a.Id, b.Id));
            constraint.Type = type;
            constraint.Distance = type == SceneConstraintType.Distance
                ? MathF.Max(0.01f, System.Numerics.Vector3.Distance(a.Position, b.Position))
                : null;
            return null;
        }

        // ---- Egenskapsfönstret ----

        // Det egenskapsfönstret visar just nu, för att bara byta objekt när markeringen ändras.
        private object[]? _gridSelection;

        /// <summary>
        /// Visar det markerade i egenskapsfönstret, tillsammans: alla markerade Verlets och alla markerade
        /// constraints, så att en ändring, t.ex. ett nytt avstånd, gäller alla. Är både Verlets och
        /// constraints markerade har de inga egenskaper gemensamt, och fönstret blir tomt.
        /// Är det samma som förut uppdateras bara värdena, t.ex. när en Verlet dras.
        /// </summary>
        private void UpdatePropertyGrid()
        {
            object[] selection = [.. sceneView.SelectedVerlets, .. sceneView.SelectedConstraints];

            if (_gridSelection != null && selection.SequenceEqual(_gridSelection))
            {
                propertyGrid.Refresh();
                return;
            }

            _gridSelection = selection;
            bool several = sceneView.SelectedConstraints.Count > 1;
            propertyGrid.SelectedObjects = selection
                .Select(o => o switch
                {
                    SceneVerlet v => (object)new VerletProperties(v),
                    SceneConstraint c => new ConstraintProperties(c, TryChangeType, several),
                    _ => o
                })
                .ToArray();
            if (selection.Length == 0)
                propertyGrid.SelectedObject = new NewVerletProperties(_newVerlet);
        }

        /// <summary>
        /// Något ändrades i egenskapsfönstret: rita om och markera scenen som ändrad. Ändras bara
        /// egenskaperna för nästa nya Verlet är scenen oförändrad.
        /// </summary>
        private void OnPropertyValueChanged(object? sender, PropertyValueChangedEventArgs e)
        {
            if (_gridSelection is { Length: > 0 }) MarkDirty();
            sceneView.OnEdited();
            UpdatePanel();
        }

        private void MarkDirty()
        {
            _dirty = true;
            UpdateTitleAndStatus();
            propertyGrid.Refresh();
        }
    }
}

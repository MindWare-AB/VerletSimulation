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

        // Egenskaper för nästa nya Verlet, som panelen visar när inget är markerat.
        private readonly SceneVerlet _newVerlet = new();

        // Sant medan panelen fylls i från koden, så att ändringarna inte skrivs tillbaka.
        private bool _updatingPanel;

        /// <param name="scenePath">En scenfil att öppna från start, eller null för en tom scen.</param>
        public EditorForm(string? scenePath = null)
        {
            InitializeComponent();

            foreach (var type in Enum.GetValues<SceneConstraintType>())
                typeCombo.Items.Add(SceneView.NameOf(type)); // index = (int)type

            sceneView.NewVerletFactory = () => _newVerlet.CopyProperties();
            sceneView.SelectionChanged += (_, _) => UpdatePanel();
            sceneView.SceneChanged += OnSceneChanged;
            sceneView.StatusMessageChanged += (_, _) => UpdateTitleAndStatus();

            topViewRadio.CheckedChanged += (_, _) => sceneView.View = topViewRadio.Checked ? EditorView.Top : EditorView.Side;
            showDistanceCheck.CheckedChanged += (_, _) => UpdateVisibleTypes();
            showInsideCheck.CheckedChanged += (_, _) => UpdateVisibleTypes();
            showOutsideCheck.CheckedChanged += (_, _) => UpdateVisibleTypes();

            radiusInput.ValueChanged += (_, _) => ApplyVerletPanel();
            massInput.ValueChanged += (_, _) => ApplyVerletPanel();
            fixedCheck.CheckedChanged += (_, _) => ApplyVerletPanel();
            xInput.ValueChanged += (_, _) => ApplyVerletPanel();
            yInput.ValueChanged += (_, _) => ApplyVerletPanel();
            zInput.ValueChanged += (_, _) => ApplyVerletPanel();
            colorButton.Click += (_, _) => ChooseColor();
            typeCombo.SelectedIndexChanged += (_, _) => ApplyConstraintPanel();
            distanceInput.ValueChanged += (_, _) => ApplyConstraintPanel();
            deleteButton.Click += (_, _) => sceneView.DeleteSelected();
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
            selectAllVerletsMenuItem.Click += (_, _) => sceneView.SelectAllVerlets();
            selectAllConstraintsMenuItem.Click += (_, _) => sceneView.SelectAllConstraints();
            iterateConstraintsMenuItem.Click += (_, _) => sceneView.IterateConstraints();
            addDistanceMenuItem.Click += (_, _) => sceneView.BeginAddConstraint(SceneConstraintType.Distance);
            addInsideMenuItem.Click += (_, _) => sceneView.BeginAddConstraint(SceneConstraintType.Inside);
            addOutsideMenuItem.Click += (_, _) => sceneView.BeginAddConstraint(SceneConstraintType.Outside);
            removeConstraintMenuItem.Click += (_, _) => sceneView.DeleteSelected(verlets: false, constraints: true);
            verletMenu.DropDownOpening += (_, _) => UpdateMenus();
            constraintMenu.DropDownOpening += (_, _) => UpdateMenus();

            SetScene(new Scene(), null);
            if (scenePath != null) TryOpen(scenePath);
        }

        // ---- Scen och fil ----

        private void SetScene(Scene scene, string? path)
        {
            _scene = scene;
            _path = path;
            _dirty = false;

            // Väldigt många constraints av en typ (t.ex. utanför mellan alla par i en öppnad scen) döljs från start.
            _updatingPanel = true;
            showDistanceCheck.Checked = Count(SceneConstraintType.Distance) <= MaxShownPerType;
            showInsideCheck.Checked = Count(SceneConstraintType.Inside) <= MaxShownPerType;
            showOutsideCheck.Checked = Count(SceneConstraintType.Outside) <= MaxShownPerType;
            _updatingPanel = false;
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
            if (_updatingPanel) return;
            var visible = sceneView.VisibleConstraintTypes;
            visible.Clear();
            if (showDistanceCheck.Checked) visible.Add(SceneConstraintType.Distance);
            if (showInsideCheck.Checked) visible.Add(SceneConstraintType.Inside);
            if (showOutsideCheck.Checked) visible.Add(SceneConstraintType.Outside);
            sceneView.Invalidate();
        }

        private bool TryOpen(string path)
        {
            try
            {
                SetScene(Scene.Load(path), path);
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
                _scene.Save(path);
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

            int fixedCount = _scene.Verlets.Count(v => v.Fixed);
            string counts = $"{_scene.Verlets.Count} Verlets ({fixedCount} fasta)   ·   {_scene.Constraints.Count} constraints";
            statusLabel.Text = sceneView.StatusMessage.Length > 0 ? $"{counts}   ·   {sceneView.StatusMessage}" : counts;
        }

        /// <summary>Remove går bara att välja när en Verlet respektive en constraint är markerad.</summary>
        private void UpdateMenus()
        {
            removeVerletMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            duplicateVerletMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            selectAllVerletsMenuItem.Enabled = _scene.Verlets.Count > 0;
            removeConstraintMenuItem.Enabled = sceneView.SelectedConstraints.Count > 0;
            selectAllConstraintsMenuItem.Enabled = _scene.Constraints.Count > 0;
            iterateConstraintsMenuItem.Enabled = _scene.Constraints.Count > 0;
            addConstraintMenuItem.Enabled = _scene.Verlets.Count >= 2;
        }

        // ---- Panelen ----

        /// <summary>
        /// Visar egenskaperna för det markerade: en Verlets radie, massa, färg, om den är fast och
        /// dess position, eller en constraints typ, avstånd och Verlets. Utan markering visas
        /// egenskaperna för nästa nya Verlet.
        /// </summary>
        private void UpdatePanel()
        {
            UpdatePropertyGrid();
            _updatingPanel = true;
            try
            {
                var selected = sceneView.Selected;
                deleteButton.Enabled = selected != null;
                UpdateMenus();

                bool isConstraint = selected is SceneConstraint;
                foreach (var c in new Control[] { radiusLabel, radiusInput, massLabel, massInput, colorLabel, colorButton, fixedCheck })
                    c.Visible = !isConstraint;
                foreach (var c in new Control[] { typeLabel, typeCombo, distanceLabel, distanceInput, endpointsLabel })
                    c.Visible = isConstraint;
                // En ny Verlet får sin position där man klickar, så positionen visas bara för en markerad.
                foreach (var c in new Control[] { positionLabel, xLabel, xInput, yLabel, yInput, zLabel, zInput })
                    c.Visible = selected is SceneVerlet;

                if (selected is SceneConstraint constraint)
                {
                    propertiesHeader.Text = "Markerad: constraint";
                    typeCombo.SelectedIndex = (int)constraint.Type;
                    bool isDistance = constraint.Type == SceneConstraintType.Distance;
                    distanceLabel.Visible = distanceInput.Visible = isDistance;
                    if (isDistance)
                        distanceInput.Value = Math.Clamp((decimal)(constraint.Distance ?? 1f), distanceInput.Minimum, distanceInput.Maximum);
                    endpointsLabel.Text = constraint.Type switch
                    {
                        SceneConstraintType.Inside => $"Verlet {constraint.A} ska vara inuti Verlet {constraint.B}.",
                        SceneConstraintType.Outside => $"Verlet {constraint.A} och {constraint.B} får inte överlappa.",
                        _ => $"Mellan Verlet {constraint.A} och {constraint.B}."
                    };
                    return;
                }

                var verlet = selected as SceneVerlet;
                var shown = verlet ?? _newVerlet;
                propertiesHeader.Text = verlet != null ? $"Markerad: Verlet {verlet.Id}" : "Ny Verlet";

                radiusInput.Value = Math.Clamp((decimal)shown.Radius, radiusInput.Minimum, radiusInput.Maximum);
                massInput.Value = Math.Clamp((decimal)shown.Mass, massInput.Minimum, massInput.Maximum);
                colorButton.BackColor = shown.Color;
                fixedCheck.Checked = shown.Fixed;

                if (verlet != null)
                {
                    xInput.Value = Math.Clamp((decimal)verlet.X, xInput.Minimum, xInput.Maximum);
                    yInput.Value = Math.Clamp((decimal)verlet.Y, yInput.Minimum, yInput.Maximum);
                    zInput.Value = Math.Clamp((decimal)verlet.Z, zInput.Minimum, zInput.Maximum);
                }
            }
            finally
            {
                _updatingPanel = false;
            }
            UpdateTitleAndStatus();
        }

        /// <summary>Skriver panelens värden till den markerade Verleten, eller till nästa nya Verlet.</summary>
        private void ApplyVerletPanel()
        {
            if (_updatingPanel || sceneView.Selected is SceneConstraint) return;
            var verlet = sceneView.Selected as SceneVerlet;
            var target = verlet ?? _newVerlet;

            target.Radius = (float)radiusInput.Value;
            target.Mass = (float)massInput.Value;
            target.Fixed = fixedCheck.Checked;
            if (verlet != null)
            {
                verlet.Position = new((float)xInput.Value, (float)yInput.Value, (float)zInput.Value);
                // Nästa nya Verlet får samma egenskaper som den senast ändrade.
                _newVerlet.Radius = verlet.Radius;
                _newVerlet.Mass = verlet.Mass;
                _newVerlet.Fixed = verlet.Fixed;
                MarkDirty();
            }
            sceneView.OnEdited();
        }

        /// <summary>
        /// Byter typ på en constraint, om det går ihop med de andra constraints mellan samma Verlets.
        /// Returnerar ett felmeddelande om det inte går, annars null. Används av både panelen och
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
        private object[] _gridSelection = [];

        /// <summary>
        /// Visar det markerade i egenskapsfönstret, tillsammans: alla markerade Verlets och alla markerade
        /// constraints, så att en ändring, t.ex. ett nytt avstånd, gäller alla. Är både Verlets och
        /// constraints markerade har de inga egenskaper gemensamt, och fönstret blir tomt.
        /// Är det samma som förut uppdateras bara värdena, t.ex. när en Verlet dras.
        /// </summary>
        private void UpdatePropertyGrid()
        {
            object[] selection = [.. sceneView.SelectedVerlets, .. sceneView.SelectedConstraints];

            if (selection.SequenceEqual(_gridSelection))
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
        }

        /// <summary>Något ändrades i egenskapsfönstret: rita om, visa samma värden i panelen och markera scenen som ändrad.</summary>
        private void OnPropertyValueChanged(object? sender, PropertyValueChangedEventArgs e)
        {
            MarkDirty();
            sceneView.OnEdited();
            UpdatePanel();
        }

        /// <summary>Skriver panelens typ och avstånd till den markerade constrainten.</summary>
        private void ApplyConstraintPanel()
        {
            if (_updatingPanel || sceneView.Selected is not SceneConstraint constraint || typeCombo.SelectedIndex < 0) return;
            var a = _scene.Find(constraint.A);
            var b = _scene.Find(constraint.B);
            if (a == null || b == null) return;

            var type = (SceneConstraintType)typeCombo.SelectedIndex;
            if (type != constraint.Type)
            {
                if (TryChangeType(constraint, type) is { } problem)
                {
                    MessageBox.Show(this, problem, "Ändra constraint", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    UpdatePanel(); // visa den gamla typen igen
                    return;
                }
                UpdatePanel();
            }
            else if (type == SceneConstraintType.Distance)
            {
                constraint.Distance = (float)distanceInput.Value;
            }

            MarkDirty();
            sceneView.Invalidate();
        }

        private void ChooseColor()
        {
            if (sceneView.Selected is SceneConstraint) return;
            var verlet = sceneView.Selected as SceneVerlet;
            var target = verlet ?? _newVerlet;

            colorDialog.Color = target.Color;
            if (colorDialog.ShowDialog(this) != DialogResult.OK) return;

            target.Color = colorDialog.Color;
            _newVerlet.Color = colorDialog.Color; // nästa nya Verlet får samma färg
            colorButton.BackColor = colorDialog.Color;
            if (verlet != null) MarkDirty();
            sceneView.Invalidate();
        }

        private void MarkDirty()
        {
            _dirty = true;
            UpdateTitleAndStatus();
            propertyGrid.Refresh(); // så att ändringar i panelen syns i egenskapsfönstret
        }
    }
}

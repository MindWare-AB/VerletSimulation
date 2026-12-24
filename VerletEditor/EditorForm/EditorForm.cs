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

        // Inställningar som sparas mellan körningar, t.ex. avskiljarens läge; se RestoreSplitter och OnFormClosed.
        private readonly EditorSettings _settings = EditorSettings.Load();

        // Rörelserna för kropparna i scenen är constraints av typen Motion, se MotionConstraints och AddMotionConstraint.

        // Egenskaper för nästa nya Verlet, som egenskapsfönstret visar när inget är markerat.
        private readonly SceneVerlet _newVerlet = new();

        // Sant medan menyer, rullningslister och zoomreglaget sätts från koden, så att det inte skrivs tillbaka.
        private bool _updatingControls;

        // Zoomreglagets värde v ger zoomen 2^(v / ZoomTicksPerDoubling).
        private const int ZoomTicksPerDoubling = 4;

        // Rullningslisternas upplösning: hela det område man kan rulla över motsvarar så många steg.
        private const int ScrollResolution = 100_000_000;

        // Zoomreglaget i statusraden: en TrackBar i en ToolStripControlHost. De skapas här och inte i
        // InitializeComponent, eftersom Visual Studios designer inte kan spara en ToolStripControlHost och gör om den
        // till en TrackBar direkt i statusraden, som inte går att bygga.
        private readonly TrackBar zoomTrackBar;
        private readonly ToolStripControlHost zoomHost;
        // Knapparna på var sida om reglaget, som ändrar zoomen ett steg.
        private readonly ToolStripButton zoomOutButton, zoomInButton;

        /// <param name="scenePath">En scenfil att öppna från start, eller null för en tom scen.</param>
        public EditorForm(string? scenePath = null)
        {
            InitializeComponent();

            zoomTrackBar = new TrackBar { AutoSize = false, Name = "zoomTrackBar", Size = new Size(320, 22), TickStyle = TickStyle.None };
            zoomHost = new ToolStripControlHost(zoomTrackBar)
            {
                AutoSize = false,
                Name = "zoomHost",
                Size = new Size(320, 22),
                // Ingen hjälptext, varken här, på reglaget eller på knapparna: den lade sig ovanpå dem.
                AutoToolTip = false
            };
            zoomOutButton = ZoomButton("zoomOutButton", "−", -1, "Zooma ut");
            zoomInButton = ZoomButton("zoomInButton", "+", 1, "Zooma in");
            statusStrip.Items.AddRange([zoomOutButton, zoomHost, zoomInButton]);
            InitMousePosition(); // musens position i pixlar och meter, före zoomtexten; se EditorForm.MousePosition.cs
            InitFrameRate(); // bilder per sekund, mellan musens position och zoomtexten; se EditorForm.FrameRate.cs
            // Statustexten får en fast bredd, det som blir över när zoomtexten och reglaget har fått sin plats, och
            // kortas av med "…" (FitStatusLabel). Med Spring räknade statusraden med hela textens bredd, så att en
            // lång text kunde knuffa ut reglaget eller hamna över det, och då gick det inte att dra i.
            statusLabel.Spring = false;
            statusLabel.AutoSize = false;
            statusStrip.SizeChanged += (_, _) => FitStatusLabel();
            zoomTrackBar.BringToFront(); // reglaget överst bland statusradens kontroller
            // Bakgrunden sätts här och inte i designern, som annars skriver in färgen som ett fast värde.
            sceneView.BackColor = VerletCore.ColorScheme.Background;

            sceneView.NewVerletFactory = () => _newVerlet.CopyProperties();
            sceneView.SelectionChanged += (_, _) => UpdatePanel();
            sceneView.SceneChanged += OnSceneChanged;
            sceneView.StatusMessageChanged += (_, _) => UpdateTitleAndStatus();
            statusStrip.ShowItemToolTips = true; // hela statustexten som tooltip, se UpdateTitleAndStatus
            sceneView.ErrorReported += (_, message) =>
                MessageBox.Show(this, message, "Add constraint", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            sceneView.ViewChanged += (_, _) => { UpdateViewControls(); UpdateMousePosition(); };

            InitViewUndo(); // View > Undo; se EditorForm.ViewUndo.cs
            shortcutsMenuItem.Click += (_, _) => ShowShortcuts(); // Help > Keys and Mouse; se EditorForm.Help.cs
            // View > Origo: de markerade Verletarnas mittpunkt till origo, mitt i vyn.
            originViewMenuItem.Click += (_, _) => sceneView.MoveSelectedToOrigin();
            // View > Center: vyn som vid start, utan rotation, med zoom 1 och origo mitt i vyn.
            centerViewMenuItem.Click += (_, _) => sceneView.ResetView();
            topViewMenuItem.Click += (_, _) => SetView(EditorView.Top);
            sideViewMenuItem.Click += (_, _) => SetView(EditorView.Side);
            restPoseMenuItem.Click += (_, _) => RestPose();
            // Test > Iterate, Step och Reset View simulerar editorns scen i huvudfönstret; se EditorForm.SceneTest.cs.
            testStepMenuItem.CheckedChanged += (_, _) => ToggleSceneTestStep();
            testResetViewMenuItem.Click += (_, _) => ResetSceneTest();
            testIterateMenuItem.Click += (_, _) => StartSceneTest();
            InitSceneTest();
            show3DMenuItem.CheckedChanged += (_, _) => sceneView.Show3D = show3DMenuItem.Checked;
            showGridMenuItem.CheckedChanged += (_, _) => sceneView.ShowAllGrids = showGridMenuItem.Checked;
            showDirectionMenuItem.CheckedChanged += (_, _) => sceneView.ShowDirection = showDirectionMenuItem.Checked;
            showDistanceMenuItem.CheckedChanged += (_, _) => UpdateVisibleTypes();
            showInsideMenuItem.CheckedChanged += (_, _) => UpdateVisibleTypes();
            showOutsideMenuItem.CheckedChanged += (_, _) => UpdateVisibleTypes();
            showAngleMenuItem.CheckedChanged += (_, _) => UpdateVisibleTypes();
            hScrollBar.ValueChanged += (_, _) => ApplyScroll();
            vScrollBar.ValueChanged += (_, _) => ApplyScroll();
            zoomTrackBar.ValueChanged += (_, _) =>
            {
                if (!_updatingControls) sceneView.Zoom = MathF.Pow(2f, zoomTrackBar.Value / (float)ZoomTicksPerDoubling);
            };
            propertyGrid.PropertyValueChanged += OnPropertyValueChanged;
            InitVerletTree(); // trädet med Verlet-hierarkin under egenskapsfönstret; se EditorForm.VerletTree.cs

            // En tom scen avslutar ett test i huvudfönstret och glömmer dess sparade läge, som vid Open.
            newMenuItem.Click += (_, _) => { if (ConfirmDiscard()) { EndSceneTest(); SetScene(new Scene(), null); } };
            openMenuItem.Click += (_, _) => OpenWithDialog();
            saveMenuItem.Click += (_, _) => Save();
            saveAsMenuItem.Click += (_, _) => SaveAs();
            exitMenuItem.Click += (_, _) => Close();

            addVerletMenuItem.Click += (_, _) => sceneView.BeginAddVerlet();
            removeVerletMenuItem.Click += (_, _) => sceneView.DeleteSelected(verlets: true, constraints: false);
            duplicateVerletMenuItem.Click += (_, _) => sceneView.DuplicateSelected();
            // Tangenterna Ctrl+X, Ctrl+C och Ctrl+V hanteras av vyn, se SceneMouseInput.
            cutVerletMenuItem.Click += (_, _) => sceneView.CutSelected();
            copyVerletMenuItem.Click += (_, _) => sceneView.CopySelected();
            pasteVerletMenuItem.Click += (_, _) => sceneView.Paste();
            verletMenu.DropDownOpening += (_, _) => UpdateMenus(); // Ctrl+C ändrar urklippet men inte scenen
            importVerletsMenuItem.Click += (_, _) => ImportWithDialog();
            importMotionMenuItem.Click += (_, _) => ImportMotionWithDialog();
            retargetingMenuItem.Click += (_, _) => Retarget();
            fileMenu.DropDownOpening += (_, _) => UpdateMenus(); // en importerad rörelse läggs till efter att scenen har ändrats
            deselectAllVerletsMenuItem.Click += (_, _) => sceneView.DeselectAllVerlets();
            deselectAllConstraintsMenuItem.Click += (_, _) => sceneView.DeselectAllConstraints();
            selectAllVerletsMenuItem.Click += (_, _) => sceneView.SelectAllVerlets();
            selectAllConstraintsMenuItem.Click += (_, _) => sceneView.SelectAllConstraints();
            // Constraint > Select: alla constraints av en typ inom den markerade Verleten.
            foreach (var (item, type) in SelectTypeItems()) item.Click += (_, _) => sceneView.SelectAllConstraints(type);
            iterateConstraintsMenuItem.Click += (_, _) => sceneView.IterateConstraints();
            iterateSettingsMenuItem.Click += (_, _) => ChangeIterateSettings();
            sceneView.IterationFailed += (_, message) =>
                MessageBox.Show(this, message, "Iterate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            addDistanceMenuItem.Click += (_, _) => sceneView.BeginAddConstraint(SceneConstraintType.Distance);
            addInsideMenuItem.Click += (_, _) => sceneView.BeginAddConstraint(SceneConstraintType.Inside);
            addOutsideMenuItem.Click += (_, _) => sceneView.BeginAddConstraint(SceneConstraintType.Outside);
            addAngleMenuItem.Click += (_, _) => sceneView.BeginAddConstraint(SceneConstraintType.Angle);
            removeConstraintMenuItem.Click += (_, _) => sceneView.DeleteSelected(verlets: false, constraints: true);
            verletMenu.DropDownOpening += (_, _) => UpdateMenus();
            constraintMenu.DropDownOpening += (_, _) => UpdateMenus();
            viewMenu.DropDownOpening += (_, _) => UpdateMenus();

            zoomTrackBar.Minimum = (int)MathF.Round(MathF.Log2(SceneView.MinZoom) * ZoomTicksPerDoubling);
            zoomTrackBar.Maximum = (int)MathF.Round(MathF.Log2(SceneView.MaxZoom) * ZoomTicksPerDoubling);

            SetScene(new Scene(), null);
            if (scenePath != null) TryOpen(scenePath);
        }

        /// <summary>Constraint > Iterate Settings: ändrar största antal varv och toleransen för Iterate.</summary>
        private void ChangeIterateSettings()
        {
            using var dialog = new IterateSettingsDialog(sceneView.MaxIterations, sceneView.IterateTolerance);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            sceneView.MaxIterations = dialog.Rounds;
            sceneView.IterateTolerance = dialog.Tolerance;
        }

        // ---- Rörelser ----
        //
        // Test > Iterate, Step och Reset View simulerar editorns scen direkt i huvudfönstret; se EditorForm.SceneTest.cs.
        // Det finns inga separata testfönster.

        /// <summary>
        /// File > Rest Pose: läser in kroppen i skelettets (asf) viloställning, där alla vinklar är noll, i huvudfönstret,
        /// som File > Import Motion men utan rörelse, så att det syns om skelettet i sig står rakt. Kroppen läggs i en ny
        /// omslutande Verlet, inuti den markerade Verleten om en är markerad; se <see cref="SceneView.AddSkeleton"/>.
        /// Scenens sparade rörelse ändras inte.
        /// </summary>
        private void RestPose()
        {
            string? asf = AskForMotionFile("asf", "Viloställning: välj skelettet (asf)", DataFolder.Find(DataFolder.Motions) ?? "");
            if (asf == null) return;
            if (LoadMotionBody(asf, null, "Rest Pose") is not { } body) return;
            var ids = sceneView.AddSkeleton(body.Joints, body.Bones, body.Braces, body.Angles, MotionJointRadius, body.JointMass,
                                            MotionTotalMass, $"{Path.GetFileName(asf)}, viloställning", sceneView.SelectedVerlet);
            // Test > Iterate drar kroppen mot viloställningen, så att den håller formen: en rörelse-constraint med den.
            AddMotionConstraint(_scene, body.Motion, ids);
            MarkDirty();
        }

        /// <summary>
        /// Lägger till rörelsen för en kropp som en constraint i scenen (SceneConstraintType.Motion, se MotionConstraints),
        /// kopplad till kroppens omslutande Verlet, rot-Verletens förälder: rörelsedatan, vilken Verlet varje led är,
        /// skalan, styrkan och dämpningen. Den markeras i trädet under den omslutande Verleten, och dess egenskaper
        /// ändras i egenskapsfönstret. Returnerar null om roten inte ligger i en omslutande Verlet.
        /// </summary>
        private static SceneConstraint? AddMotionConstraint(Scene scene, SceneMotion motion, IReadOnlyDictionary<string, int> ids)
        {
            if (!ids.TryGetValue(SceneMotion.RootName, out int rootId) || scene.Find(rootId)?.Parent is not int ring) return null;
            var constraint = MotionConstraints.Create(motion, ring, ids);
            scene.Constraints.Add(constraint);
            return constraint;
        }

        /// <summary>
        /// Skelettet (asf) som hör till en rörelse, i samma mapp: det med samma namn; annars, som i CMU-databasen,
        /// det som heter som namnets början fram till första understrecket, till exempel 07.asf för 07_01.amc;
        /// annars det enda som finns där. Null om det inte går att avgöra vilket det är.
        /// </summary>
        private static string? FindSkeletonFor(string amcPath)
        {
            string sameName = Path.ChangeExtension(amcPath, ".asf");
            if (File.Exists(sameName)) return sameName;
            string name = Path.GetFileNameWithoutExtension(amcPath);
            int underscore = name.IndexOf('_');
            if (underscore > 0)
            {
                string subject = Path.Combine(Path.GetDirectoryName(amcPath) ?? "", name[..underscore] + ".asf");
                if (File.Exists(subject)) return subject;
            }
            try
            {
                var all = Directory.GetFiles(Path.GetDirectoryName(amcPath) ?? "", "*.asf");
                return all.Length == 1 ? all[0] : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return null;
            }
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
                zoomOutButton.Enabled = zoomTrackBar.Value > zoomTrackBar.Minimum;
                zoomInButton.Enabled = zoomTrackBar.Value < zoomTrackBar.Maximum;
                string zoomText = $"Zoom {sceneView.Zoom * 100f:0} %";
                if (zoomLabel.Text != zoomText)
                {
                    zoomLabel.Text = zoomText;
                    FitStatusLabel(); // zoomtexten kan ha blivit bredare eller smalare
                }
            }
            finally
            {
                _updatingControls = false;
            }
        }

        /// <summary>
        /// En knapp i statusraden som flyttar zoomreglaget ett steg, <paramref name="step"/>: ett klick är ett steg, och hålls
        /// knappen nere fortsätter den efter en kort stund.
        /// </summary>
        private ToolStripButton ZoomButton(string name, string text, int step, string accessibleName)
        {
            var button = new ToolStripButton(text)
            {
                Name = name, DisplayStyle = ToolStripItemDisplayStyle.Text, AutoToolTip = false, AccessibleName = accessibleName
            };
            components ??= new System.ComponentModel.Container();
            var repeat = new System.Windows.Forms.Timer(components);
            bool repeated = false;
            void Step() => zoomTrackBar.Value = Math.Clamp(zoomTrackBar.Value + step, zoomTrackBar.Minimum, zoomTrackBar.Maximum);
            button.MouseDown += (_, e) =>
            {
                repeated = false;
                if (e.Button != MouseButtons.Left) return;
                repeat.Interval = 400;
                repeat.Start();
            };
            button.MouseUp += (_, _) => repeat.Stop();
            button.MouseLeave += (_, _) => repeat.Stop();
            repeat.Tick += (_, _) =>
            {
                if (!button.Enabled || MouseButtons != MouseButtons.Left) { repeat.Stop(); return; }
                repeated = true;
                repeat.Interval = 80;
                Step();
            };
            button.Click += (_, _) =>
            {
                if (!repeated) Step(); // släpps knappen efter att ha hållits nere är stegen redan tagna
                repeated = false;
            };
            return button;
        }

        private void SetScrollBar(ScrollBar bar, float center, float visible)
        {
            var (min, max) = ScrollRange(center, visible);
            float total = MathF.Max(1e-6f, max - min);
            int large = Math.Clamp((int)Math.Round((double)visible / total * ScrollResolution), 1, ScrollResolution);
            bar.Minimum = 0;
            bar.Maximum = ScrollResolution;
            bar.LargeChange = large;
            bar.SmallChange = Math.Max(1, large / 10);
            int highest = ScrollResolution - large + 1; // det största värde en rullningslist kan få
            bar.Value = Math.Clamp((int)Math.Round(((double)center - visible / 2.0 - min) / total * ScrollResolution), 0, Math.Max(0, highest));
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
                return (float)(min + bar.Value / (double)ScrollResolution * ((double)max - min) + size / 2.0);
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
            showInsideMenuItem.Checked = false; // inuti, utanför och vinklar visas bara när man väljer det
            showOutsideMenuItem.Checked = false;
            showAngleMenuItem.Checked = false;
            _updatingControls = false;
            UpdateVisibleTypes();

            sceneView.Scene = scene;
            // Vyn som den var när scenen sparades; en ny scen eller en äldre fil visas som vanligt, hela scenen.
            if (scene.Camera is { } camera)
            {
                sceneView.Camera = camera;
                UpdateViewMenuChecks();
            }
            ClearViewUndo(); // den förra scenens vyer går inte att ångra till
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
            if (showAngleMenuItem.Checked) visible.Add(SceneConstraintType.Angle);
            sceneView.Invalidate();
        }

        private bool TryOpen(string path)
        {
            try
            {
                // Ett test av den förra scenen avslutas innan den nya läses in.
                EndSceneTest();
                // Scenens egen Verlet tas bort medan scenen redigeras; Save lägger tillbaka den.
                var scene = Scene.Load(path);
                // En fil som sparades innan rörelsen blev en constraint, före 19 december, har rörelsen i fältet "motion".
                var motion = MotionConstraints.In(scene).Any() ? null : SceneMotion.ReadFrom(path);
                SceneRoot.Detach(scene);
                var turned = AlignOpenedBody(scene, motion);
                var ring = AddMissingEnclosing(scene, motion);
                // Den gamla rörelsen blir en rörelse-constraint på kroppens omslutande Verlet.
                SceneConstraint? converted = null;
                if (motion != null)
                    converted = AddMotionConstraint(scene, motion, motion.Joints.GroupBy(j => j.Name).ToDictionary(g => g.Key, g => g.First().Verlet));
                SetScene(scene, path); // de omslutande Verlets får här sin plats och radie efter de vridna lederna
                var notes = new List<string>();
                if (converted != null)
                    notes.Add($"rörelsen är nu en constraint på kroppens omslutande Verlet, Verlet {converted.A}");
                else if (motion != null)
                    notes.Add("rörelsen kunde inte kopplas till kroppen, eftersom dess rot inte finns eller inte ligger i en omslutande Verlet, och sparas inte");
                if (turned != null) System.Diagnostics.Debug.WriteLine($"Open, {Path.GetFileName(path)}: {motion!.AlignReport}");
                if (turned is { } degrees)
                    notes.Add($"rörelsen är vriden {degrees:0.#}° runt Y-axeln, så att kroppen går i x-led, och lagd i z = 0 ({motion!.AlignReport})");
                if (ring != null)
                    notes.Add($"kroppens leder ligger nu i en ny omslutande Verlet, Verlet {ring.Id}");
                if (notes.Count > 0)
                {
                    sceneView.SetStatusMessage($"{Path.GetFileName(path)} är sparad med en äldre version: {string.Join("; ", notes)}. Spara för att behålla det.");
                    _dirty = true;
                    UpdateTitleAndStatus();
                }
                var missing = scene.Textured().Select(t => t.Texture).OfType<string>().Distinct().Where(t => SceneTexture.Get(t) == null).ToList();
                if (missing.Count > 0 && notes.Count == 0)
                    sceneView.SetStatusMessage($"{missing.Count} texturer kunde inte läsas, och det som har dem ritas med sin vanliga färg: {string.Join(", ", missing)}");
                // En äldre fil kan ha sparade testfönster ("tests"); de finns inte längre och läses inte in.
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
            {
                MessageBox.Show(this, $"Kunde inte öppna {Path.GetFileName(path)}:\n\n{ex.Message}",
                                "Öppna scen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        /// <summary>
        /// En fil som sparades innan Import Motion vred rörelsen till x-led, före 19 december, har kroppen i rörelsefilens
        /// egen riktning, ofta längs z, så att den går rakt mot betraktaren i editorns 2D-vy. Då vrids rörelsen som vid
        /// Import Motion, med <see cref="SceneMotion.AlignWalkWithX"/>, och kroppens leder lika mycket kring rot-Verleten,
        /// och alla läggs i z = 0. Returnerar vridningen i grader, eller null om rörelsen redan ligger i planet eller
        /// inte alla leder finns.
        /// </summary>
        private static float? AlignOpenedBody(Scene scene, SceneMotion? motion)
        {
            if (motion is not { Planar: false, Joints.Count: > 0 }) return null;
            var root = motion.Joints.FirstOrDefault(j => j.Name == SceneMotion.RootName) is { } r ? scene.Find(r.Verlet) : null;
            var verlets = motion.Joints.Select(j => scene.Find(j.Verlet)).ToList();
            if (root == null || verlets.Any(v => v == null)) return null;

            // Kroppen byggs om som vid Import Motion, ur första bildrutan i den vridna, platta rörelsen: varje led på
            // sin plats räknat från roten, som står kvar där den stod men i z = 0. Fasta avstånd mellan lederna får
            // de nya längderna och vinklarna nya gränser, ur rörelsens alla bildrutor i planet; de gamla kom från
            // ställningen i 3D och skulle annars dra kroppen ur form.
            motion.AlignWalkWithX();
            var ids = motion.Joints.GroupBy(j => j.Name).ToDictionary(g => g.Key, g => g.First().Verlet);
            var pose = motion.JointPositions(0);
            if (!pose.TryGetValue(SceneMotion.RootName, out var poseRoot)) return null;
            float scale = (float)motion.Scale;
            var rootAt = new System.Numerics.Vector3(root.X, root.Y, 0f);
            foreach (var (name, id) in ids)
                if (pose.TryGetValue(name, out var p) && scene.Find(id) is { } v)
                    v.Position = rootAt + (p - poseRoot) * scale;

            var body = ids.Values.ToHashSet();
            foreach (var c in scene.Constraints.Where(c => c.Type == SceneConstraintType.Distance && body.Contains(c.A) && body.Contains(c.B)))
                c.Distance = MathF.Max(0.001f, System.Numerics.Vector3.Distance(scene.Find(c.A)!.Position, scene.Find(c.B)!.Position));
            scene.Constraints.RemoveAll(c => c.Type == SceneConstraintType.Angle && c.Joint is int j && body.Contains(j));
            TestScene.AddAnglesTo(scene, motion.JointAngles().Where(a => ids.ContainsKey(a.A) && ids.ContainsKey(a.Joint) && ids.ContainsKey(a.B)
                                                                       && (a.Twist is not { } t || (ids.ContainsKey(t.Origin) && ids.ContainsKey(t.Left) && ids.ContainsKey(t.Right)))).ToList(), ids);
            return (float)(motion.Heading * 180.0 / Math.PI);
        }

        /// <summary>
        /// En fil som sparades innan File > Import Motion lade kroppen i en omslutande Verlet, före 15 december, har
        /// kroppens leder lösa på översta nivån; den ring som omslöt dem i filen var scenens egen, som
        /// <see cref="SceneRoot.Detach"/> just har tagit bort. Då läggs lederna i en ny omslutande Verlet, som vid Import
        /// Motion: den minsta ringen runt dem, med kroppens massa, som var och en har en constraint inuti mot och som hålls
        /// så liten som möjligt. Lederna är de Verlets som rörelsens leder pekar på. Det görs bara när alla finns och
        /// ingen av dem redan ligger i en annan Verlet. Returnerar den nya Verleten, eller null om inget behövdes.
        /// </summary>
        private static SceneVerlet? AddMissingEnclosing(Scene scene, SceneMotion? motion)
        {
            if (motion?.Joints is not { Count: > 0 } joints) return null;
            var ids = joints.Select(j => j.Verlet).Distinct().ToList();
            var verlets = ids.Select(scene.Find).ToList();
            if (verlets.Any(v => v == null || v.Parent != null || v.Enclosing)) return null;
            return TestScene.AddEnclosing(scene, ids, MotionTotalMass);
        }

        private void OpenWithDialog()
        {
            if (!ConfirmDiscard()) return;
            using var dialog = new OpenFileDialog { Filter = SceneFileFilter, Title = "Öppna scen", InitialDirectory = DataFolder.Find(DataFolder.Scenes) ?? "" };
            if (dialog.ShowDialog(this) == DialogResult.OK)
                TryOpen(dialog.FileName);
        }

        /// <summary>Radien på en led och den sammanlagda massan för hela skelettet; se MotionBody.</summary>
        private const float MotionJointRadius = MotionBody.JointRadius, MotionTotalMass = MotionBody.TotalMass;

        /// <summary>
        /// File > Import Motion: väljer en rörelse (amc), t.ex. från CMU-databasen i mappen MotionData. Skelettet
        /// (asf) hittas i samma mapp, se <see cref="FindSkeletonFor"/>, och frågas efter bara om det inte finns där.
        /// Skelettets ställning i första bildrutan blir Verlets och constraints: varje led en Verlet och varje
        /// ben en constraint för fast avstånd med benets längd. Det skalas till meter med skelettfilens
        /// längdenhet och ställs på y = 0 vid origo. Rörelsedatan sparas sedan med scenen, så att gången kan spelas upp senare.
        ///
        /// Kroppen läses in i huvudfönstret, utan något testfönster, och läggs i en ny omslutande Verlet, den minsta
        /// ringen runt alla dess leder, som var och en har en constraint inuti mot den; ringen hålls sedan så liten som
        /// möjligt. Är en Verlet markerad läggs ringen inuti den, mitt i den, annars ligger kroppen fristående. Se
        /// <see cref="SceneView.AddSkeleton"/>. Test > Iterate simulerar den i huvudfönstret.
        /// </summary>
        private void ImportMotionWithDialog()
        {
            // Bara rörelsen väljs; skelettet hittas i samma mapp, och frågas efter bara om det inte finns där.
            string? amc = AskForMotionFile("amc", "Importera rörelse: välj rörelsen (amc)", DataFolder.Find(DataFolder.Motions) ?? "");
            if (amc == null) return;
            string? asf = FindSkeletonFor(amc)
                ?? AskForMotionFile("asf", $"Hittade inget skelett till {Path.GetFileName(amc)}: välj skelettet (asf)",
                                    Path.GetDirectoryName(amc) ?? "");
            if (asf == null) return;

            if (LoadMotionBody(asf, amc, "Import Motion") is not { } body) return;
            var motion = body.Motion;
            var ids = sceneView.AddSkeleton(body.Joints, body.Bones, body.Braces, body.Angles, MotionJointRadius, body.JointMass,
                                            MotionTotalMass, Path.GetFileName(amc), sceneView.SelectedVerlet);

            // Rörelsen blir en constraint på kroppens omslutande Verlet, som sparas med scenen; varje kropp har sin egen.
            AddMotionConstraint(_scene, motion, ids);
            MarkDirty();
            // Rotens x och z i första och sista bildrutan, före och efter vridningen till x-led; se SceneMotion.AlignReport.
            sceneView.SetStatusMessage($"{sceneView.StatusMessage} {motion.AlignReport}");
            System.Diagnostics.Debug.WriteLine($"Import Motion, {Path.GetFileName(amc)}: {motion.AlignReport}");
        }

        /// <summary>
        /// Läser skelettet och rörelsen, eller bara skelettet i viloställning om <paramref name="amc"/> är null, och bygger kroppen av dem, skalad till meter och ställd på
        /// y = 0 vid origo. Går det inte visas varför, med rubriken <paramref name="caption"/>, och null returneras.
        /// </summary>
        private MotionBody? LoadMotionBody(string asf, string? amc, string caption)
        {
            SceneMotion motion;
            try
            {
                motion = amc == null ? SceneMotion.LoadRestPose(asf) : SceneMotion.Load(asf, amc);
                // Editorn och testet är i 2D: rörelsen vrids så att kroppen går åt höger, längs x, och läggs i z = 0.
                motion.AlignWalkWithX();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or FormatException)
            {
                MessageBox.Show(this, $"Kunde inte läsa rörelsen:\n\n{ex.Message}", caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }

            // Ställningen i första bildrutan, skalad till meter och ställd på y = 0 vid origo; se MotionBody.FromMotion.
            try
            {
                return MotionBody.FromMotion(motion) with
                {
                    SkeletonPath = Path.GetFullPath(asf),
                    MotionPath = amc == null ? null : Path.GetFullPath(amc),
                };
            }
            catch (InvalidDataException ex)
            {
                MessageBox.Show(this, ex.Message, caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
        }

        /// <summary>Scenen i VerletData vars kropp är förebilden för File > Retargeting.</summary>
        private const string RetargetingModel = "Human.json";

        /// <summary>
        /// File > Retargeting: gör om den markerade kroppen så att den ser ut som den i <see cref="RetargetingModel"/>, se
        /// <see cref="SceneView.Retarget"/>. Finns inte filen i VerletData får man välja en annan scen med en kropp.
        /// </summary>
        private void Retarget()
        {
            string folder = DataFolder.Find(DataFolder.Scenes) ?? "", path = Path.Combine(folder, RetargetingModel);
            if (!File.Exists(path))
            {
                using var ask = new OpenFileDialog { Filter = SceneFileFilter, Title = $"{RetargetingModel} finns inte: välj scenen med kroppen som är förebild", InitialDirectory = folder };
                if (ask.ShowDialog(this) != DialogResult.OK) return;
                path = ask.FileName;
            }
            Scene model;
            try
            {
                model = Scene.Load(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                MessageBox.Show(this, $"Kunde inte läsa {Path.GetFileName(path)}:\n\n{ex.Message}", "Retargeting", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            sceneView.Retarget(model, Path.GetFileNameWithoutExtension(path));
        }

        /// <summary>Frågar efter en fil med ändelsen <paramref name="extension"/>. Null om användaren avbryter.</summary>
        private string? AskForMotionFile(string extension, string title, string directory)
        {
            using var ask = new OpenFileDialog
            {
                Filter = $"{extension.ToUpperInvariant()}-filer (*.{extension})|*.{extension}|Alla filer (*.*)|*.*",
                Title = title,
                InitialDirectory = directory
            };
            return ask.ShowDialog(this) == DialogResult.OK ? ask.FileName : null;
        }

        /// <summary>Verlet > Import: väljer en scenfil och lägger till dess Verlets och constraints i den öppna scenen.</summary>
        private void ImportWithDialog()
        {
            using var dialog = new OpenFileDialog { Filter = SceneFileFilter, Title = "Importera Verlets från scen", InitialDirectory = DataFolder.Find(DataFolder.Scenes) ?? "" };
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
                InitialDirectory = Path.GetDirectoryName(_path) ?? DataFolder.Find(DataFolder.Scenes) ?? "",
                FileName = _path != null ? Path.GetFileName(_path) : "scen.json"
            };
            return dialog.ShowDialog(this) == DialogResult.OK && SaveTo(dialog.FileName);
        }

        private bool SaveTo(string path)
        {
            try
            {
                // Rörelserna är constraints i scenen och sparas med den, liksom vyns zoom, position och vridning.
                _scene.Camera = sceneView.Camera;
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
                                         "Verlet Editor", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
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

        // I OnLoad och inte i konstruktorn, eftersom formuläret skalas om för skärmens DPI först efter konstruktorn,
        // och den sparade bredden är i skärmpixlar.
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            RestoreSplitter();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            _settings.PropertyPanelWidth = mainSplit.Panel2.Width;
            _settings.Save();
        }

        /// <summary>
        /// Avskiljaren mellan ritfönstret och egenskapsfönstret får tillbaka sitt läge från förra körningen. Den högra
        /// kolumnen har fast bredd (FixedPanel.Panel2), så det är dess bredd som sparas och inte avskiljarens avstånd
        /// från vänsterkanten, som ändras när fönstret maximeras.
        /// </summary>
        private void RestoreSplitter()
        {
            if (_settings.PropertyPanelWidth is not int width) return;
            int max = mainSplit.Width - mainSplit.SplitterWidth - mainSplit.Panel2MinSize;
            if (max < mainSplit.Panel1MinSize) return;
            mainSplit.SplitterDistance = Math.Clamp(mainSplit.Width - mainSplit.SplitterWidth - width, mainSplit.Panel1MinSize, max);
        }

        private void UpdateTitleAndStatus()
        {
            string name = _path != null ? Path.GetFileName(_path) : "Namnlös";
            Text = $"Verlet Editor – {name}{(_dirty ? " *" : "")}";

            int pinnedCount = _scene.Verlets.Count(v => v.Pinned);
            string counts = $"{_scene.Verlets.Count} Verlets ({pinnedCount} pinned)   ·   {_scene.Constraints.Count} constraints";
            _statusText = sceneView.StatusMessage.Length > 0 ? $"{counts}   ·   {sceneView.StatusMessage}" : counts;
            // Ett långt meddelande får inte plats i statusraden; hela texten syns när muspekaren hålls över den.
            statusLabel.ToolTipText = _statusText.Replace("   ·   ", "\n").Replace(". ", ".\n");
            FitStatusLabel();
        }

        // Hela statustexten; statusLabel visar den avkortad till sin bredd.
        private string _statusText = "";

        /// <summary>
        /// Ger statustexten den bredd som blir över i statusraden när de andra delarna, musens position, bilder per sekund, zoomtexten och zoomreglaget,
        /// har fått sin plats, och kortar av texten med "…" om den inte får plats. Statustexten kan därför aldrig
        /// knuffa undan eller täcka reglaget.
        /// </summary>
        private void FitStatusLabel()
        {
            int others = 0;
            // Den önskade bredden och inte den nuvarande, som kan vara gammal, och även för delar som statusraden har
            // gömt för att de inte fick plats.
            foreach (ToolStripItem item in statusStrip.Items)
            {
                if (item == statusLabel) continue;
                int itemWidth = item.AutoSize ? item.GetPreferredSize(Size.Empty).Width : item.Width;
                others += itemWidth + item.Margin.Horizontal;
            }
            int grip = statusStrip.SizingGrip ? statusStrip.SizeGripBounds.Width : 0;
            int width = Math.Max(0, statusStrip.DisplayRectangle.Width - grip - others - statusLabel.Margin.Horizontal - 2);

            statusLabel.Size = new Size(width, statusLabel.Height);
            statusLabel.Text = Ellipsize(_statusText, statusLabel.Font, width - statusLabel.Padding.Horizontal - 8);
        }

        /// <summary>Texten som den är om den får plats på bredden, annars så lång början av den som får plats, följd av "…".</summary>
        private static string Ellipsize(string text, Font font, int width)
        {
            static int Measure(string s, Font f) => TextRenderer.MeasureText(s, f, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
            if (Measure(text, font) <= width) return text;

            // Den längsta början som får plats tillsammans med "…".
            int lo = 0, hi = text.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (Measure(text[..mid].TrimEnd() + "…", font) <= width) lo = mid;
                else hi = mid - 1;
            }
            return lo == 0 ? "" : text[..lo].TrimEnd() + "…";
        }

        /// <summary>Raderna i Constraint > Select, en för varje typ.</summary>
        private (ToolStripMenuItem item, SceneConstraintType type)[] SelectTypeItems() =>
        [
            (selectDistanceMenuItem, SceneConstraintType.Distance), (selectInsideMenuItem, SceneConstraintType.Inside),
            (selectOutsideMenuItem, SceneConstraintType.Outside), (selectAngleMenuItem, SceneConstraintType.Angle),
            (selectMotionMenuItem, SceneConstraintType.Motion)
        ];

        /// <summary>Remove går bara att välja när en Verlet respektive en constraint är markerad.</summary>
        private void UpdateMenus()
        {
            undoViewMenuItem.Enabled = _viewUndo.Count > 0;
            retargetingMenuItem.Enabled = MotionConstraints.In(_scene).Any();
            originViewMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            removeVerletMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            duplicateVerletMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            cutVerletMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            copyVerletMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            pasteVerletMenuItem.Enabled = sceneView.CanPaste;
            selectAllVerletsMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0; // gäller det som är inuti de markerade
            deselectAllVerletsMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            deselectAllConstraintsMenuItem.Enabled = sceneView.SelectedConstraints.Count > 0;
            removeConstraintMenuItem.Enabled = sceneView.SelectedConstraints.Count > 0;
            selectAllConstraintsMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            // En typ går att välja när den finns inom den markerade Verleten.
            selectConstraintsMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            var typesWithin = sceneView.ConstraintsWithinSelected().Select(c => c.Type).ToHashSet();
            foreach (var (item, type) in SelectTypeItems()) item.Enabled = typesWithin.Contains(type);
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
            UpdateVerletTree();
            UpdateMenus();
            UpdateTitleAndStatus();
        }

        // ---- Egenskapsfönstret ----

        /// <summary>Rubriken för en constrainttyp överst i egenskapsfönstret, med samma namn som i menyerna.</summary>
        private static string HeadingOf(SceneConstraintType type) => type switch
        {
            SceneConstraintType.Distance => "Fixed",
            SceneConstraintType.Inside => "Inside",
            SceneConstraintType.Outside => "Outside",
            SceneConstraintType.Angle => "Angle",
            _ => "Motion"
        };

        /// <summary>
        /// Rubriken överst i egenskapsfönstret. För Verlets "Verlet" och id, t.ex. "Verlet 12", eller hur många när de
        /// är flera; id visas här i stället för som en rad bland egenskaperna. För constraints typen, t.ex. "Fixed"
        /// eller "Angle", och hur många när de är flera; inte heller typen är en rad bland egenskaperna. Rubriken döljs
        /// när inget är markerat, och när både Verlets och constraints är markerade, eftersom fönstret då är tomt.
        /// </summary>
        private void UpdatePropertyHeading()
        {
            var verlets = sceneView.SelectedVerlets;
            var constraints = sceneView.SelectedConstraints;
            if (verlets.Count > 0 && constraints.Count == 0)
            {
                propertyHeading.Text = verlets.Count == 1 ? $"Verlet {verlets.First().Id}" : $"Verlets ({verlets.Count} markerade)";
                propertyHeading.Visible = true;
                return;
            }
            if (constraints.Count == 0 || verlets.Count > 0)
            {
                propertyHeading.Visible = false;
                return;
            }
            var types = constraints.Select(c => c.Type).Distinct().ToList();
            string name = types.Count == 1 ? HeadingOf(types[0]) : "Flera typer";
            propertyHeading.Text = constraints.Count == 1 ? name : $"{name} ({constraints.Count} markerade)";
            propertyHeading.Visible = true;
        }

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
            UpdatePropertyHeading();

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
                    SceneVerlet v => (object)new VerletProperties(v, sceneView.SetRadius),
                    SceneConstraint { Type: SceneConstraintType.Motion } c => new MotionConstraintProperties(c, ScaleBodyOf, () => CurrentFrameOf(c), () => EnergyOf(c)),
                    SceneConstraint c => new ConstraintProperties(c, several),
                    _ => o
                })
                .ToArray();
            if (selection.Length == 0)
                propertyGrid.SelectedObject = new NewVerletProperties(_newVerlet);
        }

        /// <summary>
        /// En ny skalfaktor för en rörelse i egenskapsfönstret: kroppens omslutande Verlet och allt inuti den skalas med
        /// <paramref name="factor"/>, och därmed rörelsens skala; se SceneComposites.ScaleContents.
        /// </summary>
        private void ScaleBodyOf(SceneConstraint motion, float factor)
        {
            if (_scene.Find(motion.A) is not { } ring) return;
            ring.Radius *= factor;
            sceneView.ScaleContents(ring, factor);
        }

        /// <summary>
        /// Något ändrades i egenskapsfönstret: rita om och markera scenen som ändrad. Ändras bara
        /// egenskaperna för nästa nya Verlet är scenen oförändrad.
        /// </summary>
        private void OnPropertyValueChanged(object? sender, PropertyValueChangedEventArgs e)
        {
            // En ny styrka eller dämpning för en rörelse gäller direkt i ett pågående test, som inte stannar.
            if (_gridSelection is { Length: > 0 } && propertyGrid.SelectedObject is MotionConstraintProperties
                && e.ChangedItem?.PropertyDescriptor?.Name is nameof(MotionConstraintProperties.Strength) or nameof(MotionConstraintProperties.Damping))
            {
                _dirty = true;
                UpdateTitleAndStatus();
                return;
            }
            if (_gridSelection is { Length: > 0 }) MarkDirty();
            sceneView.OnEdited();
            UpdatePanel();
        }

        private void MarkDirty()
        {
            PauseSceneTest(); // en ändring i egenskapsfönstret eller panelen stoppar ett test i huvudfönstret
            _dirty = true;
            UpdateTitleAndStatus();
            propertyGrid.Refresh();
            UpdateVerletTree(); // t.ex. ledernas namn efter Import Motion
        }
    }
}

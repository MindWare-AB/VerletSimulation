namespace VerletEditor
{
    /// <summary>
    /// Editor för scener till VerletSimulation. En scen består bara av Verlets och constraints
    /// mellan dem; de placeras och kopplas ihop i 2D, ovanifrån eller från sidan, och sparas som JSON i en .verlet-fil, se <see cref="SceneFileName"/>.
    /// </summary>
    public partial class EditorForm : Form
    {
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

        // Sant medan menyer och rullningslister sätts från koden, så att det inte skrivs tillbaka.
        private bool _updatingControls;

        // Rullningslisternas upplösning: hela det område man kan rulla över motsvarar så många steg.
        private const int ScrollResolution = 100_000_000;

        // Statusradens text, musens position, bilder per sekund och zoom, som i VerletSimulation.
        private readonly ViewStatusBar _statusBar;

        /// <param name="scenePath">En scenfil att öppna från start, eller null för en tom scen.</param>
        public EditorForm(string? scenePath = null)
        {
            InitializeComponent();

            _statusBar = new ViewStatusBar(statusStrip, () => SceneTestRunning);
            _statusBar.Follow(sceneView, sceneView.WorldAt);
            _statusBar.ZoomChosen += zoom => sceneView.Zoom = zoom;
            // Bakgrunden sätts här och inte i designern, som annars skriver in färgen som ett fast värde.
            sceneView.BackColor = VerletCore.ColorScheme.Background;

            sceneView.NewVerletFactory = () => _newVerlet.CopyProperties();
            sceneView.SelectionChanged += (_, _) => UpdatePanel();
            sceneView.SceneChanged += OnSceneChanged;
            sceneView.StatusMessageChanged += (_, _) => UpdateTitleAndStatus();
            sceneView.ConfirmRemoval = message => MessageBox.Show(this, message, "Ta bort Verlets",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.OK;
            sceneView.ConfirmOuterDistances = message => MessageBox.Show(this, message, "Add Fixed",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.OK;
            sceneView.ErrorReported += (_, message) =>
                MessageBox.Show(this, message, "Verlet Editor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            sceneView.ViewChanged += (_, _) => { UpdateViewControls(); _statusBar.UpdateMousePosition(); };

            InitViewUndo(); // View > Undo; se EditorForm.ViewUndo.cs
            shortcutsMenuItem.Click += (_, _) => ShowShortcuts(); // Help > Keys and Mouse; se EditorForm.Help.cs
            // View > Origo: de markerade Verletarnas mittpunkt till origo, mitt i vyn.
            originViewMenuItem.Click += (_, _) => sceneView.MoveSelectedToOrigin();
            // View > Center: vyn som vid start, utan rotation, med zoom 1 och origo mitt i vyn.
            centerViewMenuItem.Click += (_, _) => sceneView.ResetView();
            // View > Reset: som Center, och dessutom från sidan och med rutnätet rakt.
            resetViewMenuItem.Click += (_, _) => ResetViewAndGrid();
            topViewMenuItem.Click += (_, _) => SetView(EditorView.Top);
            sideViewMenuItem.Click += (_, _) => SetView(EditorView.Side);
            restPoseMenuItem.Click += (_, _) => RestPose();
            // Test > Iterate, Step och Reset View simulerar editorns scen i huvudfönstret; se EditorForm.SceneTest.cs.
            testStepMenuItem.CheckedChanged += (_, _) => ToggleSceneTestStep();
            testResetViewMenuItem.Click += (_, _) => ResetSceneTest();
            testIterateMenuItem.Click += (_, _) => StartSceneTest();
            InitSceneTest();
            show3DMenuItem.CheckedChanged += (_, _) => sceneView.Show3D = show3DMenuItem.Checked;
            showGrid2DMenuItem.CheckedChanged += (_, _) => sceneView.ShowPlaneGrid = showGrid2DMenuItem.Checked;
            showGridMenuItem.CheckedChanged += (_, _) => sceneView.ShowSphereGrids = showGridMenuItem.Checked;
            showDirectionMenuItem.CheckedChanged += (_, _) => sceneView.ShowDirection = showDirectionMenuItem.Checked;
            showDistanceMenuItem.CheckedChanged += (_, _) => UpdateVisibleTypes();
            showInsideMenuItem.CheckedChanged += (_, _) => UpdateVisibleTypes();
            showOutsideMenuItem.CheckedChanged += (_, _) => UpdateVisibleTypes();
            showAngleMenuItem.CheckedChanged += (_, _) => UpdateVisibleTypes();
            showSurfaceMenuItem.CheckedChanged += (_, _) => UpdateVisibleTypes();
            showVolumeMenuItem.CheckedChanged += (_, _) => UpdateVisibleTypes();
            hScrollBar.ValueChanged += (_, _) => ApplyScroll();
            vScrollBar.ValueChanged += (_, _) => ApplyScroll();
            propertyGrid.PropertyValueChanged += OnPropertyValueChanged;
            InitVerletTree(); // trädet med Verlet-hierarkin under egenskapsfönstret; se EditorForm.VerletTree.cs

            // En tom scen avslutar ett test i huvudfönstret och glömmer dess sparade läge, som vid Open.
            newMenuItem.Click += (_, _) => { if (ConfirmDiscard()) { EndSceneTest(); SetScene(new Scene(), null); } };
            openMenuItem.Click += (_, _) => OpenWithDialog();
            reopenMenuItem.Click += (_, _) => Reopen();
            saveMenuItem.Click += (_, _) => Save();
            saveAsMenuItem.Click += (_, _) => SaveAs();
            exitMenuItem.Click += (_, _) => Close();

            addVerletMenuItem.Click += (_, _) => sceneView.BeginAddVerlet();
            addFromFileMenuItem.Click += (_, _) => AddFromFileWithDialog();
            removeVerletMenuItem.Click += (_, _) => sceneView.DeleteSelected(verlets: true, constraints: false, surfaces: false, volumes: false);
            duplicateVerletMenuItem.Click += (_, _) => sceneView.DuplicateSelected();
            // Tangenterna Ctrl+X, Ctrl+C och Ctrl+V hanteras av vyn, se SceneMouseInput.
            cutVerletMenuItem.Click += (_, _) => sceneView.CutSelected();
            copyVerletMenuItem.Click += (_, _) => sceneView.CopySelected();
            pasteVerletMenuItem.Click += (_, _) => sceneView.Paste();
            verletMenu.DropDownOpening += (_, _) => UpdateMenus(); // Ctrl+C ändrar urklippet men inte scenen
            resizeVerletMenuItem.Click += (_, _) => sceneView.ResizeSelected();
            renumberVerletsMenuItem.Click += (_, _) => sceneView.RenumberVerlets();
            renumberConstraintsMenuItem.Click += (_, _) => sceneView.RenumberConstraints();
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
            sceneView.ConstraintAdded += (_, type) => ShowType(type);
            sceneView.FigureAdded += (_, figure) => { if (figure.IsVolume) showVolumeMenuItem.Checked = true; };
            addDistanceMenuItem.Click += (_, _) => sceneView.AddConstraint(SceneConstraintType.Distance);
            addInsideMenuItem.Click += (_, _) => sceneView.AddConstraint(SceneConstraintType.Inside);
            addOutsideMenuItem.Click += (_, _) => sceneView.AddConstraint(SceneConstraintType.Outside);
            addAngleMenuItem.Click += (_, _) => sceneView.AddConstraint(SceneConstraintType.Angle);
            addSurfaceConstraintMenuItem.Click += (_, _) => sceneView.AddConstraint(SceneConstraintType.Surface);
            addVolumeInsideMenuItem.Click += (_, _) => sceneView.AddConstraint(SceneConstraintType.VolumeInside);
            addVolumeOutsideMenuItem.Click += (_, _) => sceneView.AddConstraint(SceneConstraintType.VolumeOutside);
            removeConstraintMenuItem.Click += (_, _) => sceneView.DeleteSelected(verlets: false, constraints: true, surfaces: false, volumes: false);
            addSurfaceMenuItem.Click += (_, _) => sceneView.AddFigure(volume: false);
            removeSurfaceMenuItem.Click += (_, _) => sceneView.DeleteSelected(verlets: false, constraints: false, surfaces: true, volumes: false);
            selectAllSurfacesMenuItem.Click += (_, _) => sceneView.SelectAllFigures(volumes: false);
            deselectAllSurfacesMenuItem.Click += (_, _) => sceneView.DeselectAllFigures(volumes: false);
            surfaceMenu.DropDownOpening += (_, _) => UpdateMenus();
            addVolumeMenuItem.Click += (_, _) => sceneView.AddFigure(volume: true);
            removeVolumeMenuItem.Click += (_, _) => sceneView.DeleteSelected(verlets: false, constraints: false, surfaces: false, volumes: true);
            selectAllVolumesMenuItem.Click += (_, _) => sceneView.SelectAllFigures(volumes: true);
            deselectAllVolumesMenuItem.Click += (_, _) => sceneView.DeselectAllFigures(volumes: true);
            volumeMenu.DropDownOpening += (_, _) => UpdateMenus();
            verletMenu.DropDownOpening += (_, _) => UpdateMenus();
            constraintMenu.DropDownOpening += (_, _) => UpdateMenus();
            viewMenu.DropDownOpening += (_, _) => UpdateMenus();

            SetScene(new Scene(), null);
            if (scenePath != null) TryOpen(scenePath);
        }

        /// <summary>Constraint > Iterate Settings: ändrar största antal varv, toleransen och kryssrutorna för Iterate.</summary>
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
            MotionConstraints.AddTo(_scene, body.Motion, ids);
            MarkDirty();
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
                _statusBar.ShowZoom(sceneView.Zoom);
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
            _saveAsNew = false;
            _dirty = false;

            // Väldigt många constraints av en typ (t.ex. utanför mellan alla par i en öppnad scen) döljs från start.
            _updatingControls = true;
            showDistanceMenuItem.Checked = Count(SceneConstraintType.Distance) <= MaxShownPerType;
            showInsideMenuItem.Checked = false; // inuti, utanför och vinklar visas bara när man väljer det
            showOutsideMenuItem.Checked = false;
            showAngleMenuItem.Checked = false;
            showSurfaceMenuItem.Checked = false;
            showVolumeMenuItem.Checked = false; // volymerna själva och strecken mot dem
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

        /// <summary>Bockar i View > Show för typen, så att en constraint som just har lagts till syns. Är den redan ikryssad händer inget.</summary>
        private void ShowType(SceneConstraintType type)
        {
            var item = type switch
            {
                SceneConstraintType.Distance => showDistanceMenuItem,
                SceneConstraintType.Inside => showInsideMenuItem,
                SceneConstraintType.Outside => showOutsideMenuItem,
                SceneConstraintType.Angle => showAngleMenuItem,
                SceneConstraintType.Surface => showSurfaceMenuItem,
                SceneConstraintType.VolumeInside or SceneConstraintType.VolumeOutside => showVolumeMenuItem,
                _ => null
            };
            if (item != null) item.Checked = true;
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
            if (showSurfaceMenuItem.Checked) visible.Add(SceneConstraintType.Surface);
            if (showVolumeMenuItem.Checked) visible.UnionWith([SceneConstraintType.VolumeInside, SceneConstraintType.VolumeOutside]);
            sceneView.ShowVolumes = showVolumeMenuItem.Checked;
            sceneView.Invalidate();
        }

        private bool TryOpen(string path)
        {
            try
            {
                // Ett test av den förra scenen avslutas innan den nya läses in.
                EndSceneTest();
                // Scenens egen Verlet tas bort medan scenen redigeras; Save lägger tillbaka den. En äldre fil görs om till dagens form.
                var (scene, motion, turned, ring, converted, fromSimulation) = EditorSceneFile.Load(path);
                RememberLastScene(path);
                SetScene(scene, path); // de omslutande Verlets får här sin plats och radie efter de vridna lederna
                _saveAsNew = fromSimulation || SceneFileName.IsOld(path);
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
                var lost = scene.Verlets.Select(v => v.SharedFrom).OfType<string>().Distinct().Where(n => SharedVerlets.FileOf(n) == null).ToList();
                if (lost.Count > 0 && notes.Count == 0)
                    sceneView.SetStatusMessage($"Den gemensamma filen {string.Join(", ", lost)} finns inte, så scenens egen kopia används.");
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
        /// File > Reopen: öppnar den senast öppnade eller sparade filen, även efter en omstart. Är den redan öppen läses den in igen från disken.
        /// </summary>
        private void Reopen()
        {
            if (_settings.LastScene is { } path && ConfirmDiscard()) TryOpen(path);
        }

        private void RememberLastScene(string path)
        {
            path = Path.GetFullPath(path);
            if (path == _settings.LastScene) return;
            _settings.LastScene = path;
            _settings.Save();
        }

        private void OpenWithDialog()
        {
            if (!ConfirmDiscard()) return;
            using var dialog = new OpenFileDialog { Filter = SceneFileName.OpenFilter, Title = "Öppna scen", InitialDirectory = DataFolder.Find(DataFolder.EditorScenes) ?? "" };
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
            MotionConstraints.AddTo(_scene, motion, ids);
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
                // Rörelsen vrids så att kroppen går åt höger, längs x. Den behåller djupet, så att den syns rätt i 3D.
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

        /// <summary>Scenen i Data/VerletEditor vars kropp är förebilden för File > Retargeting.</summary>
        private const string RetargetingModel = "Human";

        /// <summary>
        /// File > Retargeting: gör om den markerade kroppen så att den ser ut som den i <see cref="RetargetingModel"/>, se
        /// <see cref="SceneView.Retarget"/>. Finns inte filen i Data/VerletEditor eller en mapp i den får man välja en annan scen med en kropp.
        /// </summary>
        private void Retarget()
        {
            string folder = DataFolder.Find(DataFolder.EditorScenes) ?? "", path = SceneFileName.In(folder, RetargetingModel);
            if (!File.Exists(path) && folder != ""
                && Directory.EnumerateFiles(folder, Path.GetFileName(path), SearchOption.AllDirectories).FirstOrDefault() is { } found) path = found;
            if (!File.Exists(path))
            {
                using var ask = new OpenFileDialog { Filter = SceneFileName.OpenFilter, Title = $"{Path.GetFileName(path)} finns inte: välj scenen med kroppen som är förebild", InitialDirectory = folder };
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
            if (AskForScene("Importera Verlets från scen") is var (imported, path)) sceneView.ImportScene(imported, Path.GetFileName(path));
        }

        /// <summary>Verlet > Add...: väljer en scenfil och lägger till dess Verlets inuti den markerade Verleten.</summary>
        private void AddFromFileWithDialog()
        {
            string where = sceneView.SelectedVerlet is { } selected ? $" i Verlet {selected.Id}" : "";
            if (AskForScene($"Lägg till från fil{where}") is var (source, path)) sceneView.AddFromFile(source, path);
        }

        /// <summary>Frågar efter en scenfil och läser den. Null om användaren avbryter eller filen inte går att läsa.</summary>
        private (Scene scene, string path)? AskForScene(string title)
        {
            using var dialog = new OpenFileDialog { Filter = SceneFileName.OpenFilter, Title = title, InitialDirectory = DataFolder.Find(DataFolder.EditorScenes) ?? "" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return null;
            try
            {
                return (Scene.Load(dialog.FileName), dialog.FileName);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                MessageBox.Show(this, $"Kunde inte läsa {Path.GetFileName(dialog.FileName)}:\n\n{ex.Message}",
                                title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
        }

        // Om Save ska fråga efter namnet fast scenen har en fil: för en av VerletSimulations filer, så att simuleringens läge, som
        // editorn inte sparar, inte skrivs över i misstag, och för en äldre .json-fil, så att den sparas som .verlet.
        private bool _saveAsNew;

        private bool Save() => _path == null || _saveAsNew ? SaveAs() : SaveTo(_path);

        private bool SaveAs()
        {
            using var dialog = SceneFileName.SaveDialog("Spara scen", SceneFileName.Suggest(_path, "scen.verlet"),
                Path.GetDirectoryName(_path) ?? DataFolder.Find(DataFolder.EditorScenes) ?? "");
            return dialog.ShowDialog(this) == DialogResult.OK && SaveTo(dialog.FileName);
        }

        /// <summary>
        /// Har en gemensam Verlet ändrats i scenen frågar Save om den gemensamma filen ska ändras, så att den ändras i alla scener, eller om
        /// den ska bli en egen Verlet här. Annars skulle ändringen försvinna när scenen öppnas igen. False om användaren avbryter.
        /// </summary>
        private bool SaveSharedVerlets(string path)
        {
            foreach (var group in SharedVerlets.Changed(_scene).GroupBy(v => v.SharedFrom!).ToList())
            {
                if (string.Equals(SharedVerlets.FileOf(group.Key), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)) continue; // det är den som sparas
                var changed = sceneView.SelectedVerlet is { } selected && group.Contains(selected) ? selected : group.First();
                var answer = _askAboutShared($"Verlet {changed.Id} är ändrad och kommer från den gemensamma filen {group.Key}.\n\nVill du ändra den i alla scener?\n\n"
                    + "Ja: den gemensamma filen ändras.\nNej: den blir en egen Verlet i den här scenen.");
                if (answer == DialogResult.Cancel) return false;
                if (answer == DialogResult.No) { foreach (var v in group) v.SharedFrom = null; continue; }
                SharedVerlets.SaveShared(_scene, changed);
                // Medan ett test går får de andra i scenen ändringen när den öppnas igen.
                if (group.Key is var name && !SceneTestRunning && !_steppedSinceSnapshot && SharedVerlets.Changed(_scene).Any(v => v.SharedFrom == name)) sceneView.UpdateShared();
            }
            return true;
        }

        // Ett fält, så att ett prov kan svara utan att någon klickar.
        private Func<string, DialogResult> _askAboutShared = text =>
            MessageBox.Show(text, "Gemensam Verlet", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

        private bool SaveTo(string path)
        {
            try
            {
                if (!SaveSharedVerlets(path)) return false;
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
            RememberLastScene(path);
            _saveAsNew = false;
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

            _statusBar.ShowText(_scene, sceneView.StatusMessage);
        }

        /// <summary>Raderna för typerna i Constraint > Select, efter All.</summary>
        private (ToolStripMenuItem item, SceneConstraintType type)[] SelectTypeItems() =>
        [
            (selectDistanceMenuItem, SceneConstraintType.Distance), (selectInsideMenuItem, SceneConstraintType.Inside),
            (selectOutsideMenuItem, SceneConstraintType.Outside), (selectAngleMenuItem, SceneConstraintType.Angle),
            (selectSurfaceConstraintMenuItem, SceneConstraintType.Surface),
            (selectVolumeInsideMenuItem, SceneConstraintType.VolumeInside), (selectVolumeOutsideMenuItem, SceneConstraintType.VolumeOutside),
            (selectMotionMenuItem, SceneConstraintType.Motion)
        ];

        /// <summary>Remove går bara att välja när en Verlet respektive en constraint är markerad.</summary>
        private void UpdateMenus()
        {
            reopenMenuItem.Enabled = File.Exists(_settings.LastScene);
            reopenMenuItem.ToolTipText = _settings.LastScene;
            undoViewMenuItem.Enabled = _viewUndo.Count > 0;
            retargetingMenuItem.Enabled = MotionConstraints.In(_scene).Any();
            originViewMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            removeVerletMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            duplicateVerletMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            resizeVerletMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            cutVerletMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            copyVerletMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            pasteVerletMenuItem.Enabled = sceneView.CanPaste;
            bool selectWithin = sceneView.SelectedVerlets.Count > 0 || sceneView.Selection.RootSelected;
            selectAllVerletsMenuItem.Enabled = selectWithin; // gäller det som är inuti de markerade
            deselectAllVerletsMenuItem.Enabled = sceneView.SelectedVerlets.Count > 0;
            deselectAllConstraintsMenuItem.Enabled = sceneView.SelectedConstraints.Count > 0;
            removeConstraintMenuItem.Enabled = sceneView.SelectedConstraints.Count > 0;
            selectAllConstraintsMenuItem.Enabled = selectWithin;
            // En typ går att välja när den finns inom den markerade Verleten.
            selectConstraintsMenuItem.Enabled = selectWithin;
            var typesWithin = sceneView.ConstraintsWithinSelected().Select(c => c.Type).ToHashSet();
            foreach (var (item, type) in SelectTypeItems()) item.Enabled = typesWithin.Contains(type);
            renumberVerletsMenuItem.Enabled = _scene.Verlets.Count > 0;
            renumberConstraintsMenuItem.Enabled = _scene.Constraints.Count > 0;
            iterateConstraintsMenuItem.Enabled = _scene.Constraints.Count > 0;
            addConstraintMenuItem.Enabled = _scene.Verlets.Count >= 2;
            // Surface > Add och Volume > Add går alltid att välja, och säger vad som saknas om det inte blir någon, se FigureAdding.
            removeSurfaceMenuItem.Enabled = deselectAllSurfacesMenuItem.Enabled = sceneView.SelectedFigures.Any(f => !f.IsVolume);
            selectAllSurfacesMenuItem.Enabled = _scene.Figures.Any(f => !f.IsVolume);
            removeVolumeMenuItem.Enabled = deselectAllVolumesMenuItem.Enabled = sceneView.SelectedFigures.Any(f => f.IsVolume);
            selectAllVolumesMenuItem.Enabled = _scene.Figures.Any(f => f.IsVolume);
        }

        // ---- Markering ----

        /// <summary>
        /// Visar det markerade i egenskapsfönstret och uppdaterar menyerna och statusraden. Utan
        /// markering visar egenskapsfönstret egenskaperna för nästa nya Verlet.
        /// </summary>
        private void UpdatePanel()
        {
            _scene.NumberConstraints(); // nya constraints, och de i en fil från en äldre version, har inget nummer än
            _scene.NumberFigures();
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
            SceneConstraintType.Surface => "Constraint Surface",
            SceneConstraintType.VolumeInside => "Volume Inside",
            SceneConstraintType.VolumeOutside => "Volume Outside",
            _ => "Motion"
        };

        /// <summary>
        /// Rubriken överst i egenskapsfönstret. För Verlets "Verlet" och id, t.ex. "Verlet 12", eller hur många när de
        /// är flera; id visas här i stället för som en rad bland egenskaperna. För constraints typen, t.ex. "Fixed"
        /// eller "Angle", och hur många när de är flera; inte heller typen är en rad bland egenskaperna. Rubriken döljs
        /// när inget är markerat, och när olika sorter, som både Verlets och constraints, är markerade, eftersom fönstret då är tomt.
        /// </summary>
        private void UpdatePropertyHeading()
        {
            var verlets = sceneView.SelectedVerlets;
            var constraints = sceneView.SelectedConstraints;
            var figures = sceneView.SelectedFigures;
            if (sceneView.Selection.RootShown)
            {
                propertyHeading.Text = $"Root (Verlet {SceneRoot.Of(_scene).Id})";
                propertyHeading.Visible = true;
                return;
            }
            if (figures.Count > 0)
            {
                propertyHeading.Text = figures.Count == 1 ? figures[0].Name : $"{SceneFigure.Count(figures)} markerade";
                propertyHeading.Visible = verlets.Count == 0 && constraints.Count == 0;
                return;
            }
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
            propertyHeading.Text = constraints.Count == 1 ? $"{name} {constraints[0].Id}" : $"{name} ({constraints.Count} markerade)";
            propertyHeading.Visible = true;
        }

        // Det egenskapsfönstret visar just nu, för att bara byta objekt när markeringen ändras.
        private object[]? _gridSelection;

        /// <summary>
        /// Visar det markerade i egenskapsfönstret, tillsammans: alla markerade Verlets och alla markerade
        /// constraints, så att en ändring, t.ex. ett nytt avstånd, gäller alla. Är både Verlets och
        /// constraints markerade har de inga egenskaper gemensamt, och fönstret blir tomt.
        /// Är det samma som förut uppdateras bara värdena, t.ex. när en Verlet dras. Root visas, men går inte att ändra.
        /// </summary>
        private void UpdatePropertyGrid()
        {
            object[] selection = sceneView.Selection.RootShown ? [SceneSelection.Root]
                : [.. sceneView.SelectedVerlets, .. sceneView.SelectedConstraints, .. sceneView.SelectedFigures];
            UpdatePropertyHeading();

            if (_gridSelection != null && selection.SequenceEqual(_gridSelection)
                && (propertyGrid.SelectedObject is not RootProperties shown || shown.IsFor(_scene)))
            {
                propertyGrid.Refresh();
                return;
            }

            _gridSelection = selection;
            bool several = sceneView.SelectedConstraints.Count > 1;
            propertyGrid.SelectedObjects = selection
                .Select(o => o switch
                {
                    SceneVerlet v => (object)new VerletProperties(v, sceneView.SetRadius, verlet => TextureFit.ScaleFor(_scene, verlet)),
                    SceneConstraint { Type: SceneConstraintType.Motion } c => new MotionConstraintProperties(c, ScaleBodyOf, () => CurrentFrameOf(c), () => EnergyOf(c)),
                    SceneConstraint c => new ConstraintProperties(c, several),
                    SceneFigure f => new FigureProperties(f),
                    _ when ReferenceEquals(o, SceneSelection.Root) => new RootProperties(_scene),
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

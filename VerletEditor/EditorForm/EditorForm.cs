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

        // Rörelsedata från File > Import Motion, som sparas i scenfilen så att gången kan spelas upp senare.
        private SceneMotion? _motion;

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
            testRestPoseMenuItem.Click += (_, _) => TestRestPose();
            testMotionStrengthMenuItem.Click += (_, _) => ChangeMotionStrength();
            testStepMenuItem.CheckedChanged += (_, _) => ToggleStep();
            testResetViewMenuItem.Click += (_, _) => { foreach (var window in OwnedForms) TestCamera.ResetView(window); };
            testIterateMenuItem.Click += (_, _) => StartTests();
            // Iterate visas som valbar bara när en scen står still, men är annars alltid på så att F6 fungerar.
            testMenu.DropDownOpening += (_, _) => testIterateMenuItem.Enabled = PausedTests().Any();
            testMenu.DropDownClosed += (_, _) => testIterateMenuItem.Enabled = true;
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

            newMenuItem.Click += (_, _) => { if (ConfirmDiscard()) SetScene(new Scene(), null); };
            openMenuItem.Click += (_, _) => OpenWithDialog();
            saveMenuItem.Click += (_, _) => Save();
            saveAsMenuItem.Click += (_, _) => SaveAs();
            exitMenuItem.Click += (_, _) => Close();

            addVerletMenuItem.Click += (_, _) => sceneView.BeginAddVerlet();
            removeVerletMenuItem.Click += (_, _) => sceneView.DeleteSelected(verlets: true, constraints: false);
            duplicateVerletMenuItem.Click += (_, _) => sceneView.DuplicateSelected();
            importVerletsMenuItem.Click += (_, _) => ImportWithDialog();
            importMotionMenuItem.Click += (_, _) => ImportMotionWithDialog();
            deselectAllVerletsMenuItem.Click += (_, _) => sceneView.DeselectAllVerlets();
            deselectAllConstraintsMenuItem.Click += (_, _) => sceneView.DeselectAllConstraints();
            selectAllVerletsMenuItem.Click += (_, _) => sceneView.SelectAllVerlets();
            selectAllConstraintsMenuItem.Click += (_, _) => sceneView.SelectAllConstraints();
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

            int zoomTicks = (int)MathF.Round(MathF.Log2(SceneView.MaxZoom) * ZoomTicksPerDoubling);
            zoomTrackBar.Minimum = -zoomTicks;
            zoomTrackBar.Maximum = zoomTicks;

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

        // ---- Test ----

        /// <summary>
        /// Test > Rest Pose: som testfönstret från File > Import Motion, men med kroppen i skelettets (asf) viloställning, där alla
        /// vinklar är noll, så att det syns om skelettet i sig står rakt.
        /// </summary>
        private void TestRestPose()
        {
            string? asf = AskForMotionFile("asf", "Viloställning: välj skelettet (asf)", FindMotionDataFolder() ?? "");
            if (asf == null) return;
            if (LoadMotionBody(asf, null, "Test") is { } body)
                ShowTest(body, Path.GetFileNameWithoutExtension(asf) + "-rest", $"{Path.GetFileName(asf)}, viloställning");
        }

        /// <summary>
        /// Visar scenen med kroppen, stillastående, i ett simuleringsfönster med namnet <paramref name="title"/>.
        /// <paramref name="sceneJson"/> är scenen som kroppen läggs i, som JSON; utan den används den öppna scenen.
        /// </summary>
        private void ShowTest(MotionBody body, string fileName, string title, string? sceneJson = null)
        {
            Scene scene;
            SceneVerlet bowl;
            Dictionary<string, int> joints;
            string path;
            try
            {
                scene = Scene.FromJson(sceneJson ?? _scene.ToJson());
                bowl = FindBowl(scene, body) ?? AddBowl(scene, body);
                joints = AddBodyAsComposite(scene, body, bowl);
                string folder = Path.Combine(Path.GetTempPath(), "VerletEditor");
                Directory.CreateDirectory(folder);
                path = Path.Combine(folder, fileName + ".json");
                scene.Save(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                MessageBox.Show(this, $"Kunde inte förbereda simuleringen:\n\n{ex.Message}", "Test", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            bool lockRoot = testLockRootMenuItem.Checked;
            var window = new VerletSimulation.FormVerletSimulation(path)
            {
                Running = false,
                Text = $"Test – {title}{(lockRoot ? " – roten låst" : "")}"
            };
            // Kollisioner i två steg, mellan sammansatta Verlets och mellan vanliga; se TestCollisions.
            if (!TestCollisions.Install(window, scene))
                MessageBox.Show(this, "Simuleringen körs utan kollisioner, eftersom de inte gick att lägga till.",
                                "Test", MessageBoxButtons.OK, MessageBoxIcon.Information);
            // Fritt rörlig kamera med piltangenterna och Page Up/Down, och kamerans position i en statusrad; se TestCamera.
            var ring = scene.Find(scene.Find(joints[SceneMotion.RootName])!.Parent!.Value)!;
            TestCamera.Install(window, bowl.Position, bowl.Radius, ring.Position, ring.Radius, BodyCenter(window, scene, joints));
            TestCamera.ShowAngles(window, showAngleMenuItem.Checked);
            PrepareStart(window, scene, joints, bowl);
            if (lockRoot) LockRoot(window, scene, joints);
            DriveTowardsMotion(window, scene, joints, body.Motion);
            RememberTest(window, scene, bowl, body.Motion, lockRoot);
            ShowFrame(window, body.Motion);
            HideBodyRingAndBowl(window, scene, joints, ring, bowl);
            // Över editorns vy men under menyraden, så att Test > Iterate går att nå. F6 fungerar också i fönstret.
            window.WindowState = FormWindowState.Normal;
            window.StartPosition = FormStartPosition.Manual;
            window.Bounds = viewPanel.RectangleToScreen(viewPanel.ClientRectangle);
            window.KeyPreview = true;
            window.KeyDown += (_, e) =>
            {
                if (e.KeyData == Keys.F6) StartTest(window);
                else if (e.KeyData == Keys.F7) TestCamera.ResetView(window);
                else if (e.KeyData == Keys.F9) testStepMenuItem.PerformClick();
                else return;
                e.Handled = true;
            };
            window.Shown += (_, _) => // först då har vyn sin storlek
            {
                LogHeadAndFeet(body, scene, joints, window, bowl);
                CheckStartView(scene, joints, window, bowl, ring);
            };
            window.Show(this);
        }

        /// <summary>Öppna simuleringsfönster från File > Import Motion där scenen står still.</summary>
        private IEnumerable<VerletSimulation.FormVerletSimulation> PausedTests() =>
            OwnedForms.OfType<VerletSimulation.FormVerletSimulation>().Where(w => !w.IsDisposed && !w.Running);

        /// <summary>Test > Iterate: startar simuleringen i de fönster där scenen står still.</summary>
        private void StartTests()
        {
            foreach (var window in PausedTests().ToList()) StartTest(window);
        }

        // Det som ska göras i ett simuleringsfönster precis innan det startas första gången.
        private readonly Dictionary<VerletSimulation.FormVerletSimulation, Action> _beforeStart = [];

        /// <summary>
        /// Startar simuleringen i ett testfönster. Medan Test > Step är aktivt står den i stället kvar, och startas
        /// när Step stängs av.
        /// </summary>
        private void StartTest(VerletSimulation.FormVerletSimulation window)
        {
            if (_beforeStart.Remove(window, out var prepare)) prepare();
            if (testStepMenuItem.Checked) _runAfterStep.Add(window);
            else window.Running = true;
        }

        // ---- Test > Step ----

        // Bildrutan och knappen Next i varje öppet testfönster.
        private readonly Dictionary<VerletSimulation.FormVerletSimulation, TestFrameDisplay> _frameDisplays = [];

        // Testfönster som ska gå igen när Step stängs av: de som gick när det slogs på, och de som har stegats.
        private readonly HashSet<VerletSimulation.FormVerletSimulation> _runAfterStep = [];

        // Per testfönster: simuleringens tillstånd före varje Next, det senaste sist, så att Previous kan backa.
        private readonly Dictionary<VerletSimulation.FormVerletSimulation, List<VerletSimulation.SimulationState>> _stepHistory = [];

        /// <summary>Hur många bildrutor Previous högst kan backa i ett testfönster; de äldsta glöms först.</summary>
        private const int MaxStepHistory = 10_000;

        /// <summary>
        /// Visar bildrutan i rörelsefilen uppe till vänster i testfönstret, och knapparna Previous och Next, som syns medan
        /// Test > Step är aktivt.
        /// </summary>
        private void ShowFrame(VerletSimulation.FormVerletSimulation window, SceneMotion motion)
        {
            if (!_drives.TryGetValue(window, out var drive)) return;
            if (TestFrameDisplay.Install(window, drive, motion, () => PreviousFrame(window), () => NextFrame(window)) is not { } display) return;
            display.Stepping = testStepMenuItem.Checked;
            _frameDisplays[window] = display;
            UpdateCanGoBack(window);
            window.FormClosed += (_, _) =>
            {
                _frameDisplays.Remove(window);
                _runAfterStep.Remove(window);
                _stepHistory.Remove(window);
            };
        }

        /// <summary>
        /// Test > Step: när det slås på pausas alla testfönster och knapparna Previous och Next visas; när det stängs
        /// av döljs knapparna, och de fönster som gick, eller som har stegats, går igen. Historiken för Previous
        /// börjar om varje gång, eftersom simuleringen går vidare utan den emellan.
        /// </summary>
        private void ToggleStep()
        {
            bool stepping = testStepMenuItem.Checked;
            _stepHistory.Clear();
            foreach (var (window, display) in _frameDisplays)
            {
                if (window.IsDisposed) continue;
                display.Stepping = stepping;
                UpdateCanGoBack(window);
                if (stepping && window.Running)
                {
                    _runAfterStep.Add(window);
                    window.Running = false;
                }
            }
            if (stepping) return;
            foreach (var window in _runAfterStep.Where(w => !w.IsDisposed)) window.Running = true;
            _runAfterStep.Clear();
        }

        /// <summary>
        /// Next: stegar simuleringen i ett testfönster fram exakt till början av nästa bildruta i rörelsefilen, med
        /// fysiken som vanligt, och ritar om. Står den mitt i en bildruta stegas resten av den. Har testet inte
        /// startats förbereds det först, som med Test > Iterate.
        /// </summary>
        private void NextFrame(VerletSimulation.FormVerletSimulation window)
        {
            if (window.IsDisposed || TestCamera.FindView(window) is not { Simulation: { } simulation } view) return;
            if (!_drives.TryGetValue(window, out var drive)) return;
            if (_beforeStart.Remove(window, out var prepare)) prepare();
            window.Running = false;
            _runAfterStep.Add(window);

            // Tillståndet före steget sparas, så att Previous kan visa den här bildrutan igen exakt som den var.
            if (!_stepHistory.TryGetValue(window, out var history)) _stepHistory[window] = history = [];
            history.Add(simulation.SaveState());
            if (history.Count > MaxStepHistory) history.RemoveAt(0);

            simulation.Step((float)drive.SecondsToNextFrame);
            UpdateCanGoBack(window);
            view.Invalidate();
        }

        /// <summary>
        /// Previous: backar exakt en bildruta i rörelsefilen i ett testfönster. Efter den första bildrutan kommer
        /// den sista i varvet före, så att man kan stega baklänges genom hela filen, om och om igen, och kroppen
        /// backar längs filens väg.
        ///
        /// Finns ett sparat tillstånd från ett Next återställs det, så att kroppen visas precis som den var i den
        /// bildrutan, och ett nytt Next därifrån räknar fram samma steg igen. Annars, till exempel från första
        /// bildrutan eller efter att alla sparade tillstånd har använts, hoppar den till föregående bildruta med
        /// <see cref="MotionDrive.JumpTo"/>: kroppen flyttas bakåt en bildrutas väg och ställs i filens ställning,
        /// stillastående. Har testet inte startats förbereds det först, som med Next.
        /// </summary>
        private void PreviousFrame(VerletSimulation.FormVerletSimulation window)
        {
            if (window.IsDisposed || TestCamera.FindView(window) is not { Simulation: { } simulation } view) return;
            if (!_drives.TryGetValue(window, out var drive)) return;
            if (_beforeStart.Remove(window, out var prepare)) prepare();
            window.Running = false;
            _runAfterStep.Add(window);

            if (_stepHistory.TryGetValue(window, out var history) && history.Count > 0)
            {
                simulation.RestoreState(history[^1]);
                history.RemoveAt(history.Count - 1);
            }
            else if (drive.FrameCount > 1)
            {
                drive.JumpTo(drive.PlayedFrames - 1);
            }
            UpdateCanGoBack(window);
            view.Invalidate();
        }

        /// <summary>
        /// Previous går att trycka på när det finns ett sparat tillstånd att återställa, eller när rörelsen har mer
        /// än en bildruta, så att det alltid finns en föregående bildruta i filen. I viloställningen finns bara en.
        /// </summary>
        private void UpdateCanGoBack(VerletSimulation.FormVerletSimulation window)
        {
            if (!_frameDisplays.TryGetValue(window, out var display)) return;
            bool saved = _stepHistory.TryGetValue(window, out var history) && history.Count > 0;
            display.CanGoBack = saved || (_drives.TryGetValue(window, out var drive) && drive.FrameCount > 1);
        }

        /// <summary>
        /// När simuleringen startar lyfts kroppen så mycket som behövs för att alla leder ska vara inuti skålen.
        /// Annars skulle skålens constraints trycka in fötterna på ett enda delsteg och skjuta iväg kroppen.
        /// Förra positionen lyfts lika mycket, så att kroppen fortfarande är stillastående.
        /// </summary>
        private void PrepareStart(VerletSimulation.FormVerletSimulation window, Scene scene, Dictionary<string, int> joints, SceneVerlet bowl)
        {
            if (TestCamera.FindView(window) is not { Simulation: { } simulation }) return;
            float reach = bowl.Radius - MotionJointRadius - BowlClearance;
            float lift = 0f;
            foreach (int id in joints.Values)
            {
                var d = scene.Find(id)!.Position - bowl.Position;
                lift = MathF.Max(lift, -MathF.Sqrt(MathF.Max(0f, reach * reach - d.X * d.X - d.Z * d.Z)) - d.Y);
            }
            // Simuleringens Verlets ligger i samma ordning som scenens. Ringen följer lederna av sig själv.
            var body = joints.Values.Select(id => simulation.Verlets[scene.Verlets.FindIndex(v => v.Id == id)]).ToList();
            _beforeStart[window] = () =>
            {
                var up = new System.Numerics.Vector3(0f, lift, 0f);
                foreach (var v in body)
                {
                    v.Position += up;
                    v.PreviousPosition += up;
                }
            };
            window.FormClosed += (_, _) => _beforeStart.Remove(window);
        }

        /// <summary>
        /// Test > Lock Root: gör kroppens rot-Verlet tung i simuleringen, så att varken gravitationen,
        /// constraints eller kollisioner flyttar den. Den stannar då på sin startposition, dit
        /// <see cref="PrepareStart"/> lyfter den tillsammans med resten av kroppen, och resten av kroppen
        /// hänger i den, så att det syns om benen, stagen och vinklarna håller kroppens form.
        /// Scenen i editorn och den tillfälliga scenfilen ändras inte.
        /// </summary>
        private static void LockRoot(VerletSimulation.FormVerletSimulation window, Scene scene, Dictionary<string, int> joints)
        {
            if (TestCamera.FindView(window) is not { Simulation: { } simulation }) return;
            // Simuleringens Verlets ligger i samma ordning som scenens.
            int index = scene.Verlets.FindIndex(v => v.Id == joints[SceneMotion.RootName]);
            if (index < 0 || index >= simulation.Verlets.Count) return;
            var root = simulation.Verlets[index];
            root.IsHeavy = true;
            root.PreviousPosition = root.Position; // stillastående
        }

        /// <summary>
        /// Kroppens mittpunkt i testfönstrets simulering, medelvärdet av alla leder, som kameran följer.
        /// Null om simuleringen inte går att nå. Simuleringens Verlets ligger i samma ordning som scenens.
        /// </summary>
        private static Func<System.Numerics.Vector3>? BodyCenter(VerletSimulation.FormVerletSimulation window, Scene scene, Dictionary<string, int> joints)
        {
            if (TestCamera.FindView(window) is not { Simulation: { } simulation }) return null;
            var body = joints.Values
                .Select(id => scene.Verlets.FindIndex(v => v.Id == id))
                .Where(i => i >= 0 && i < simulation.Verlets.Count)
                .Select(i => simulation.Verlets[i])
                .ToArray();
            if (body.Length == 0) return null;
            return () =>
            {
                var sum = System.Numerics.Vector3.Zero;
                foreach (var v in body) sum += v.Position;
                return sum / body.Length;
            };
        }

        /// <summary>Styrkan för <see cref="MotionDrive"/> i testfönstren; ändras med Test > Motion Strength.</summary>
        private float _motionStrength = MotionDrive.DefaultStrength;

        // Dragningen mot rörelsen i varje öppet testfönster, så att en ny styrka gäller även dem.
        private readonly Dictionary<VerletSimulation.FormVerletSimulation, MotionDrive> _drives = [];

        /// <summary>
        /// Lägger till en <see cref="MotionDrive"/> i testfönstrets simulering, som drar varje led utom roten mot
        /// sin plats i rörelsens aktuella bildruta, räknat från roten. Den löses före alla andra constraints i
        /// varje varv, så att ben, stag, vinklar och kollisioner har sista ordet.
        /// </summary>
        private void DriveTowardsMotion(VerletSimulation.FormVerletSimulation window, Scene scene, Dictionary<string, int> joints, SceneMotion motion)
        {
            if (TestCamera.FindView(window) is not { Simulation: { } simulation }) return;
            // Simuleringens Verlets ligger i samma ordning som scenens.
            Verlet? At(int id)
            {
                int index = scene.Verlets.FindIndex(v => v.Id == id);
                return index >= 0 && index < simulation.Verlets.Count ? simulation.Verlets[index] : null;
            }
            if (At(joints[SceneMotion.RootName]) is not { } root) return;
            var driven = joints.Where(kv => kv.Key != SceneMotion.RootName)
                .Select(kv => (name: kv.Key, verlet: At(kv.Value)))
                .Where(j => j.verlet != null)
                .Select(j => (j.name, j.verlet!))
                .ToList();
            var drive = new MotionDrive(simulation, motion, root, driven) { Strength = _motionStrength };
            simulation.Constraints.Insert(0, drive);
            _drives[window] = drive;
            window.FormClosed += (_, _) => _drives.Remove(window);
        }

        // Det som behövs för att spara ett öppet testfönsters tillstånd med scenen: rörelsen, skålen och Lock Root.
        private readonly Dictionary<VerletSimulation.FormVerletSimulation, (SceneMotion Motion, Verlet? Bowl, SceneVerlet SceneBowl, bool LockRoot)> _tests = [];

        /// <summary>Kommer ihåg ett testfönsters rörelse, skål och Lock Root, så att File > Save kan spara dem.</summary>
        private void RememberTest(VerletSimulation.FormVerletSimulation window, Scene scene, SceneVerlet bowl, SceneMotion motion, bool lockRoot)
        {
            Verlet? simBowl = null;
            if (TestCamera.FindView(window) is { Simulation: { } simulation })
            {
                int index = scene.Verlets.IndexOf(bowl);
                if (index >= 0 && index < simulation.Verlets.Count) simBowl = simulation.Verlets[index];
            }
            _tests[window] = (motion, simBowl, bowl, lockRoot);
            window.FormClosed += (_, _) => _tests.Remove(window);
        }

        /// <summary>
        /// Tillståndet i varje öppet testfönster med en rörelse, som File > Save sparar med scenen: se
        /// <see cref="TestSnapshot"/>.
        /// </summary>
        private List<TestSnapshot> TestSnapshots()
        {
            var snapshots = new List<TestSnapshot>();
            foreach (var (window, test) in _tests)
            {
                if (window.IsDisposed || !_drives.TryGetValue(window, out var drive)) continue;
                if (TestCamera.FindView(window) is not { Simulation: { } simulation }) continue;
                var center = test.Bowl?.Position ?? test.SceneBowl.Position;
                float radius = test.Bowl?.Radius ?? test.SceneBowl.Radius;
                bool stepping = _frameDisplays.TryGetValue(window, out var display) && display.Stepping;
                snapshots.Add(TestSnapshotFile.Create(simulation, drive, test.Motion, center, radius, drive.Strength,
                                                      test.LockRoot, window.Running, stepping));
            }
            return snapshots;
        }

        /// <summary>Test > Motion Strength: ändrar dragningens styrka i nya och redan öppna testfönster.</summary>
        private void ChangeMotionStrength()
        {
            using var dialog = new MotionStrengthDialog(_motionStrength);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            _motionStrength = dialog.Strength;
            foreach (var drive in _drives.Values) drive.Strength = _motionStrength;
        }

        /// <summary>
        /// Skelettet (asf) som hör till en rörelse, i samma mapp: det med samma namn, annars det enda som
        /// finns där. Null om det inte går att avgöra vilket det är.
        /// </summary>
        private static string? FindSkeletonFor(string amcPath)
        {
            string sameName = Path.ChangeExtension(amcPath, ".asf");
            if (File.Exists(sameName)) return sameName;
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

        /// <summary>
        /// Radien på skålen som File > Import Motion lägger till när scenen saknar en: 8 meter, 4 gånger skålen i
        /// MotionData/walk.json. Kroppen går upp längs sluttningen och faller tillbaka mot botten med gravitationen.
        /// </summary>
        private const float TestBowlRadius = 8f;

        /// <summary>Mitten på den skålen: rakt ovanför origo, så att botten ligger vid y = 0, där kroppen står.</summary>
        private static readonly System.Numerics.Vector3 TestBowlCenter = new(0f, TestBowlRadius, 0f);

        /// <summary>
        /// En skål som är så här många gånger större än kroppens ring ritas inte i testfönstret: dess trådnät
        /// går då som streck tvärs genom kroppen.
        /// </summary>
        private const float HiddenBowlRatio = 10f;

        /// <summary>Hur långt från skålen, i meter, den närmaste leden är när simuleringen startar.</summary>
        private const float BowlClearance = 0.001f;

        /// <summary>
        /// Scenens skål: den största tunga Verlet som kroppen får plats i och som inte är en sammansatt
        /// Verlets ring, eller null.
        /// </summary>
        private static SceneVerlet? FindBowl(Scene scene, MotionBody body)
        {
            var rings = scene.Verlets.Where(v => v.Parent != null).Select(v => v.Parent!.Value).ToHashSet();
            return scene.Verlets
                .Where(v => v.Heavy && !rings.Contains(v.Id) && ShiftIntoBowl(body, v) != null)
                .MaxBy(v => v.Radius);
        }

        /// <summary>
        /// Lägger till en tung skål med radien <see cref="TestBowlRadius"/>, större bara om kroppen annars inte får plats.
        /// Verlets som redan ligger helt inuti den får en constraint inuti, så att de inte skjuts ut ur den.
        /// </summary>
        private static SceneVerlet AddBowl(Scene scene, MotionBody body)
        {
            float bodyRadius = SceneRoot.Enclosing(body.Joints.Select(j => (j.position, MotionJointRadius))).radius;
            var bowl = new SceneVerlet
            {
                Id = scene.NextId(),
                Position = TestBowlCenter,
                Radius = MathF.Max(TestBowlRadius, bodyRadius * 1.2f),
                Heavy = true
            };
            var enclosed = scene.Verlets
                .Where(v => v.Parent == null && System.Numerics.Vector3.Distance(v.Position, bowl.Position) + v.Radius <= bowl.Radius)
                .ToList();
            scene.Verlets.Add(bowl);
            foreach (var v in enclosed)
                scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Inside, A = v.Id, B = bowl.Id });
            return bowl;
        }

        /// <summary>
        /// Hur kroppen ska flyttas för att stå mitt i skålen, så långt ner att den led som är närmast skålen
        /// har <see cref="BowlClearance"/> kvar till den. Null om kroppen inte får plats.
        /// </summary>
        private static System.Numerics.Vector3? ShiftIntoBowl(MotionBody body, SceneVerlet bowl)
        {
            float reach = bowl.Radius - MotionJointRadius - BowlClearance; // så långt från skålens mitt får en led vara
            var (center, _) = SceneRoot.Enclosing(body.Joints.Select(j => (j.position, MotionJointRadius)));
            float lowest = float.MinValue, highest = float.MaxValue;
            foreach (var (_, p, _) in body.Joints)
            {
                float dx = p.X - center.X, dz = p.Z - center.Z;
                float squared = reach * reach - dx * dx - dz * dz;
                if (reach <= 0f || squared < 0f) return null;
                float half = MathF.Sqrt(squared);
                lowest = MathF.Max(lowest, bowl.Y - half - p.Y);
                highest = MathF.Min(highest, bowl.Y + half - p.Y);
            }
            return lowest <= highest ? new(bowl.X - center.X, lowest, bowl.Z - center.Z) : null;
        }

        /// <summary>
        /// Lägger till kroppen i scenen som en sammansatt Verlet, som Verlet > Import gör: en ring runt
        /// lederna, som de har en constraint inuti mot. Då stöter kroppen i andra Verlets men inte i sig själv.
        /// Kroppen ställs med den lägsta leden på golvet vid skålens botten, och ringen får en constraint inuti mot skålen.
        /// I simuleringen gör TestCollisions om den till en för varje led, så att fötterna når botten.
        /// Axlarna är desamma hela vägen: filens X, Y (uppåt) och Z blir Verletens x, y och z, skalade och
        /// flyttade men aldrig vridna eller speglade. Returnerar vilken Verlet varje led blev.
        /// </summary>
        private static Dictionary<string, int> AddBodyAsComposite(Scene scene, MotionBody body, SceneVerlet bowl)
        {
            var shift = ShiftIntoBowl(body, bowl) ?? throw new InvalidDataException("Kroppen får inte plats i skålen.");
            // Golvet är vid skålens botten. Skålen buktar uppåt, så en fot vid sidan av mitten sticker då ut några
            // centimeter; PrepareStart lyfter in kroppen när simuleringen startar.
            shift.Y = bowl.Y - bowl.Radius - body.Joints.Min(j => j.position.Y - MotionJointRadius);
            var placed = body.Joints.Select(j => (j.name, j.position + shift, j.color)).ToList();
            var ids = SceneView.AddSkeletonTo(scene, placed, body.Bones, body.Braces, body.Angles, MotionJointRadius, body.JointMass);
            var joints = ids.Values.Select(id => scene.Find(id)!).ToList();
            var (center, radius) = SceneRoot.Enclosing(joints);
            var ring = new SceneVerlet
            {
                Id = scene.NextId(),
                Position = center,
                Radius = radius,
                Mass = MotionTotalMass,
                Color = SceneView.CompositeColor
            };
            scene.Verlets.Add(ring);
            foreach (var joint in joints)
            {
                joint.Parent = ring.Id;
                scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Inside, A = joint.Id, B = ring.Id });
            }
            scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Inside, A = ring.Id, B = bowl.Id });
            return ids;
        }

        /// <summary>
        /// Döljer ringen runt kroppen i simuleringsfönstret, eftersom dess trådnät går tvärs över kroppen och
        /// ser ut som extra streck mellan lederna. Skålen döljs också om den är mycket större än ringen, se
        /// <see cref="HiddenBowlRatio"/>. Simuleringens Verlets ligger i samma ordning som scenens.
        /// </summary>
        private static void HideBodyRingAndBowl(VerletSimulation.FormVerletSimulation window, Scene scene, Dictionary<string, int> joints,
                                                SceneVerlet ring, SceneVerlet bowl)
        {
            if (TestCamera.FindView(window) is not { Simulation: { } simulation } view) return;
            var hidden = new HashSet<Verlet>();
            void Hide(SceneVerlet verlet)
            {
                int index = scene.Verlets.IndexOf(verlet);
                if (index >= 0 && index < simulation.Verlets.Count) hidden.Add(simulation.Verlets[index]);
            }
            Hide(ring);
            if (bowl.Radius > ring.Radius * HiddenBowlRatio) Hide(bowl);
            view.Hidden = hidden;
        }

        /// <summary>
        /// Loggar vilken bildruta som visas, rotens läge och vinklar, och var huvudet och fötterna är efter inläsningen: i filens koordinater, i scenen och på skärmen,
        /// där y räknas nedåt, och alla constraints med namnen på lederna. Skrivs till test-scene.log i mappen för tillfälliga filer och till felsökarens utdata.
        /// </summary>
        private static void LogHeadAndFeet(MotionBody body, Scene scene, Dictionary<string, int> joints, VerletSimulation.FormVerletSimulation window, SceneVerlet bowl)
        {
            if (TestCamera.FindView(window) is not { } view) return;
            var file = body.Motion.JointPositions(0);
            var lines = new List<string> { $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {(body.Motion.MotionFile.Length > 0 ? body.Motion.MotionFile + " + " : "")}{body.Motion.SkeletonFile}, vy {view.ClientSize.Width}×{view.ClientSize.Height}" };
            lines.Add(body.Motion.MotionFile.Length == 0
                ? "  visar viloställningen: alla vinklar är noll och ingen bildruta används"
                : $"  visar bildruta {body.Motion.FirstFrameNumber}, den första av {body.Motion.Frames.Count} i filen");
            int at0 = 0;
            foreach (var channel in body.Motion.Channels)
            {
                if (channel.Bone == SceneMotion.RootName)
                    lines.Add("  root i filen: " + string.Join(", ", channel.Dof.Select((dof, i) =>
                        FormattableString.Invariant($"{dof} {body.Motion.Frames[0][at0 + i]:0.####}{(dof.StartsWith('R') ? "°" : "")}"))));
                at0 += channel.Dof.Count;
            }
            foreach (string name in new[] { "head", "lfoot", "rfoot" })
            {
                if (!joints.TryGetValue(name, out int id)) { lines.Add($"  {name}: finns inte i skelettet"); continue; }
                var p = scene.Find(id)!.Position;
                string screen = view.Camera.Project(p, view.ClientSize, out var at, out _) ? FormattableString.Invariant($"({at.X:0}, {at.Y:0})") : "bakom kameran";
                lines.Add(FormattableString.Invariant($"  {name}: fil ({file[name].X:0.000}, {file[name].Y:0.000}, {file[name].Z:0.000})  scen ({p.X:0.000}, {p.Y:0.000}, {p.Z:0.000})  skärm ") + screen);
            }
            var lowest = joints.MinBy(kv => scene.Find(kv.Value)!.Y);
            var highest = joints.MaxBy(kv => scene.Find(kv.Value)!.Y);
            lines.Add(FormattableString.Invariant($"  golv y {bowl.Y - bowl.Radius:0.000}, lägsta led {lowest.Key} med underkant y {scene.Find(lowest.Value)!.Y - MotionJointRadius:0.000}, högsta led {highest.Key}"));
            var names = joints.ToDictionary(kv => kv.Value, kv => kv.Key);
            string NameOf(int id) => names.TryGetValue(id, out var name) ? name
                : scene.Verlets.Any(v => v.Parent == id && names.ContainsKey(v.Id)) ? "kroppens ring"
                : $"Verlet {id}";
            lines.Add($"  {scene.Constraints.Count} constraints:");
            foreach (var c in scene.Constraints)
                lines.Add("    " + c.Type switch
                {
                    SceneConstraintType.Distance => FormattableString.Invariant($"fast avstånd: {NameOf(c.A)} – {NameOf(c.B)}, {c.Distance:0.000} m"),
                    SceneConstraintType.Angle => FormattableString.Invariant($"vinkel: {NameOf(c.A)} – {NameOf(c.B)} vid {NameOf(c.Joint ?? 0)}, böjning {c.MinAngle:0.0}–{c.MaxAngle:0.0}°, ") +
                        (c.Twist is { } t ? FormattableString.Invariant($"vridning {t.Min:0.0} till {t.Max:0.0}° från {t.Axis}") : "fri vridning"),
                    SceneConstraintType.Inside => $"inuti: {NameOf(c.A)} i {NameOf(c.B)}",
                    _ => $"utanför: {NameOf(c.A)} – {NameOf(c.B)}"
                });
            string text = string.Join(Environment.NewLine, lines) + Environment.NewLine;
            WriteTestLog(text);
        }

        private static void WriteTestLog(string text)
        {
            System.Diagnostics.Debug.Write(text);
            try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "VerletEditor", "test-scene.log"), text); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // loggen får inte stoppa testet
        }

        /// <summary>
        /// Kontrollerar startvyn på skärmen och loggar resultatet: kameran ska stå i startvyn, ingen Verlet som
        /// ritas, utom skålen, får sticka ner mer än en pixel under golvet, och huvudet ska vara kroppens
        /// högsta led. Returnerar felen; inga fel betyder att kontrollen gick igenom.
        /// </summary>
        private static List<string> CheckStartView(Scene scene, Dictionary<string, int> joints, VerletSimulation.FormVerletSimulation window, SceneVerlet bowl, SceneVerlet ring)
        {
            var errors = new List<string>();
            if (TestCamera.FindView(window) is not { Floor: { } floor } view) return errors;
            var camera = new VerletSimulation.Camera();
            TestCamera.SetStartView(camera, ring.Position, ring.Radius);
            if (MathF.Abs(view.Camera.Pitch - camera.Pitch) > 1e-3f || MathF.Abs(view.Camera.Yaw - camera.Yaw) > 1e-3f)
                errors.Add(FormattableString.Invariant($"kameran står inte i startvyn: pitch {view.Camera.Pitch:0.00}, yaw {view.Camera.Yaw:0.00}"));

            SizeF size = view.ClientSize;
            camera.Project(floor.Center, size, out var floorAt, out _);
            var names = joints.ToDictionary(kv => kv.Value, kv => kv.Key);
            var tops = new Dictionary<int, float>();
            int count = 0;
            foreach (var v in scene.Verlets.Where(v => v != bowl && v != ring))
            {
                string name = names.TryGetValue(v.Id, out var joint) ? joint : $"Verlet {v.Id}";
                count++;
                if (!camera.Project(v.Position, size, out var at, out float pixelsPerMeter)) { errors.Add($"{name} är bakom kameran"); continue; }
                float below = at.Y + v.Radius * pixelsPerMeter - floorAt.Y;
                if (below > 1f) errors.Add(FormattableString.Invariant($"{name} är {below:0.0} pixlar under golvet"));
                if (joint != null) tops[v.Id] = at.Y;
            }
            string highest = names[tops.MinBy(kv => kv.Value).Key];
            if (joints.ContainsKey("head") && highest != "head") errors.Add($"huvudet är inte högst, utan {highest}");

            WriteTestLog((errors.Count == 0
                ? FormattableString.Invariant($"  KONTROLL OK: {count} Verlets, ingen under golvet (skärm y {floorAt.Y:0}), huvudet högst, pitch 0")
                : string.Join(Environment.NewLine, errors.Select(e => "  FEL: " + e))) + Environment.NewLine);
            return errors;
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
            _motion = null;

            // Väldigt många constraints av en typ (t.ex. utanför mellan alla par i en öppnad scen) döljs från start.
            _updatingControls = true;
            showDistanceMenuItem.Checked = Count(SceneConstraintType.Distance) <= MaxShownPerType;
            showInsideMenuItem.Checked = Count(SceneConstraintType.Inside) <= MaxShownPerType;
            showOutsideMenuItem.Checked = Count(SceneConstraintType.Outside) <= MaxShownPerType;
            showAngleMenuItem.Checked = Count(SceneConstraintType.Angle) <= MaxShownPerType;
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
            if (showAngleMenuItem.Checked) visible.Add(SceneConstraintType.Angle);
            sceneView.Invalidate();
            foreach (var window in OwnedForms) TestCamera.ShowAngles(window, showAngleMenuItem.Checked);
        }

        private bool TryOpen(string path)
        {
            try
            {
                // Scenens egen Verlet tas bort medan scenen redigeras; vyn ritar den och Save lägger tillbaka den.
                var scene = Scene.Load(path);
                var motion = SceneMotion.ReadFrom(path);
                SceneRoot.Detach(scene);
                SetScene(scene, path);
                _motion = motion;
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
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

        /// <summary>Kroppslängd i meter när skelettfilens längdenhet inte ger en rimlig längd.</summary>
        private const float MotionPersonHeight = 1.8f;

        /// <summary>Radien på en led och den sammanlagda massan för hela skelettet.</summary>
        private const float MotionJointRadius = 0.04f, MotionTotalMass = 70f;

        /// <summary>
        /// File > Import Motion: väljer ett skelett (asf) och en rörelse (amc), t.ex. från CMU-databasen i
        /// mappen MotionData. Skelettets ställning i första bildrutan blir Verlets och constraints: varje
        /// led en Verlet och varje ben en constraint för fast avstånd med benets längd. Det skalas till
        /// meter med skelettfilens längdenhet och ställs på y = 0 vid origo. Rörelsedatan sparas
        /// sedan med scenen, så att gången kan spelas upp senare.
        ///
        /// Sedan öppnas ett testfönster, som Test > Rest Pose men med rörelsen: scenen som den var före importen
        /// visas i VerletSimulations simuleringsfönster tillsammans med kroppen, med gravitation, kollisioner,
        /// constraints och tunga Verlets. Kroppen ställs i scenens skål; har scenen ingen läggs en till. Det görs i
        /// en kopia av scenen, som skrivs till en tillfällig fil, så scenen i editorn ändras inte av testet. Den
        /// importerade kroppen är inte med i kopian, så kroppen finns bara en gång i testfönstret. Kameran riktas
        /// mot kroppen, och scenen står still tills Test > Iterate startar simuleringen.
        /// </summary>
        private void ImportMotionWithDialog()
        {
            const string filter = "Skelett och rörelse (*.asf;*.amc)|*.asf;*.amc|Alla filer (*.*)|*.*";
            string? folder = FindMotionDataFolder();
            using var dialog = new OpenFileDialog
            {
                Filter = filter,
                Multiselect = true,
                Title = "Importera rörelse: välj skelettet (asf) och rörelsen (amc)",
                InitialDirectory = folder ?? ""
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            string? asf = dialog.FileNames.FirstOrDefault(f => f.EndsWith(".asf", StringComparison.OrdinalIgnoreCase));
            string? amc = dialog.FileNames.FirstOrDefault(f => f.EndsWith(".amc", StringComparison.OrdinalIgnoreCase));
            // Valdes bara den ena frågas efter den andra, i samma mapp.
            string start = Path.GetDirectoryName(dialog.FileName) ?? "";
            asf ??= AskForMotionFile("asf", "Välj skelettet (asf) till rörelsen", start);
            amc ??= AskForMotionFile("amc", "Välj rörelsen (amc) till skelettet", start);
            if (asf == null || amc == null) return;

            if (LoadMotionBody(asf, amc, "Import Motion") is not { } body) return;
            // Testfönstret får scenen utan den importerade kroppen och en egen kropp, så att de inte delar något.
            string sceneBefore = _scene.ToJson();
            var testBody = LoadMotionBody(asf, amc, "Import Motion");
            var motion = body.Motion;
            var ids = sceneView.AddSkeleton(body.Joints, body.Bones, body.Braces, body.Angles, MotionJointRadius, body.JointMass, Path.GetFileName(amc));

            motion.Joints = ids.Select(kv => new MotionJoint { Name = kv.Key, Verlet = kv.Value }).ToList();
            if (_motion != null)
                MessageBox.Show(this, "Scenen hade redan en rörelse. Den nya ersätter den när scenen sparas; den gamlas Verlets finns kvar.",
                                "Import Motion", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _motion = motion;
            MarkDirty();

            if (testBody != null)
                ShowTest(testBody, Path.GetFileNameWithoutExtension(amc),
                         $"{Path.GetFileName(amc)}, bildruta {testBody.Motion.FirstFrameNumber}", sceneBefore);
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
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or FormatException)
            {
                MessageBox.Show(this, $"Kunde inte läsa rörelsen:\n\n{ex.Message}", caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }

            // Ställningen i första bildrutan, skalad till meter och ställd på y = 0 vid origo.
            var positions = motion.JointPositions(0);
            float minY = positions.Values.Min(p => p.Y), maxY = positions.Values.Max(p => p.Y);
            float height = maxY - minY;
            if (!(height > 0f))
            {
                MessageBox.Show(this, "Skelettet har ingen höjd i första bildrutan.", caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            // Skalan ur filens enhet: en längd delad med LengthUnit är tum. Blir kroppen då orimligt stor eller
            // liten har filen en annan enhet, och den skalas i stället till en vanlig kroppslängd.
            float scale = (float)(0.0254 / motion.Skeleton.LengthUnit);
            if (!(height * scale is > 0.5f and < 2.5f)) scale = MotionPersonHeight / height;
            var root = positions[SceneMotion.RootName];
            var offset = new System.Numerics.Vector3(-root.X * scale, MotionJointRadius - minY * scale, -root.Z * scale);
            motion.Scale = scale;
            motion.Offset = [offset.X, offset.Y, offset.Z];

            // Vänster sida blå och höger sida orange, så att det går att se vilken som är vilken.
            static Color ColorOf(string name) =>
                name.StartsWith('l') && name != "lowerback" && name != "lowerneck" ? Color.FromArgb(70, 150, 230)
                : name.StartsWith('r') && name != SceneMotion.RootName ? Color.FromArgb(235, 130, 60)
                : Color.FromArgb(200, 200, 210);
            var joints = positions.Select(kv => (kv.Key, kv.Value * scale + offset, ColorOf(kv.Key))).ToList();
            var bones = motion.Skeleton.Bones.Select(b => (b.Parent, b.Name)).ToList();
            // Stag som gör bålen och bäckenet stela: fyrkantens sidor och diagonaler, och trianglarna.
            var braces = BracesFor(joints.Select(j => j.Key), bones);
            // En vinkel för varje par av grannar till en led, med gränser från rörelsens alla bildrutor.
            var angles = motion.JointAngles();
            return new MotionBody(motion, joints, bones, braces, angles);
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

        /// <summary>Mappen MotionData bredvid projektet, letad uppåt från programmets mapp, eller null.</summary>
        private static string? FindMotionDataFolder()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "MotionData");
                if (Directory.Exists(candidate)) return candidate;
            }
            return null;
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
                if (_motion != null) SceneMotion.AppendTo(path, _motion);
                TestSnapshotFile.AppendTo(path, TestSnapshots());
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
            if (type == SceneConstraintType.Angle || constraint.Type == SceneConstraintType.Angle)
                return "En vinkel gäller tre Verlets och kan inte bytas till en constraint mellan två, eller tvärtom. Lägg till en ny med Constraint > Add.";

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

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
            testResetViewMenuItem.Click += (_, _) => { foreach (var window in _openStates.Keys.ToList()) ResetTest(window); };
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

            // En ny scen har inga testfönster: de stängs, med sina kroppar, som vid Open. Den har en tom InnerBody
            // eller OuterBody som yttersta, som alla Verlets som läggs till ingår i.
            newInnerMenuItem.Click += (_, _) => NewScene(SceneBodyKind.Inner);
            newOuterMenuItem.Click += (_, _) => NewScene(SceneBodyKind.Outer);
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
            sceneView.BodyRuleBroken += (_, message) =>
                MessageBox.Show(this, message, "Body", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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

            SetScene(new Scene { RootBody = SceneBodies.NewRoot(SceneBodyKind.Inner) }, null);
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
        /// Med <paramref name="restore"/> ställs testfönstret i stället i ett sparat tillstånd, se <see cref="RestoreTests"/>.
        /// </summary>
        private void ShowTest(MotionBody body, string fileName, string title, string? sceneJson = null, TestSnapshot? restore = null)
        {
            Scene scene;
            SceneVerlet container;
            List<SceneVerlet> edited;
            Dictionary<string, int> joints;
            string path;
            sceneJson ??= _scene.ToJson();
            try
            {
                scene = Scene.FromJson(sceneJson);
                // Det finns ingen skål i testet. I stället ligger den Body som editeras i en TestBody med fyra
                // gånger dess radie, som håller kroppen från rörelsefilen; se AddTestBody.
                container = AddTestBody(scene, _scene.RootBody?.Body ?? SceneBodyKind.Inner, body, out edited);
                joints = TestScene.AddBodyAsComposite(scene, body, container);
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

            bool lockRoot = restore?.LockRoot ?? testLockRootMenuItem.Checked;
            var window = new VerletSimulation.FormVerletSimulation(path)
            {
                Running = false,
                Text = $"Test – {title}{(lockRoot ? " – roten låst" : "")}"
            };
            // TestBody i simuleringen i stället för den vanliga Verlet som byggdes ur scenen, före kollisionerna, som
            // bygger om constraints efter simuleringens Verlets.
            var testBody = InstallTestBody(window, scene, container, edited, _scene.RootBody?.Body ?? SceneBodyKind.Inner);
            // Kollisioner i två steg, mellan sammansatta Verlets och mellan vanliga; se TestCollisions.
            if (!TestCollisions.Install(window, scene))
                MessageBox.Show(this, "Simuleringen körs utan kollisioner, eftersom de inte gick att lägga till.",
                                "Test", MessageBoxButtons.OK, MessageBoxIcon.Information);
            UpdateTestBodyEachStep(window, testBody);
            if (restore != null)
            {
                RestoreSimulation(window, scene, joints, restore, container);
                testBody?.Update();
                _motionStrength = restore.MotionStrength;
            }
            // Fritt rörlig kamera med piltangenterna och Page Up/Down, och kamerans position i en statusrad; se TestCamera.
            // Den visar först hela TestBody och står fast mot den; den följer inte kroppen. Efter File > Open
            // Body, och när Iterate startar, riktas den mot dess botten, där kroppen står, så att kroppen tar upp halva höjden.
            var ring = scene.Find(scene.Find(joints[SceneMotion.RootName])!.Parent!.Value)!;
            var bodyHeight = BodyHeight(window, scene, joints);
            TestCamera.Install(window, container.Position, container.Radius, container.Position, container.Radius);
            if (bodyHeight != null)
            {
                // Mitt över TestBodys botten, en halv kroppshöjd upp, så att en kropp som står på botten hamnar mitt i bilden.
                var bottom = container.Position - System.Numerics.Vector3.UnitY * container.Radius;
                _frameBody[window] = () =>
                {
                    float height = bodyHeight();
                    TestCamera.FrameBody(window, bottom + System.Numerics.Vector3.UnitY * (height / 2f), height);
                };
                window.FormClosed += (_, _) => _frameBody.Remove(window);
                if (restore != null) _frameBody[window]();
            }
            TestCamera.ShowAngles(window, showAngleMenuItem.Checked);
            // Ett sparat test som redan hade startats har lyfts in i TestBody, och den låsta rotens tyngd är sparad.
            bool started = restore != null && (restore.Started || restore.Time != 0);
            if (!started) PrepareStart(window, scene, joints, container);
            if (lockRoot && restore == null) LockRoot(window, scene, joints);
            DriveTowardsMotion(window, scene, joints, body.Motion);
            DragBodyWithShift(window, scene, joints, ring);
            RememberTest(window, scene, container, body, lockRoot, sceneJson);
            ShowFrame(window, body.Motion);
            ShowEnclosingAsRings(window, scene);
            ShowAsRing(window, scene, container);
            // Över editorns vy men under menyraden, så att Test > Iterate Body går att nå. F6 fungerar också i fönstret.
            window.WindowState = FormWindowState.Normal;
            window.StartPosition = FormStartPosition.Manual;
            window.Bounds = viewPanel.RectangleToScreen(viewPanel.ClientRectangle);
            window.KeyPreview = true;
            window.KeyDown += (_, e) =>
            {
                if (e.KeyData == Keys.F6) StartTest(window);
                else if (e.KeyData == Keys.F7) ResetTest(window);
                else if (e.KeyData == Keys.F9) testStepMenuItem.PerformClick();
                // Editorns File-meny fungerar också när testfönstret är aktivt.
                else if (e.KeyData == (Keys.Control | Keys.S)) Save();
                else if (e.KeyData == (Keys.Control | Keys.Shift | Keys.S)) SaveAs();
                else if (e.KeyData == (Keys.Control | Keys.O)) OpenWithDialog();
                else return;
                e.Handled = true;
                e.SuppressKeyPress = true;
            };
            if (restore == null)
                window.Shown += (_, _) => // först då har vyn sin storlek
                {
                    LogHeadAndFeet(body, scene, joints, window, container);
                    CheckStartView(scene, joints, window, container, ring);
                };
            RememberOpenState(window);
            window.Show(this);
            if (restore != null) ResumeTest(window, restore, started);
        }

        /// <summary>Hur många gånger större radie TestBody i testet har än den Body som editeras.</summary>
        private const float TestBodyScale = 4f;

        /// <summary>
        /// Lägger TestBody, en tillfällig InnerBody, i testscenen i stället för en skål: runt den Body som editeras, med
        /// samma mittpunkt och <see cref="TestBodyScale"/> gånger dess radie. Den Body som editeras är Verletarna på
        /// översta nivån i editorns scen, som blir <paramref name="edited"/>; dess mittpunkt och radie räknas som för en
        /// InnerBody, den minsta cirkeln runt dem, eller som för en OuterBody, den största tomma cirkeln mellan dem, efter
        /// <paramref name="kind"/>. TestBody är tung, så att bara den egna uträkningen flyttar den, och varje Verlet på
        /// översta nivån får en constraint inuti mot den. Kroppen från rörelsefilen ställs sedan på dess botten och hålls
        /// inuti den. Här är den en vanlig Verlet, så att kroppen kan ställas i den; i testfönstret byts den ut mot en
        /// <see cref="TestBody"/>, som räknas om medan testet går, se <see cref="InstallTestBody"/>. Den finns bara i
        /// testscenen, som byggs av en kopia av editorns scen, så den sparas aldrig med File > Save Body.
        /// </summary>
        /// <exception cref="InvalidDataException">
        /// Om den Body som editeras inte har några Verlets, eller om kroppen från rörelsefilen inte får plats.
        /// </exception>
        private static SceneVerlet AddTestBody(Scene scene, SceneBodyKind kind, MotionBody body, out List<SceneVerlet> edited)
        {
            var top = scene.Verlets.Where(v => v.Parent == null).ToList();
            edited = top;
            if (top.Count == 0)
                throw new InvalidDataException("Den Body som editeras har inga Verlets, så det finns ingen TestBody att ställa kroppen i. " +
                                               "Lägg till Verlets i den först.");
            var (center, radius) = SceneRoot.Enclosing(top);
            if (kind == SceneBodyKind.Outer && top.Count >= OuterBody.MinimumVerlets)
            {
                var outer = new OuterBody(top.Select(v => new Verlet(v.X, v.Y, v.Z, v.Radius, v.Mass, v.Color)), SceneBodies.OuterBodyColor);
                (center, radius) = (outer.Position, outer.Radius);
            }
            var testBody = new SceneVerlet
            {
                Id = scene.NextId(),
                Body = SceneBodyKind.Inner,
                Position = center,
                Radius = TestBodyScale * radius,
                Mass = MathF.Max(1f, top.Sum(v => v.Mass)),
                Color = InnerBody.InnerBodyColor,
                Heavy = true,
                Transparent = true
            };
            if (TestScene.ShiftIntoBowl(body, testBody) == null)
                throw new InvalidDataException(FormattableString.Invariant(
                    $"Kroppen från rörelsefilen får inte plats i TestBody, som har radien {testBody.Radius:0.###} m, ") +
                    FormattableString.Invariant($"{TestBodyScale:0} gånger radien {radius:0.###} m på den Body som editeras. Gör den Body som editeras större."));
            scene.Verlets.Add(testBody);
            foreach (var v in top)
                scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Inside, A = v.Id, B = testBody.Id });
            return testBody;
        }

        /// <summary>Ritar TestBody i testfönstret som en blå ring, inte som ett trådnät.</summary>
        private static void ShowAsRing(VerletSimulation.FormVerletSimulation window, Scene scene, SceneVerlet verlet)
        {
            if (TestCamera.FindView(window) is not { } view || SimulationVerlet(window, scene, verlet) is not { } ring) return;
            view.Rings = view.Rings.Append(ring).ToHashSet();
        }

        // TestBody i varje öppet testfönster.
        private readonly Dictionary<VerletSimulation.FormVerletSimulation, TestBody> _testBodies = [];

        /// <summary>
        /// Byter ut den Verlet i testfönstrets simulering som byggdes ur <paramref name="container"/> mot en
        /// <see cref="TestBody"/> runt den Body som editeras: simuleringens Verlets som byggdes ur
        /// <paramref name="edited"/>, som en InnerBody eller, om <paramref name="kind"/> är Outer och de är minst tre,
        /// en OuterBody. TestBody får samma plats i simuleringens lista, så att den fortfarande hör ihop med scenen,
        /// och de constraints som pekade på den gamla Verleten byggs om mot TestBody.
        /// Den editerade Bodyns Verlets, och de som ligger i dem, görs tunga i simuleringen, så att de står still under
        /// testet och TestBody med dem; editorns scen ändras inte.
        /// Null om simuleringen inte går att nå.
        /// </summary>
        private TestBody? InstallTestBody(VerletSimulation.FormVerletSimulation window, Scene scene, SceneVerlet container,
                                          List<SceneVerlet> edited, SceneBodyKind kind)
        {
            if (TestCamera.FindView(window) is not { Simulation: { } simulation }) return null;
            int index = scene.Verlets.IndexOf(container);
            if (index < 0 || index >= simulation.Verlets.Count) return null;
            var verlets = edited.Select(v => SimulationVerlet(window, scene, v)).OfType<Verlet>().ToList();
            if (verlets.Count == 0) return null;
            Body body = kind == SceneBodyKind.Outer && verlets.Count >= OuterBody.MinimumVerlets
                ? new OuterBody(verlets, SceneBodies.OuterBodyColor)
                : new InnerBody(verlets);
            // Den editerade Bodyns Verlets, och de som ligger i dem, är tunga under testet, så att de står still och
            // TestBody, som följer dem, med dem. Bara i simuleringen: editorns scen ändras inte.
            var ids = edited.Select(v => v.Id).ToHashSet();
            for (bool grew = true; grew;)
            {
                grew = false;
                foreach (var v in scene.Verlets)
                    if (v.Parent is { } p && ids.Contains(p) && ids.Add(v.Id)) grew = true;
            }
            foreach (var v in scene.Verlets.Where(v => ids.Contains(v.Id)))
                if (SimulationVerlet(window, scene, v) is { } heavy) heavy.IsHeavy = true;
            var testBody = new TestBody(body, TestBodyScale);

            var old = simulation.Verlets[index];
            simulation.Verlets[index] = testBody;
            Verlet Swap(Verlet v) => v == old ? testBody : v;
            for (int i = 0; i < simulation.Constraints.Count; i++)
            {
                var c = simulation.Constraints[i];
                if (c.A != old && c.B != old) continue;
                simulation.Constraints[i] = c switch
                {
                    InsideConstraint => new InsideConstraint(Swap(c.A), Swap(c.B)),
                    OutsideConstraint => new OutsideConstraint(Swap(c.A), Swap(c.B)),
                    DistanceConstraint d => new DistanceConstraint(Swap(c.A), Swap(c.B), d.Distance),
                    _ => c
                };
            }
            _testBodies[window] = testBody;
            window.FormClosed += (_, _) => _testBodies.Remove(window);
            return testBody;
        }

        /// <summary>
        /// Räknar om <paramref name="testBody"/> i varje delsteg medan testet går, med en <see cref="TestBodyUpdate"/>
        /// först bland simuleringens constraints. Läggs till efter kollisionerna, som bygger om listan.
        /// </summary>
        private static void UpdateTestBodyEachStep(VerletSimulation.FormVerletSimulation window, TestBody? testBody)
        {
            if (testBody == null || TestCamera.FindView(window) is not { Simulation: { } simulation }) return;
            simulation.Constraints.Insert(0, new TestBodyUpdate(testBody, simulation));
        }

        /// <summary>Den Verlet i testfönstrets simulering som byggdes av <paramref name="verlet"/>; de ligger i samma ordning.</summary>
        private static Verlet? SimulationVerlet(VerletSimulation.FormVerletSimulation window, Scene scene, SceneVerlet verlet)
        {
            if (TestCamera.FindView(window) is not { Simulation: { } simulation }) return null;
            int index = scene.Verlets.IndexOf(verlet);
            return index >= 0 && index < simulation.Verlets.Count ? simulation.Verlets[index] : null;
        }

        /// <summary>
        /// Läget i ett testfönster precis när det har öppnats, som Test > Reset View ställer tillbaka: simuleringens
        /// tillstånd med alla Verlets, dess inställningar, kameran och det som ska göras när testet startas, om det
        /// inte hade startats.
        /// </summary>
        private sealed record OpenState(VerletSimulation.SimulationState Simulation, System.Numerics.Vector3 Gravity,
                                        int SubSteps, int SolverIterations, TestCamera.View? Camera, Action? Prepare);

        private readonly Dictionary<VerletSimulation.FormVerletSimulation, OpenState> _openStates = [];

        /// <summary>Kommer ihåg läget i ett testfönster som just har öppnats, för Test > Reset View.</summary>
        private void RememberOpenState(VerletSimulation.FormVerletSimulation window)
        {
            if (TestCamera.FindView(window) is not { Simulation: { } simulation }) return;
            _beforeStart.TryGetValue(window, out var prepare);
            _openStates[window] = new OpenState(simulation.SaveState(), simulation.Gravity, simulation.SubSteps,
                                                simulation.SolverIterations, TestCamera.SaveView(window), prepare);
            window.FormClosed += (_, _) => _openStates.Remove(window);
        }

        /// <summary>
        /// Test > Reset View (F7): stoppar simuleringen i ett testfönster och ställer tillbaka allt exakt som det var
        /// precis när fönstret öppnades, med File > Open Body, Import Motion eller Rest Pose: tiden och därmed bildrutan och
        /// varvet, varje Verlets position, förra position, hastighet och tyngd, alltså kroppens ställning, position och
        /// riktning och TestBody, simuleringens inställningar och kameran. Previous har inget att backa till, och
        /// testfönstret står still även när Step stängs av, tills det startas med Iterate eller Next.
        /// </summary>
        private void ResetTest(VerletSimulation.FormVerletSimulation window)
        {
            if (window.IsDisposed || !_openStates.TryGetValue(window, out var state)) return;
            if (TestCamera.FindView(window) is not { Simulation: { } simulation } view) return;
            window.Running = false;
            _runAfterStep.Remove(window);
            _stepHistory.Remove(window);

            simulation.RestoreState(state.Simulation);
            simulation.Gravity = state.Gravity;
            simulation.SubSteps = state.SubSteps;
            simulation.SolverIterations = state.SolverIterations;
            if (_drives.TryGetValue(window, out var drive)) drive.Reset();
            // Hade testet inte startats när fönstret öppnades lyfts kroppen in i TestBody igen när det startas.
            if (state.Prepare != null) _beforeStart[window] = state.Prepare;
            else _beforeStart.Remove(window);

            if (state.Camera != null) TestCamera.RestoreView(window, state.Camera);
            // TestBody räknas om efter den editerade Bodyns återställda Verlets.
            if (_testBodies.TryGetValue(window, out var testBody)) testBody.Update();
            UpdateCanGoBack(window);
            view.Invalidate();
        }

        /// <summary>
        /// Ställer testfönstrets simulering som i ett sparat tillstånd: gravitationen, delsteg, constraint-varv,
        /// tiden, senaste delstegets längd och varje Verlets position, förra position, hastighet och tyngd. Har
        /// simuleringen inte lika många Verlets som det sparade, till exempel i en fil från en äldre version, ställs
        /// bara lederna, efter namn. Simuleringens Verlets ligger i samma ordning som scenens.
        /// </summary>
        private static void RestoreSimulation(VerletSimulation.FormVerletSimulation window, Scene scene,
                                              Dictionary<string, int> joints, TestSnapshot saved, SceneVerlet testBody)
        {
            if (TestCamera.FindView(window) is not { Simulation: { } simulation }) return;
            if (saved.Gravity is { Length: >= 3 }) simulation.Gravity = TestSnapshotFile.V(saved.Gravity);
            if (saved.SubSteps > 0) simulation.SubSteps = saved.SubSteps;
            if (saved.SolverIterations > 0) simulation.SolverIterations = saved.SolverIterations;
            simulation.LastSubStep = saved.LastSubStep;
            simulation.SetTime(saved.Time);

            // TestBody sparas inte, utan står kvar där den skapades.
            var skip = SimulationVerlet(window, scene, testBody);
            var all = simulation.Verlets.SelectMany(v => v.SelfAndDescendants()).Where(v => v != skip).ToList();
            if (saved.Verlets.Count == all.Count)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    var s = saved.Verlets[i];
                    all[i].Position = TestSnapshotFile.V(s.Position);
                    all[i].PreviousPosition = TestSnapshotFile.V(s.PreviousPosition);
                    all[i].Velocity = TestSnapshotFile.V(s.Velocity);
                    all[i].IsHeavy = s.Heavy;
                }
                return;
            }
            foreach (var joint in saved.Joints)
            {
                if (!joints.TryGetValue(joint.Name, out int id)) continue;
                int index = scene.Verlets.FindIndex(v => v.Id == id);
                if (index < 0 || index >= simulation.Verlets.Count) continue;
                var verlet = simulation.Verlets[index];
                verlet.Position = TestSnapshotFile.V(joint.Position);
                verlet.PreviousPosition = TestSnapshotFile.V(joint.PreviousPosition);
                verlet.Velocity = System.Numerics.Vector3.Zero;
                verlet.IsHeavy = joint.Heavy;
            }
        }

        /// <summary>
        /// Fortsätter ett återskapat testfönster som det sparade: med Test > Step aktivt står det still med Previous
        /// och Next, och går när Step stängs av om det hade startats; annars går det om det gick när det sparades.
        /// </summary>
        private void ResumeTest(VerletSimulation.FormVerletSimulation window, TestSnapshot saved, bool started)
        {
            if (saved.Stepping)
            {
                if (!testStepMenuItem.Checked) testStepMenuItem.Checked = true; // pausar alla och visar knapparna
                if (started) _runAfterStep.Add(window);
            }
            else if (saved.Running)
            {
                StartTest(window);
            }
        }

        /// <summary>
        /// File > Open Body: öppnar ett testfönster för varje sparat testfönster i scenfilen, i exakt samma tillstånd:
        /// samma rörelse, bildruta och varv, kroppen med alla leder där de var och lika snabba, samma TestBody, kamera
        /// och inställningar. Testfönstret byggs av den scen det sparades med; en fil från en äldre version, utan
        /// den, får den öppnade scenen utan rörelsens kropp. Rörelsefilerna letas efter på den sparade sökvägen,
        /// bredvid scenfilen och i MotionData, och frågas efter om de inte finns.
        /// </summary>
        private void RestoreTests(IReadOnlyList<TestSnapshot> tests, string scenePath)
        {
            foreach (var saved in tests)
            {
                string? asf = FindSavedMotionFile(saved.SkeletonPath, saved.SkeletonFile, "asf", scenePath);
                if (asf == null) continue;
                string? amc = null;
                if (!saved.RestPose)
                {
                    amc = FindSavedMotionFile(saved.MotionPath, saved.MotionFile, "amc", scenePath);
                    if (amc == null) continue;
                }
                if (LoadMotionBody(asf, amc, "Öppna test") is not { } body) continue;

                string sceneJson = saved.Scene?.ToJsonString() ?? SceneWithoutMotionBody();
                string from = Path.GetFileName(scenePath);
                string title = amc == null
                    ? $"{Path.GetFileName(asf)}, viloställning, från {from}"
                    : $"{Path.GetFileName(amc)}, bildruta {saved.FrameNumber} varv {saved.Loop}, från {from}";
                string name = Path.GetFileNameWithoutExtension(amc ?? asf) + (amc == null ? "-rest" : "") + "-open";
                ShowTest(body, name, title, sceneJson, saved);
            }
        }

        /// <summary>
        /// En rörelsefil ur ett sparat test: på den sparade sökvägen, annars med samma namn bredvid scenfilen eller i
        /// MotionData, annars frågas efter den. Null om användaren avbryter.
        /// </summary>
        private string? FindSavedMotionFile(string savedPath, string fileName, string extension, string scenePath)
        {
            var candidates = new List<string>();
            if (savedPath.Length > 0) candidates.Add(savedPath);
            if (fileName.Length > 0)
            {
                candidates.Add(Path.Combine(Path.GetDirectoryName(scenePath) ?? "", fileName));
                if (FindMotionDataFolder() is { } folder) candidates.Add(Path.Combine(folder, fileName));
            }
            if (candidates.FirstOrDefault(File.Exists) is { } found) return found;
            string shown = fileName.Length > 0 ? fileName : $"{extension}-filen";
            return AskForMotionFile(extension, $"Hittade inte {shown} till testet i {Path.GetFileName(scenePath)}: välj den",
                                    Path.GetDirectoryName(scenePath) ?? "");
        }

        /// <summary>
        /// Den öppna scenen utan rörelsens kropp, som JSON: scenen som ett testfönster från en äldre fil byggs av.
        /// Kroppens omslutande Verlet tas också bort, när den inte har några inre kvar.
        /// </summary>
        private string SceneWithoutMotionBody()
        {
            var scene = Scene.FromJson(_scene.ToJson());
            var parents = new HashSet<int>();
            foreach (var joint in _motion?.Joints ?? [])
                if (scene.Find(joint.Verlet) is { } verlet)
                {
                    if (verlet.Parent is int parent) parents.Add(parent);
                    scene.Remove(verlet);
                }
            foreach (int id in parents)
                if (scene.Find(id) is { } parent && !scene.Verlets.Any(v => v.Parent == id)) scene.Remove(parent);
            return scene.ToJson();
        }

        /// <summary>Öppna simuleringsfönster från File > Import Motion där scenen står still.</summary>
        private IEnumerable<VerletSimulation.FormVerletSimulation> PausedTests() =>
            OwnedForms.OfType<VerletSimulation.FormVerletSimulation>().Where(w => !w.IsDisposed && !w.Running);

        /// <summary>Test > Iterate Body: startar simuleringen i de fönster där scenen står still.</summary>
        private void StartTests()
        {
            // Kropparnas radie och position räknas ut först; har en OuterBody färre än tre Verlets visas ett
            // felmeddelande, och simuleringen startas inte.
            if (!sceneView.UpdateBodies()) return;
            sceneView.Invalidate();
            foreach (var window in PausedTests().ToList()) StartTest(window);
        }

        // Det som ska göras i ett simuleringsfönster precis innan det startas första gången.
        private readonly Dictionary<VerletSimulation.FormVerletSimulation, Action> _beforeStart = [];

        /// <summary>
        /// Startar simuleringen i ett testfönster, med Test > Iterate Body (F6), och riktar kameran mot TestBodys botten,
        /// där kroppen står, se <see cref="TestCamera.FrameBody"/>. Medan Test > Step är aktivt står den i stället
        /// kvar, och startas när Step stängs av.
        /// </summary>
        private void StartTest(VerletSimulation.FormVerletSimulation window)
        {
            if (_beforeStart.Remove(window, out var prepare)) prepare();
            if (_frameBody.TryGetValue(window, out var frame)) frame();
            if (testStepMenuItem.Checked) _runAfterStep.Add(window);
            else window.Running = true;
        }

        // Riktar kameran mot TestBodys botten i varje öppet testfönster, se TestCamera.FrameBody.
        private readonly Dictionary<VerletSimulation.FormVerletSimulation, Action> _frameBody = [];

        /// <summary>
        /// Kroppens höjd i testfönstrets simulering, med ledernas radier medräknade, som kameran zoomar efter. Null om
        /// simuleringen inte går att nå. Simuleringens Verlets ligger i samma ordning som scenens.
        /// </summary>
        private static Func<float>? BodyHeight(
            VerletSimulation.FormVerletSimulation window, Scene scene, Dictionary<string, int> joints)
        {
            if (TestCamera.FindView(window) is not { Simulation: { } simulation }) return null;
            var body = joints.Values
                .Select(id => scene.Verlets.FindIndex(v => v.Id == id))
                .Where(i => i >= 0 && i < simulation.Verlets.Count)
                .Select(i => simulation.Verlets[i])
                .ToArray();
            if (body.Length == 0) return null;
            return () => body.Max(v => v.Position.Y + v.Radius) - body.Min(v => v.Position.Y - v.Radius);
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
        /// startats förbereds det först, som med Test > Iterate Body.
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
        /// Shift + drag med vänster musknapp i testfönstret flyttar kroppen: alla dess leder och den omslutande
        /// Verleten <paramref name="ring"/>, lika mycket, i det lodräta plan genom kroppens mitt som är vänt mot
        /// kameran, så att kroppen följer muspekaren åt sidan och upp och ner på skärmen men inte närmare eller
        /// längre bort. Förra positionen flyttas lika mycket, så att farten inte ändras. Det går både när
        /// simuleringen står still och när den går.
        /// </summary>
        private static void DragBodyWithShift(VerletSimulation.FormVerletSimulation window, Scene scene,
                                              Dictionary<string, int> joints, SceneVerlet ring)
        {
            if (TestCamera.FindView(window) is not { Simulation: { } simulation } view) return;
            // Simuleringens Verlets ligger i samma ordning som scenens.
            var body = joints.Values.Append(ring.Id)
                .Select(id => scene.Verlets.FindIndex(v => v.Id == id))
                .Where(i => i >= 0 && i < simulation.Verlets.Count)
                .Select(i => simulation.Verlets[i])
                .ToList();
            if (body.Count == 0) return;
            view.ShiftDragged += (from, to) => TestScene.DragInViewPlane(view.Camera, body, from, to);
        }

        /// <summary>
        /// När simuleringen startar lyfts kroppen så mycket som behövs för att alla leder ska vara inuti TestBody.
        /// Annars skulle dess constraints trycka in fötterna på ett enda delsteg och skjuta iväg kroppen.
        /// Förra positionen lyfts lika mycket, så att kroppen fortfarande är stillastående. Lyftet räknas från
        /// var lederna står när simuleringen startar, så att det stämmer även om kroppen har flyttats med Shift + drag.
        /// </summary>
        private void PrepareStart(VerletSimulation.FormVerletSimulation window, Scene scene, Dictionary<string, int> joints, SceneVerlet container)
        {
            if (TestCamera.FindView(window) is not { Simulation: { } simulation }) return;
            // Simuleringens Verlets ligger i samma ordning som scenens. Ringen följer lederna av sig själv.
            var body = joints.Values.Select(id => simulation.Verlets[scene.Verlets.FindIndex(v => v.Id == id)]).ToList();
            var center = container.Position;
            float radius = container.Radius;
            // TestBody där den är när simuleringen startar, efter den editerade Bodyns Verlets.
            _beforeStart[window] = () =>
            {
                if (_testBodies.TryGetValue(window, out var testBody))
                {
                    testBody.Update();
                    (center, radius) = (testBody.Position, testBody.Radius);
                }
                TestScene.LiftIntoBowl(body, center, radius);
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
            if (TestScene.DriveTowardsMotion(simulation, scene, joints, motion, _motionStrength) is not { } drive) return;
            _drives[window] = drive;
            window.FormClosed += (_, _) => _drives.Remove(window);
        }

        /// <summary>
        /// Det som behövs för att spara ett öppet testfönsters tillstånd med scenen: rörelsen och filerna den lästes
        /// från, TestBody i simuleringen, som inte ska sparas, Lock Root och scenen som testfönstret
        /// byggdes av, som JSON.
        /// </summary>
        private sealed record OpenTest(SceneMotion Motion, string SkeletonPath, string? MotionPath, Verlet? TestBody,
                                       bool LockRoot, string SceneJson);

        private readonly Dictionary<VerletSimulation.FormVerletSimulation, OpenTest> _tests = [];

        /// <summary>
        /// Kommer ihåg ett testfönsters rörelse, Lock Root och scen, så att File > Save Body kan spara dem, och vilken Verlet
        /// i simuleringen som är TestBody, så att den inte sparas.
        /// </summary>
        private void RememberTest(VerletSimulation.FormVerletSimulation window, Scene scene, SceneVerlet testBody, MotionBody body,
                                  bool lockRoot, string sceneJson)
        {
            _tests[window] = new OpenTest(body.Motion, body.SkeletonPath, body.MotionPath, SimulationVerlet(window, scene, testBody),
                                          lockRoot, sceneJson);
            window.FormClosed += (_, _) => _tests.Remove(window);
        }

        /// <summary>
        /// Tillståndet i varje öppet testfönster med en rörelse, som File > Save Body och Save As sparar med scenen: se
        /// <see cref="TestSnapshot"/>.
        /// </summary>
        private List<TestSnapshot> TestSnapshots()
        {
            var snapshots = new List<TestSnapshot>();
            foreach (var (window, test) in _tests)
            {
                if (window.IsDisposed || !_drives.TryGetValue(window, out var drive)) continue;
                if (TestCamera.FindView(window) is not { Simulation: { } simulation } view) continue;
                bool stepping = _frameDisplays.TryGetValue(window, out var display) && display.Stepping;
                var snapshot = TestSnapshotFile.Create(simulation, drive, test.Motion, view.Camera, test.TestBody,
                                                       drive.Strength, test.LockRoot, window.Running, stepping);
                snapshot.SkeletonPath = test.SkeletonPath;
                snapshot.MotionPath = snapshot.RestPose ? "" : test.MotionPath ?? "";
                snapshot.Started = !_beforeStart.ContainsKey(window);
                snapshot.Scene = System.Text.Json.Nodes.JsonNode.Parse(test.SceneJson);
                snapshots.Add(snapshot);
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

        /// <summary>
        /// Ritar de omslutande Verlets i simuleringsfönstret som ringar, i stället för som trådnät, som annars
        /// skulle gå som streck tvärs över kroppen. Simuleringens Verlets ligger i samma ordning som scenens.
        /// </summary>
        private static void ShowEnclosingAsRings(VerletSimulation.FormVerletSimulation window, Scene scene)
        {
            if (TestCamera.FindView(window) is not { Simulation: { } simulation } view) return;
            view.Rings = scene.Verlets
                .Select((v, i) => (v, i))
                .Where(x => x.v.Enclosing && x.i < simulation.Verlets.Count)
                .Select(x => simulation.Verlets[x.i])
                .ToHashSet();
        }

        /// <summary>
        /// Loggar vilken bildruta som visas, rotens läge och vinklar, och var huvudet och fötterna är efter inläsningen: i filens koordinater, i scenen och på skärmen,
        /// där y räknas nedåt, och alla constraints med namnen på lederna. Skrivs till test-scene.log i mappen för tillfälliga filer och till felsökarens utdata.
        /// </summary>
        private static void LogHeadAndFeet(MotionBody body, Scene scene, Dictionary<string, int> joints, VerletSimulation.FormVerletSimulation window, SceneVerlet container)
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
            lines.Add(FormattableString.Invariant($"  golv y {container.Y - container.Radius:0.000}, lägsta led {lowest.Key} med underkant y {scene.Find(lowest.Value)!.Y - MotionJointRadius:0.000}, högsta led {highest.Key}"));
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
        /// ritas, utom TestBody, får sticka ner mer än en pixel under golvet, och huvudet ska vara kroppens
        /// högsta led. Returnerar felen; inga fel betyder att kontrollen gick igenom.
        /// </summary>
        private static List<string> CheckStartView(Scene scene, Dictionary<string, int> joints, VerletSimulation.FormVerletSimulation window, SceneVerlet container, SceneVerlet ring)
        {
            var errors = new List<string>();
            if (TestCamera.FindView(window) is not { Floor: { } floor } view) return errors;
            var camera = new VerletSimulation.Camera();
            TestCamera.SetStartView(camera, container.Position, container.Radius);
            if (MathF.Abs(view.Camera.Pitch - camera.Pitch) > 1e-3f || MathF.Abs(view.Camera.Yaw - camera.Yaw) > 1e-3f)
                errors.Add(FormattableString.Invariant($"kameran står inte i startvyn: pitch {view.Camera.Pitch:0.00}, yaw {view.Camera.Yaw:0.00}"));

            SizeF size = view.ClientSize;
            camera.Project(floor.Center, size, out var floorAt, out _);
            var names = joints.ToDictionary(kv => kv.Value, kv => kv.Key);
            var tops = new Dictionary<int, float>();
            int count = 0;
            foreach (var v in scene.Verlets.Where(v => v != container && v != ring && !v.Enclosing))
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

        /// <summary>
        /// File > New Body > Inner och Outer: en ny, tom scen med en tom InnerBody respektive OuterBody som yttersta
        /// objekt. Alla Verlets som läggs till ingår i den, eller i en Body i den.
        /// </summary>
        private void NewScene(SceneBodyKind kind)
        {
            if (!ConfirmDiscard()) return;
            CloseTests();
            SetScene(new Scene { RootBody = SceneBodies.NewRoot(kind) }, null);
            sceneView.SetStatusMessage(kind == SceneBodyKind.Inner
                ? "Ny scen med en tom InnerBody som yttersta objekt."
                : $"Ny scen med en tom OuterBody som yttersta objekt. Den måste innehålla minst {OuterBody.MinimumVerlets} Verlets när Iterate körs.");
        }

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
                // Den förra scenens testfönster, med sin kropp och sina constraints, stängs innan den nya läses in, så
                // att det bara finns en kropp, den nya filens.
                CloseTests();
                // Scenens egen Verlet tas bort medan scenen redigeras; vyn ritar den och Save lägger tillbaka den.
                var scene = Scene.Load(path);
                var motion = SceneMotion.ReadFrom(path);
                var tests = TestSnapshotFile.ReadFrom(path);
                SceneRoot.Detach(scene);
                SetScene(scene, path);
                _motion = motion;
                // Sparades scenen med testfönster öppnas de igen, som de var.
                // Det görs när editorn syns, eftersom testfönstren läggs över dess vy.
                if (tests.Count > 0 && IsHandleCreated && Visible) BeginInvoke(() => RestoreTests(tests, path));
                else if (tests.Count > 0)
                {
                    void OnShown(object? sender, EventArgs e) { Shown -= OnShown; RestoreTests(tests, path); }
                    Shown += OnShown;
                }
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
        /// Stänger alla testfönster. Var och en tar med sig sin simulering: kroppen, dess constraints, dragningen mot
        /// rörelsen, kollisionerna och kameran. Det som editorn kommer ihåg om dem tas också bort.
        /// </summary>
        private void CloseTests()
        {
            foreach (var window in OwnedForms.OfType<VerletSimulation.FormVerletSimulation>().ToList())
                window.Close();
            // Fönstren tar bort sig själva när de stängs; det här är för säkerhets skull.
            _tests.Clear();
            _drives.Clear();
            _frameDisplays.Clear();
            _beforeStart.Clear();
            _runAfterStep.Clear();
            _stepHistory.Clear();
            _openStates.Clear();
            _frameBody.Clear();
        }

        private void OpenWithDialog()
        {
            if (!ConfirmDiscard()) return;
            using var dialog = new OpenFileDialog { Filter = SceneFileFilter, Title = "Öppna scen" };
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
        /// Sedan öppnas ett testfönster, som Test > Rest Pose men med rörelsen: scenen som den var före importen
        /// visas i VerletSimulations simuleringsfönster tillsammans med kroppen, med gravitation, kollisioner,
        /// constraints och tunga Verlets. Kroppen ställs på botten av en TestBody runt den Body som editeras; det finns ingen skål. Det görs i
        /// en kopia av scenen, som skrivs till en tillfällig fil, så scenen i editorn ändras inte av testet. Den
        /// importerade kroppen är inte med i kopian, så kroppen finns bara en gång i testfönstret. Kameran riktas
        /// mot kroppen, och scenen står still tills Test > Iterate Body startar simuleringen.
        /// </summary>
        private void ImportMotionWithDialog()
        {
            // Bara rörelsen väljs; skelettet hittas i samma mapp, och frågas efter bara om det inte finns där.
            string? amc = AskForMotionFile("amc", "Importera rörelse: välj rörelsen (amc)", FindMotionDataFolder() ?? "");
            if (amc == null) return;
            string? asf = FindSkeletonFor(amc)
                ?? AskForMotionFile("asf", $"Hittade inget skelett till {Path.GetFileName(amc)}: välj skelettet (asf)",
                                    Path.GetDirectoryName(amc) ?? "");
            if (asf == null) return;

            if (LoadMotionBody(asf, amc, "Import Motion") is not { } body) return;
            // Testfönstret får scenen utan den importerade kroppen och en egen kropp, så att de inte delar något.
            string sceneBefore = _scene.ToJson();
            var testBody = LoadMotionBody(asf, amc, "Import Motion");
            var motion = body.Motion;
            var ids = sceneView.AddSkeleton(body.Joints, body.Bones, body.Braces, body.Angles, MotionJointRadius, body.JointMass,
                                            MotionTotalMass, Path.GetFileName(amc));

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
            if (!CanSave()) return false;
            using var dialog = new SaveFileDialog
            {
                Filter = SceneFileFilter,
                Title = "Spara scen",
                DefaultExt = "json",
                FileName = _path != null ? Path.GetFileName(_path) : "scen.json"
            };
            return dialog.ShowDialog(this) == DialogResult.OK && SaveTo(dialog.FileName);
        }

        /// <summary>
        /// File > Save Body och Save As vägrar spara om någon Verlet är fristående, alltså inte ingår i någon Body, se
        /// <see cref="SceneBodies.FreeVerlets"/>: då visas ett felmeddelande och false returneras.
        /// </summary>
        private bool CanSave()
        {
            if (SceneBodies.FreeVerletsError(_scene) is not { } error) return true;
            MessageBox.Show(this, $"Scenen sparades inte.\n\n{error}", "Save Body", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        /// <summary>
        /// Sparar scenen med dess yttersta Body, se <see cref="SceneRoot.SaveWithRoot"/>. Först räknas kropparnas radie
        /// och position ut ur deras Verlets, som vid Iterate, så att de sparas där Verletarna är och inte där de räknades
        /// ut senast. Går de inte att räkna ut, t.ex. för att en OuterBody har färre än tre Verlets, sparas de som de var,
        /// och statusraden säger varför.
        /// </summary>
        private bool SaveTo(string path)
        {
            if (!CanSave()) return false;
            string? notComputed = sceneView.UpdateBodiesIfValid();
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
            _scene.Version = Scene.FlatVersion;
            _path = path;
            _dirty = false;
            sceneView.SetStatusMessage(notComputed == null
                ? $"Sparad med kropparnas radie och position uträknade: {Path.GetFileName(path)}."
                : $"Sparad, men kropparnas radie och position kunde inte räknas ut och sparades som de var: {notComputed.Split('\n')[^1]}");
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
            iterateConstraintsMenuItem.Enabled = true; // räknar alltid ut kropparna, även utan constraints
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

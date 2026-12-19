using System.Diagnostics;
using System.Numerics;

namespace VerletEditor
{
    // Test > Iterate, Step och Reset View: editorns scen simuleras direkt i huvudfönstret. Det finns inga separata testfönster.
    public partial class EditorForm
    {
        /// <summary>
        /// Simuleringen av editorns scen i huvudfönstret. Den byggs ur scenen med <see cref="SceneBuilder"/>, så att dess
        /// Verlets ligger i samma ordning som <see cref="Targets"/>, editorns Verlets, som får simuleringens positioner
        /// och radier efter varje steg.
        /// </summary>
        private sealed class SceneTest
        {
            public required VerletSimulation.Simulation Simulation { get; init; }

            /// <summary>Editorns Verlets som simuleringen byggdes ur, i samma ordning som simuleringens.</summary>
            public required List<SceneVerlet> Targets { get; set; }

            /// <summary>
            /// Simuleringens MotionConstraint för varje rörelse i scenen, efter rörelsens plats bland scenens rörelser, se
            /// <see cref="MotionConstraints.In"/>; den gäller också i scenen som Reset View ställer tillbaka.
            /// </summary>
            public Dictionary<int, MotionConstraint> Drives { get; init; } = [];

            /// <summary>Om scenen har ändrats sedan simuleringen byggdes, så att den måste byggas om innan den går igen.</summary>
            public bool Stale { get; set; }

            /// <summary>Om simuleringen gick när Test > Step slogs på, så att den ska gå igen när Step stängs av.</summary>
            public bool RunAfterStep { get; set; }
        }

        /// <summary>
        /// Hela scenens läge när Iterate startade, som Test > Reset View ställer tillbaka exakt: scenen som JSON, med alla
        /// Verlets, deras positioner, radier och övriga egenskaper, och alla constraints; simuleringens tillstånd, med
        /// varje Verlets position, förra position och hastighet och tiden; om scenen var ändrad; och vyns zoom och mitt.
        /// </summary>
        private sealed record SceneTestSnapshot(string SceneJson, VerletSimulation.Simulation Simulation,
                                                VerletSimulation.SimulationState State, bool Dirty, float Zoom, Vector2 Center,
                                                Dictionary<int, MotionConstraint> Drives);

        private SceneTest? _sceneTest;
        private SceneTestSnapshot? _sceneTestSnapshot;

        // Om Iterate har tagit steg med Test > Step sedan läget sparades: då sparas det inte igen förrän simuleringen
        // har gått, ställts tillbaka eller scenen har ändrats, så att Reset View går tillbaka till före stegen.
        private bool _steppedSinceSnapshot;

        private readonly System.Windows.Forms.Timer _sceneTestTimer = new() { Interval = 15 };
        private readonly Stopwatch _sceneTestClock = new();
        private int _sceneTestFrames;

        /// <summary>Längden på ett steg med Iterate medan Test > Step är aktivt.</summary>
        private const float SceneTestStep = 1f / 60f;

        /// <summary>Det längsta steg simuleringen tar, även om det har gått längre tid sedan förra, t.ex. när fönstret flyttas.</summary>
        private const float SceneTestMaxStep = 1f / 30f;

        private bool SceneTestRunning => _sceneTestTimer.Enabled;

        /// <summary>Kopplar timern och det som stoppar testet när användaren ändrar scenen. Anropas en gång, från konstruktorn.</summary>
        private void InitSceneTest()
        {
            _sceneTestTimer.Tick += (_, _) => StepSceneTest();
            // Börjar användaren dra eller ändra en radie stannar testet, så att simuleringen inte skriver över det.
            sceneView.DragStarted += (_, _) => PauseSceneTest();
            sceneView.SceneChanged += (_, _) => PauseSceneTest();
            FormClosed += (_, _) => _sceneTestTimer.Stop();
        }

        /// <summary>
        /// Test > Iterate (F6): simulerar editorns scen direkt i huvudfönstret, med gravitation, scenens constraints och
        /// kollisioner, och tunga Verlets som står still. Först sparas hela scenens läge, se <see cref="SceneTestSnapshot"/>,
        /// som Reset View ställer tillbaka. Simuleringen byggs ur scenen första gången, och på nytt om scenen har ändrats
        /// sedan dess; annars fortsätter den där den stannade, med Verletarnas hastigheter kvar. En timer stegar den, högst
        /// 1/30 s per steg, och varje steg skrivs till editorns Verlets, så att scenen rör sig i vyn. Medan Test > Step är
        /// aktivt tar Iterate i stället ett steg på 1/60 s. Går simuleringen redan görs ingenting.
        /// </summary>
        private void StartSceneTest()
        {
            if (SceneTestRunning) return;
            if (_sceneTest == null || _sceneTest.Stale)
            {
                if (BuildSceneTest() is not { } built) return;
                _sceneTest = built;
                _steppedSinceSnapshot = false;
            }
            var test = _sceneTest;

            if (testStepMenuItem.Checked)
            {
                if (!_steppedSinceSnapshot) SaveSceneTestSnapshot(test);
                _steppedSinceSnapshot = true;
                test.Simulation.Step(SceneTestStep);
                WriteBackSceneTest(test);
                sceneView.SetStatusMessage($"Test: ett steg, tid {test.Simulation.Time:0.000} s. Reset View (F7) ställer tillbaka läget före stegen.");
                return;
            }

            SaveSceneTestSnapshot(test);
            _steppedSinceSnapshot = false;
            _sceneTestClock.Restart();
            _sceneTestTimer.Start();
            sceneView.SetStatusMessage("Test går. Reset View (F7) stoppar och ställer tillbaka läget när Iterate startade.");
        }

        /// <summary>Sparar hela scenens läge just nu, se <see cref="SceneTestSnapshot"/>.</summary>
        private void SaveSceneTestSnapshot(SceneTest test) =>
            _sceneTestSnapshot = new SceneTestSnapshot(_scene.ToJson(), test.Simulation, test.Simulation.SaveState(), _dirty,
                                                       sceneView.Zoom, sceneView.ViewCenter,
                                                       test.Drives);

        /// <summary>
        /// Bygger simuleringen ur editorns scen som den är nu, med kollisionerna från <see cref="TestCollisions"/>.
        /// Null, med ett meddelande, om scenen är tom eller inte går att bygga.
        /// </summary>
        private SceneTest? BuildSceneTest()
        {
            if (_scene.Verlets.Count == 0)
            {
                sceneView.SetStatusMessage("Test: scenen har inga Verlets att simulera.");
                return null;
            }
            try
            {
                var built = SceneBuilder.Build(_scene);
                var simulation = new VerletSimulation.Simulation();
                simulation.Verlets.AddRange(built.Verlets);
                simulation.Constraints.AddRange(built.Constraints);
                if (!TestCollisions.Install(simulation, _scene))
                    sceneView.SetStatusMessage("Testet körs utan kollisioner, eftersom de inte gick att lägga till.");
                return new SceneTest { Simulation = simulation, Targets = _scene.Verlets.ToList(), Drives = AddMotionConstraints(simulation) };
            }
            catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException or KeyNotFoundException)
            {
                MessageBox.Show(this, $"Testet kunde inte startas:\n\n{ex.Message}", "Test", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
        }

        /// <summary>
        /// Drar varje kropp med en rörelse mjukt mot sin plats i rörelsefilens aktuella bildruta, så att den inte faller
        /// ihop: varje rörelse i scenen (en constraint av typen Motion på kroppens omslutande Verlet, se MotionConstraints)
        /// blir en <see cref="MotionConstraint"/>, som drar varje led mot sin position räknat från rot-Verleten, med
        /// rörelsens skala, styrka och dämpning, och flyttar kroppen framåt längs filens väg; se
        /// <see cref="TestScene.AddMotionConstraints"/>. En rörelse vars rot inte längre finns får ingen.
        /// </summary>
        private Dictionary<int, MotionConstraint> AddMotionConstraints(VerletSimulation.Simulation simulation)
        {
            var motions = MotionConstraints.In(_scene).ToList();
            return TestScene.AddMotionConstraints(simulation, _scene).ToDictionary(b => motions.IndexOf(b.Source), b => b.Drive);
        }

        /// <summary>
        /// Ändrar styrkan och dämpningen i ett pågående test efter rörelsen i scenen, när de ändras i egenskapsfönstret,
        /// utan att testet stannar.
        /// </summary>
        private void TuneSceneTestMotion(SceneConstraint motion)
        {
            int index = MotionConstraints.In(_scene).ToList().IndexOf(motion);
            if (_sceneTest?.Drives.TryGetValue(index, out var drive) != true) return;
            drive!.Strength = MotionConstraints.StrengthOf(motion);
            drive.Damping = MotionConstraints.DampingOf(motion);
        }

        /// <summary>Ett steg med timern: simuleringen går fram den tid som har gått, högst 1/30 s.</summary>
        private void StepSceneTest()
        {
            if (_sceneTest is not { } test) { _sceneTestTimer.Stop(); return; }
            float dt = MathF.Min((float)_sceneTestClock.Elapsed.TotalSeconds, SceneTestMaxStep);
            _sceneTestClock.Restart();
            if (dt <= 0f || WindowState == FormWindowState.Minimized) return;
            test.Simulation.Step(dt);
            WriteBackSceneTest(test);
        }

        /// <summary>
        /// Skriver simuleringens positioner och radier till editorns Verlets och ritar om. Scenen räknas som ändrad,
        /// eftersom Verletarna har flyttats; Reset View ställer tillbaka det.
        /// </summary>
        private void WriteBackSceneTest(SceneTest test)
        {
            int count = Math.Min(test.Targets.Count, test.Simulation.Verlets.Count);
            for (int i = 0; i < count; i++)
            {
                test.Targets[i].Position = test.Simulation.Verlets[i].Position;
                test.Targets[i].Radius = test.Simulation.Verlets[i].Radius;
            }
            sceneView.PositionsChanged();
            // Egenskapsfönstret visar markerade Verlets position; det följer med ungefär tio gånger per sekund.
            if (++_sceneTestFrames % 6 == 0 || !SceneTestRunning) propertyGrid.Refresh();
            if (!_dirty)
            {
                _dirty = true;
                UpdateTitleAndStatus();
            }
        }

        /// <summary>
        /// Stoppar simuleringen när användaren ändrar scenen. Den byggs om från scenen när Iterate startar den igen;
        /// läget som Reset View ställer tillbaka finns kvar.
        /// </summary>
        private void PauseSceneTest()
        {
            if (_sceneTest is not { } test) return;
            if (SceneTestRunning) sceneView.SetStatusMessage("Testet står still, eftersom scenen ändras. Iterate (F6) startar det igen.");
            _sceneTestTimer.Stop();
            test.RunAfterStep = false;
            test.Stale = true;
        }

        /// <summary>
        /// Test > Reset View (F7): stoppar simuleringen och ställer tillbaka exakt det läge som sparades när Iterate
        /// startade: alla Verlets, med positioner, radier och övriga egenskaper, och alla constraints, även sådant som har
        /// lagts till, tagits bort eller ändrats efteråt; simuleringens tillstånd med varje Verlets hastighet, så att nästa
        /// Iterate fortsätter precis därifrån; om scenen var ändrad; och vyn. Markeringen tas bort, eftersom scenens Verlets
        /// byts ut mot de sparade.
        /// </summary>
        private void ResetSceneTest()
        {
            if (_sceneTestSnapshot is not { } snapshot)
            {
                sceneView.SetStatusMessage("Reset View: det finns inget sparat läge. Det sparas när Test > Iterate (F6) startar.");
                return;
            }
            _sceneTestTimer.Stop();

            Scene saved;
            try
            {
                saved = Scene.FromJson(snapshot.SceneJson);
            }
            catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException)
            {
                MessageBox.Show(this, $"Det sparade läget kunde inte läsas:\n\n{ex.Message}", "Reset View", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            sceneView.ClearSelection();
            _scene.Verlets.Clear();
            _scene.Verlets.AddRange(saved.Verlets);
            _scene.Constraints.Clear();
            _scene.Constraints.AddRange(saved.Constraints);

            // Simuleringen är den som läget sparades från, och hör ihop med de sparade Verletarna i samma ordning.
            snapshot.Simulation.RestoreState(snapshot.State);
            _sceneTest = new SceneTest
            {
                Simulation = snapshot.Simulation,
                Targets = _scene.Verlets.ToList(),
                Drives = snapshot.Drives, // så att styrkan och dämpningen i egenskapsfönstret gäller dem
            };
            _steppedSinceSnapshot = false;

            sceneView.PositionsChanged();
            sceneView.Zoom = snapshot.Zoom;
            sceneView.ViewCenter = snapshot.Center;
            _dirty = snapshot.Dirty;
            UpdatePanel();
            UpdateTitleAndStatus();
            propertyGrid.Refresh();
            sceneView.SetStatusMessage("Reset View: scenen står som när Iterate startade.");
        }

        /// <summary>Avslutar testet och glömmer det sparade läget, t.ex. när en annan scen öppnas.</summary>
        private void EndSceneTest()
        {
            _sceneTestTimer.Stop();
            _sceneTest = null;
            _sceneTestSnapshot = null;
            _steppedSinceSnapshot = false;
        }

        /// <summary>
        /// Test > Step (F9) slås på eller av: simuleringen står still medan Step är aktivt, och Iterate tar då ett steg i
        /// taget. Gick den när Step slogs på går den igen när Step stängs av.
        /// </summary>
        private void ToggleSceneTestStep()
        {
            if (_sceneTest is not { } test) return;
            if (testStepMenuItem.Checked)
            {
                if (SceneTestRunning)
                {
                    test.RunAfterStep = true;
                    _sceneTestTimer.Stop();
                    sceneView.SetStatusMessage("Test > Step: simuleringen står still. Iterate (F6) tar ett steg i taget.");
                }
            }
            else if (test.RunAfterStep && !test.Stale)
            {
                test.RunAfterStep = false;
                _sceneTestClock.Restart();
                _sceneTestTimer.Start();
                sceneView.SetStatusMessage("Test går igen.");
            }
        }
    }
}

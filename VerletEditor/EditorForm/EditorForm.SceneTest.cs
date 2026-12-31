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
            public required Simulation Simulation { get; init; }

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
        private sealed record SceneTestSnapshot(string SceneJson, Simulation Simulation,
                                                SimulationState State, bool Dirty, float Zoom, Vector2 Center,
                                                Dictionary<int, MotionConstraint> Drives, Dictionary<int, (float Steer, (System.Numerics.Vector3, float) Grip, bool Released)> Steers,
                                                IReadOnlyDictionary<int, System.Numerics.Vector3>? Velocities, Dictionary<int, SceneFacing.State> Facing,
                                                SceneTurn.State Turn);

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
            sceneView.TestRunning = () => SceneTestRunning;
            sceneView.TurnInTest = TurnInSceneTest;
            sceneView.StateBeforeDrag = StateBeforeDrag;
            sceneView.BodyReleaseRequested += (_, motion) => ReleaseMotion(motion);
        }

        /// <summary>
        /// Innan musen ändrar scenen: det som ställer tillbaka testet och om scenen är ändrad, när Esc avbryter. Scenen är då redan
        /// tillbaka, så att simuleringen stämmer med den och kan gå vidare där den stannade.
        /// </summary>
        private Action StateBeforeDrag()
        {
            var test = _sceneTest;
            var (dirty, running, velocities) = (_dirty, SceneTestRunning, sceneView.Velocities);
            var (stale, runAfterStep) = (test?.Stale ?? false, test?.RunAfterStep ?? false);
            return () =>
            {
                _dirty = dirty;
                UpdateTitleAndStatus();
                if (test == null || test != _sceneTest) return;
                (test.Stale, test.RunAfterStep) = (stale, runAfterStep);
                sceneView.Velocities = velocities;
                if (!running) return;
                _sceneTestClock.Restart();
                _sceneTestTimer.Start();
            };
        }

        /// <summary>
        /// Shift och musen vrider den yttersta Verleten medan testet går, eller stegas: allt med dessa <paramref name="ids"/> vrids runt
        /// <paramref name="center"/> i simuleringen, som går vidare. False om inget test går; då ändras scenen i stället.
        /// </summary>
        private bool TurnInSceneTest(HashSet<int> ids, Vector3 center, Quaternion turn)
        {
            if (_sceneTest is not { Stale: false } test || !(SceneTestRunning || _steppedSinceSnapshot)) return false;
            var moved = Enumerable.Range(0, Math.Min(test.Targets.Count, test.Simulation.Verlets.Count)).Where(i => ids.Contains(test.Targets[i].Id)).ToList();
            test.Simulation.Turn([.. moved.Select(i => test.Simulation.Verlets[i])], center, turn);
            foreach (int i in moved) test.Targets[i].Position = test.Simulation.Verlets[i].Position;
            sceneView.PositionsChanged();
            return true;
        }

        /// <summary>
        /// Ett klick på en kropp medan testet går, eller Ctrl + Shift-klick också när det stegas med Test > Step, stänger av dess rörelse
        /// <paramref name="motion"/>, så att den bara följer fysiken och faller ihop; se <see cref="MotionConstraint.Release"/>.
        /// Andra kroppar går vidare. Rörelsen finns kvar i scenen, och är på igen efter Reset View eller när testet byggs om.
        /// </summary>
        private void ReleaseMotion(SceneConstraint motion)
        {
            if (_sceneTest is not { Stale: false } test || !(SceneTestRunning || _steppedSinceSnapshot))
            {
                sceneView.SetStatusMessage("Ett klick får gubben att falla ihop medan testet går. Starta det med F5.");
                return;
            }
            int index = MotionConstraints.In(_scene).ToList().IndexOf(motion);
            if (!test.Drives.TryGetValue(index, out var drive) || drive.Released) return;
            drive.Release();
            sceneView.SetStatusMessage("Test: gubbens rörelse är avstängd. Reset View (F7) ställer tillbaka den.");
        }

        /// <summary>
        /// Test > Iterate (F5): simulerar editorns scen direkt i huvudfönstret, med gravitation, scenens constraints och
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
                WriteBackSceneTest(test, SceneTestStep);
                sceneView.SetStatusMessage($"Test: ett steg, tid {test.Simulation.Time:0.000} s. Reset View (F7) ställer tillbaka läget före stegen.");
                return;
            }

            SaveSceneTestSnapshot(test);
            _steppedSinceSnapshot = false;
            _sceneTestClock.Restart();
            _sceneTestTimer.Start();
            sceneView.SetStatusMessage("Test går. Reset View (F7) stoppar och ställer tillbaka läget när Iterate startade.");
        }

        /// <summary>
        /// Bildrutan i rörelsefilen som rörelsen <paramref name="motion"/> spelar just nu i testet, räknad från 1, eller
        /// null om inget test har byggts för den. Visas i egenskapsfönstret, se <see cref="MotionConstraintProperties"/>.
        /// </summary>
        private int? CurrentFrameOf(SceneConstraint motion)
        {
            if (_sceneTest is not { } test) return null;
            int index = MotionConstraints.In(_scene).ToList().IndexOf(motion);
            return test.Drives.TryGetValue(index, out var drive) ? drive.FrameIndex + 1 : null;
        }

        /// <summary>
        /// Energin i testet just nu, i joule, för egenskapsfönstret, se <see cref="MotionConstraintProperties"/>: hela
        /// simuleringens rörelseenergi, summan av ½·m·v² över alla rörliga Verlets, och rörelseenergin och lägesenergin
        /// (m·g·y, räknat från y = 0) för kroppen med rörelsen <paramref name="motion"/>, roten och lederna. Null om inget
        /// test har byggts.
        /// </summary>
        private MotionEnergy? EnergyOf(SceneConstraint motion)
        {
            if (_sceneTest is not { } test) return null;
            var sim = test.Simulation;
            float g = -sim.Gravity.Y;
            static float Kinetic(VerletCore.Verlet v) => v.InverseMass > 0f ? 0.5f * v.Mass * v.Velocity.LengthSquared() : 0f;
            float sceneKinetic = sim.Verlets.SelectMany(v => v.SelfAndDescendants()).Sum(Kinetic);
            int index = MotionConstraints.In(_scene).ToList().IndexOf(motion);
            if (!test.Drives.TryGetValue(index, out var drive)) return new MotionEnergy(sceneKinetic, null, null);
            var body = drive.Body.Select(b => b.Verlet).Where(v => v.InverseMass > 0f).ToList();
            return new MotionEnergy(sceneKinetic, body.Sum(Kinetic), body.Sum(v => v.Mass * g * v.Position.Y));
        }

        /// <summary>Sparar hela scenens läge just nu, se <see cref="SceneTestSnapshot"/>.</summary>
        private void SaveSceneTestSnapshot(SceneTest test) =>
            _sceneTestSnapshot = new SceneTestSnapshot(_scene.ToJson(), test.Simulation, test.Simulation.SaveState(), _dirty,
                                                       sceneView.Zoom, sceneView.ViewCenter,
                                                       test.Drives, test.Drives.ToDictionary(d => d.Key, d => (d.Value.Steer, d.Value.GripState, d.Value.Released)),
                                                       sceneView.Velocities, sceneView.Facing.Save(), sceneView.Turn.Save());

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
                var simulation = new Simulation();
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
        private Dictionary<int, MotionConstraint> AddMotionConstraints(Simulation simulation)
        {
            var motions = MotionConstraints.In(_scene).ToList();
            return TestScene.AddMotionConstraints(simulation, _scene).ToDictionary(b => motions.IndexOf(b.Source), b => b.Drive);
        }

        /// <summary>Ett steg med timern: simuleringen går fram den tid som har gått, högst 1/30 s.</summary>
        private void StepSceneTest()
        {
            if (_sceneTest is not { } test) { _sceneTestTimer.Stop(); return; }
            float dt = MathF.Min((float)_sceneTestClock.Elapsed.TotalSeconds, SceneTestMaxStep);
            _sceneTestClock.Restart();
            if (dt <= 0f || WindowState == FormWindowState.Minimized) return;
            test.Simulation.Step(dt);
            WriteBackSceneTest(test, dt);
        }

        /// <summary>
        /// Skriver simuleringens positioner och radier till editorns Verlets och ritar om. Scenen räknas som ändrad,
        /// eftersom Verletarna har flyttats; Reset View ställer tillbaka det.
        /// </summary>
        private void WriteBackSceneTest(SceneTest test, float seconds)
        {
            ShowSceneTestVelocities(test, seconds); // före positionerna, som den jämför med
            int count = Math.Min(test.Targets.Count, test.Simulation.Verlets.Count);
            for (int i = 0; i < count; i++)
            {
                test.Targets[i].Position = test.Simulation.Verlets[i].Position;
                test.Targets[i].Radius = test.Simulation.Verlets[i].Radius;
            }
            sceneView.Turn.Roll(test.Targets, test.Simulation.Verlets);
            sceneView.PositionsChanged();
            // Egenskapsfönstret visar markerade Verlets position; det följer med ungefär tio gånger per sekund, utom medan
            // användaren skriver i det: en uppdatering då kastar det som skrivs, t.ex. en ny dämpning, innan det har satts.
            if ((++_sceneTestFrames % 6 == 0 || !SceneTestRunning) && !propertyGrid.ContainsFocus) propertyGrid.Refresh();
            if (!_dirty)
            {
                _dirty = true;
                UpdateTitleAndStatus();
            }
        }

        /// <summary>
        /// Visar varje Verlets hastighet i m/s i vyn, efter varje steg: en svart pil från varje Verlet med inre Verlets, se
        /// <see cref="SceneView.Velocities"/>. En Verlet utan inre Verlets har den
        /// hastighet som den verkligen flyttades med i steget, som tog <paramref name="seconds"/>: skillnaden mellan
        /// simuleringens position och den som scenen har kvar från förra steget. Simuleringens hastighet räcker inte: en
        /// rörelse flyttar gubben framåt utan att det blir en hastighet, så pilen kunde peka bakåt. En Verlet med inre
        /// Verlets, till exempel en kropps omslutande Verlet, har medelvärdet av sina inre Verlets hastigheter, rekursivt:
        /// en inre Verlet som själv har inre Verlets räknas med sitt eget medelvärde. Simuleringens egen hastighet för en
        /// sådan Verlet används inte, eftersom den inte följer kroppen; en omslutande Verlet får till exempel sin plats av
        /// editorn efter lederna. Editorns Verlets ligger i samma ordning som simuleringens.
        /// </summary>
        private void ShowSceneTestVelocities(SceneTest test, float seconds)
        {
            int count = Math.Min(test.Targets.Count, test.Simulation.Verlets.Count);
            var own = new Dictionary<int, System.Numerics.Vector3>(count);
            for (int i = 0; i < count; i++)
                own[test.Targets[i].Id] = (test.Simulation.Verlets[i].Position - test.Targets[i].Position) / seconds;
            var children = test.Targets.Take(count).Where(v => v.Parent is int p && own.ContainsKey(p)).ToLookup(v => v.Parent!.Value, v => v.Id);

            var velocities = new Dictionary<int, System.Numerics.Vector3>(count);
            var visiting = new HashSet<int>();
            System.Numerics.Vector3 VelocityOf(int id)
            {
                if (velocities.TryGetValue(id, out var known)) return known;
                var inner = children[id].ToList();
                // En Verlet utan inre, eller en som skulle ingå i sig själv i en ring av föräldrar, har sin egen hastighet.
                if (inner.Count == 0 || !visiting.Add(id)) return velocities[id] = own[id];
                var sum = System.Numerics.Vector3.Zero;
                foreach (int child in inner) sum += VelocityOf(child);
                visiting.Remove(id);
                return velocities[id] = sum / inner.Count;
            }
            foreach (int id in own.Keys) VelocityOf(id);
            // Pilen och huvudets riktning kommer ur samma utjämnade hastighet, se SceneFacing.
            foreach (var body in children) velocities[body.Key] = sceneView.Facing.Update(body.Key, velocities[body.Key], seconds);
            sceneView.Velocities = velocities;
        }

        /// <summary>
        /// Stoppar simuleringen när användaren ändrar scenen. Den byggs om från scenen när Iterate startar den igen;
        /// läget som Reset View ställer tillbaka finns kvar.
        /// </summary>
        private void PauseSceneTest()
        {
            if (_sceneTest is not { } test) return;
            if (SceneTestRunning) sceneView.SetStatusMessage("Testet står still, eftersom scenen ändras. Iterate (F5) startar det igen.");
            _sceneTestTimer.Stop();
            test.RunAfterStep = false;
            test.Stale = true;
            // Simuleringen byggs om från scenen när den startar igen, och då står alla Verlets still.
            sceneView.Velocities = null;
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
                sceneView.SetStatusMessage("Reset View: det finns inget sparat läge. Det sparas när Test > Iterate (F5) startar.");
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
                Drives = snapshot.Drives, // se nedan
            };
            // Simuleringens rörelser läser styrkan och dämpningen från scenens rörelser, som nu är de återställda;
            // annars skulle en ändring i egenskapsfönstret efter Reset View inte nå dem.
            var motions = MotionConstraints.In(_scene).ToList();
            foreach (var (index, drive) in snapshot.Drives)
            {
                drive.Settings = index >= 0 && index < motions.Count ? motions[index] : null;
                // Kroppen går åt det håll den gick när läget sparades, se MotionConstraint.Steer, och en rörelse som har
                // stängts av efteråt är på igen, se ReleaseMotion.
                (drive.Steer, drive.GripState, drive.Released) = snapshot.Steers.GetValueOrDefault(index);
            }
            _steppedSinceSnapshot = false;

            sceneView.Velocities = snapshot.Velocities;
            sceneView.Facing.Restore(snapshot.Facing);
            sceneView.Turn.Restore(snapshot.Turn);
            sceneView.PositionsChanged(keep: true);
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
            sceneView.Velocities = null;
            sceneView.Facing.Clear();
            sceneView.Turn.Clear();
            _sceneTestSnapshot = null;
            _steppedSinceSnapshot = false;
        }

        /// <summary>
        /// Test > Step (Insert) slås på eller av: simuleringen står still medan Step är aktivt, och Iterate tar då ett steg i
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
                    sceneView.SetStatusMessage("Test > Step: simuleringen står still. Iterate (F5) tar ett steg i taget.");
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

using System.Diagnostics;
using System.Numerics;

namespace VerletEditor
{
    // Test > Iterate Body, Step och Reset View för den editerade Bodyn, direkt i huvudfönstret.
    public partial class EditorForm
    {
        /// <summary>
        /// Ett test av den editerade Bodyn i huvudfönstret: simuleringen, som byggs ur editorns scen med en
        /// <see cref="TestBody"/> runt Bodyn, och det som Reset View ställer tillbaka.
        /// </summary>
        private sealed class BodyTest
        {
            /// <summary>Simuleringen. Dess första Verlets hör till <see cref="Targets"/>, i samma ordning; sist ligger TestBody.</summary>
            public required VerletSimulation.Simulation Simulation { get; set; }

            /// <summary>Editorns Verlets som simuleringen byggdes ur, i samma ordning som simuleringens första.</summary>
            public required List<SceneVerlet> Targets { get; set; }

            public required TestBody TestBody { get; set; }

            /// <summary>Simuleringens Verlets i den editerade Bodyn, alla utom TestBody: de som Shift + drag flyttar.</summary>
            public required List<Verlet> Body { get; set; }

            /// <summary>Om scenen har redigerats sedan simuleringen byggdes, så att den måste byggas om innan den startas igen.</summary>
            public bool Stale { get; set; }

            /// <summary>Om simuleringen ska gå igen när Test > Step stängs av, eller när Shift + drag är klart.</summary>
            public bool RunAfterStep { get; set; }

            /// <summary>Läget före testet, som Reset View ställer tillbaka.</summary>
            public required BodyTestBefore Before { get; init; }
        }

        // Testet i huvudfönstret, eller null.
        private BodyTest? _bodyTest;

        private readonly System.Windows.Forms.Timer _bodyTestTimer = new() { Interval = 15 };
        private readonly Stopwatch _bodyTestClock = new();
        private int _bodyTestRefresh;

        /// <summary>Kopplar Shift + drag, redigering och timern för testet i huvudfönstret. Anropas en gång, från konstruktorn.</summary>
        private void InitBodyTest()
        {
            _bodyTestTimer.Tick += (_, _) => StepBodyTest();
            sceneView.ShiftDragged += OnBodyTestShiftDragged;
            sceneView.ShiftDragEnded += OnBodyTestShiftDragEnded;
            // Börjar användaren flytta något i scenen står testet still, och byggs om när det startas igen.
            sceneView.DragStarted += () => PauseBodyTest(stale: true);
            FormClosed += (_, _) => _bodyTestTimer.Stop();
        }

        /// <summary>Om simuleringen i huvudfönstret går.</summary>
        private bool BodyTestRunning => _bodyTestTimer.Enabled;

        /// <summary>
        /// Test > Iterate Body (F6) i huvudfönstret: startar ett test av den editerade Bodyn direkt i editorns vy. Första
        /// gången sparas varje Verlets position, den yttersta Bodyns läge och vyn, så att Reset View kan ställa tillbaka
        /// dem. Simuleringen byggs ur editorns scen med en <see cref="TestBody"/> runt den editerade Bodyn, med
        /// <see cref="TestBodyScale"/> gånger dess radie och samma mittpunkt, som ligger still och ritas som en blå ring;
        /// se <see cref="AddTestBody"/> och <see cref="InstallTestBody(VerletSimulation.Simulation, Scene, SceneVerlet, List{SceneVerlet}, SceneBodyKind)"/>.
        /// Gravitationen verkar på Bodyns Verlets, som faller ner mot TestBodys botten, och positionerna skrivs tillbaka
        /// till editorns Verlets i varje steg. Vyn zoomas så att hela TestBody syns. Har scenen redigerats sedan
        /// simuleringen byggdes byggs den om från scenen som den är nu; läget före testet behålls. Medan Test > Step är
        /// aktivt står den kvar, och startas när Step stängs av.
        /// </summary>
        private void StartBodyTest()
        {
            if (_bodyTest == null)
            {
                var before = new BodyTestBefore(
                    _scene.Verlets.ToDictionary<SceneVerlet, SceneVerlet, Vector3>(v => v, v => v.Position, ReferenceEqualityComparer.Instance),
                    _scene.RootBody is { } root ? (root.Position, root.Radius) : null,
                    _dirty, sceneView.Zoom, sceneView.ViewCenter);
                if (!sceneView.UpdateBodies()) return;
                if (BuildBodyTest(before, null) is not { } test) return;
                _bodyTest = test;
                sceneView.ShiftDragEnabled = true;
                sceneView.FrameCircle(test.TestBody.Position, test.TestBody.Radius);
            }
            else if (_bodyTest.Stale)
            {
                if (!sceneView.UpdateBodies()) return;
                // TestBody ligger kvar där den låg, med samma radie, även om kroppen har fallit.
                if (BuildBodyTest(_bodyTest.Before, (_bodyTest.TestBody.Position, _bodyTest.TestBody.Radius)) is not { } rebuilt) return;
                _bodyTest = rebuilt;
            }

            if (testStepMenuItem.Checked)
            {
                _bodyTest.RunAfterStep = true;
                sceneView.SetStatusMessage("Test: står still medan Test > Step är aktivt, och går när Step stängs av. " + BodyTestText(_bodyTest));
                return;
            }
            _bodyTestClock.Restart();
            _bodyTestTimer.Start();
            sceneView.SetStatusMessage("Test går. Shift + drag flyttar kroppen, Reset View (F7) ställer tillbaka den. " + BodyTestText(_bodyTest));
        }

        /// <summary>Läget före testet, som Reset View ställer tillbaka.</summary>
        private sealed record BodyTestBefore(Dictionary<SceneVerlet, Vector3> Positions, (Vector3 Position, float Radius)? Root,
                                             bool Dirty, float Zoom, Vector2 Center);

        /// <summary>
        /// Bygger simuleringen för testet i huvudfönstret ur editorns scen, som den är nu, och sätter TestBody-ringen i vyn.
        /// Null, med ett felmeddelande, om den inte går att bygga, t.ex. om den editerade Bodyn inte har några Verlets.
        /// </summary>
        private BodyTest? BuildBodyTest(BodyTestBefore before, (Vector3 Position, float Radius)? keepTestBody)
        {
            var kind = _scene.RootBody?.Body ?? SceneBodyKind.Inner;
            try
            {
                var scene = TestSceneFromJson(_scene.ToJson(), out var rootConstraints);
                var container = AddTestBody(scene, kind, null, out var edited);
                var built = SceneBuilder.Build(scene);
                var simulation = new VerletSimulation.Simulation();
                simulation.Verlets.AddRange(built.Verlets);
                simulation.Constraints.AddRange(built.Constraints);
                if (InstallTestBody(simulation, scene, container, edited, kind) is not { } testBody)
                    throw new InvalidDataException("TestBody gick inte att lägga runt den editerade Bodyn.");
                if (keepTestBody is { } keep)
                {
                    testBody.Position = keep.Position;
                    testBody.PreviousPosition = keep.Position;
                    testBody.Radius = keep.Radius;
                }
                if (!TestCollisions.Install(simulation, scene))
                    sceneView.SetStatusMessage("Testet körs utan kollisioner, eftersom de inte gick att lägga till.");
                AddRootConstraints(simulation, scene, rootConstraints, edited, kind, _scene.RootBody?.Id ?? 0);

                var targets = _scene.Verlets.ToList();
                sceneView.TestRing = (testBody.Position, testBody.Radius);
                return new BodyTest
                {
                    Simulation = simulation,
                    Targets = targets,
                    TestBody = testBody,
                    Body = simulation.Verlets.Take(targets.Count).ToList(),
                    Before = before
                };
            }
            catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException or KeyNotFoundException)
            {
                MessageBox.Show(this, $"Testet kunde inte startas:\n\n{ex.Message}", "Test", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
        }

        /// <summary>Ett steg i testet: simuleringen går fram den tid som har gått, högst 1/30 s, och positionerna skrivs till scenen.</summary>
        private void StepBodyTest()
        {
            if (_bodyTest is not { } test) { _bodyTestTimer.Stop(); return; }
            float dt = MathF.Min((float)_bodyTestClock.Elapsed.TotalSeconds, 1f / 30f);
            _bodyTestClock.Restart();
            if (WindowState != FormWindowState.Minimized) test.Simulation.Step(dt);
            WriteBackBodyTest(test);
        }

        /// <summary>
        /// Skriver simuleringens positioner till editorns Verlets, räknar om kropparna och ritar om. Scenen räknas som
        /// ändrad, eftersom Verletarna har flyttats; Reset View ställer tillbaka det.
        /// </summary>
        private void WriteBackBodyTest(BodyTest test)
        {
            for (int i = 0; i < test.Targets.Count && i < test.Simulation.Verlets.Count; i++)
                test.Targets[i].Position = test.Simulation.Verlets[i].Position;
            if (SceneBodies.Validate(_scene) == null) SceneBodies.Update(_scene);
            sceneView.PositionsChanged();
            // Egenskapsfönstret visar markerade Verlets position; det följer med ungefär tio gånger per sekund.
            if (++_bodyTestRefresh % 6 == 0) propertyGrid.Refresh();
            if (!_dirty)
            {
                _dirty = true;
                UpdateTitleAndStatus();
            }
        }

        /// <summary>
        /// Stoppar simuleringen i huvudfönstret utan att ställa tillbaka något. Med <paramref name="stale"/> har scenen
        /// redigerats, eller ska redigeras, och simuleringen byggs om från scenen när testet startas igen.
        /// </summary>
        private void PauseBodyTest(bool stale)
        {
            if (_bodyTest is not { } test) return;
            if (BodyTestRunning) sceneView.SetStatusMessage("Testet står still, eftersom scenen ändras. Iterate Body (F6) startar det igen.");
            _bodyTestTimer.Stop();
            test.RunAfterStep = false;
            if (stale) test.Stale = true;
        }

        /// <summary>
        /// Shift + drag under testet: flyttar alla Verlets i den editerade Bodyn lika mycket, i vyns plan, med förra
        /// positionen, så att de inte får fart av flytten. Simuleringen står still under tiden, och TestBody ligger kvar.
        /// </summary>
        private void OnBodyTestShiftDragged(Vector3 move)
        {
            if (_bodyTest is not { } test) return;
            if (test.Stale) return; // simuleringen hör inte längre ihop med scenen; Iterate Body bygger om den först
            if (BodyTestRunning) _bodyTestTimer.Stop();
            foreach (var v in test.Body)
            {
                v.Position += move;
                v.PreviousPosition += move;
            }
            WriteBackBodyTest(test);
        }

        /// <summary>
        /// När musen släpps efter Shift + drag: kroppens hastighet nollställs, så att den inte kastas iväg, och testet
        /// går, så att gravitationen genast verkar igen och kroppen faller mot TestBodys botten. Medan Test > Step är
        /// aktivt startas det först när Step stängs av.
        /// </summary>
        private void OnBodyTestShiftDragEnded()
        {
            if (_bodyTest is not { } test || test.Stale) return;
            foreach (var v in test.Body)
            {
                v.PreviousPosition = v.Position;
                v.Velocity = Vector3.Zero;
            }
            StartBodyTest();
        }

        /// <summary>
        /// Test > Reset View (F7) i huvudfönstret: stoppar testet och ställer tillbaka det som sparades när det startades:
        /// varje Verlets position, den yttersta Bodyns läge, om scenen var ändrad, och vyn. TestBody-ringen försvinner.
        /// Verlets som har lagts till under testet ligger kvar där de är. Utan test görs ingenting.
        /// </summary>
        private void ResetBodyTest()
        {
            if (_bodyTest is not { } test)
            {
                sceneView.SetStatusMessage("Reset View: det finns inget test att ställa tillbaka. Starta ett med Test > Iterate Body (F6).");
                return;
            }
            EndBodyTest();
            foreach (var (verlet, position) in test.Before.Positions)
                if (_scene.Verlets.Contains(verlet)) verlet.Position = position;
            if (test.Before.Root is { } root && _scene.RootBody != null)
                (_scene.RootBody.Position, _scene.RootBody.Radius) = root;
            sceneView.PositionsChanged();
            sceneView.Zoom = test.Before.Zoom;
            sceneView.ViewCenter = test.Before.Center;
            _dirty = test.Before.Dirty;
            UpdatePanel();
            sceneView.SetStatusMessage("Reset View: kroppen står där den stod före testet.");
        }

        /// <summary>Avslutar testet i huvudfönstret utan att ställa tillbaka något, t.ex. när en annan scen öppnas.</summary>
        private void EndBodyTest()
        {
            _bodyTestTimer.Stop();
            _bodyTest = null;
            sceneView.TestRing = null;
            sceneView.ShiftDragEnabled = false;
        }

        /// <summary>Test > Step slås på eller av: testet i huvudfönstret står still medan Step är aktivt, och går igen efteråt.</summary>
        private void ToggleBodyTestStep(bool stepping)
        {
            if (_bodyTest is not { } test) return;
            if (stepping)
            {
                if (BodyTestRunning) test.RunAfterStep = true;
                _bodyTestTimer.Stop();
            }
            else if (test.RunAfterStep)
            {
                test.RunAfterStep = false;
                StartBodyTest();
            }
        }

        /// <summary>TestBodys radie och mittpunkt, som text i statusraden.</summary>
        private static string BodyTestText(BodyTest test)
        {
            var c = test.TestBody.Position;
            return $"TestBody: r {test.TestBody.Radius:0.000} m, mitt x {c.X:0.000} y {c.Y:0.000} z {c.Z:0.000} m.";
        }
    }
}

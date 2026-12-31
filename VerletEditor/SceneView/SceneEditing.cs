using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Ändringar av scenen i SceneView som gäller hela markeringen eller ett helt skelett: ta bort, duplicera och importera.</summary>
    internal sealed class SceneEditing
    {
        private readonly SceneView _owner;

        internal SceneEditing(SceneView owner) => _owner = owner;

        /// <summary>
        /// Tar bort det markerade: de markerade constraints, ytorna och volymerna, och de markerade Verlets tillsammans med
        /// alla constraints, ytor och volymer de ingår i. En sort som är false tas inte bort, som när Remove i menyerna Verlet,
        /// Surface, Volume och Constraint bara tar bort sin sort. Ligger de markerade på olika nivåer frågar den först, se
        /// <see cref="RemovalConfirmed"/>.
        /// </summary>
        public void DeleteSelected(bool verlets = true, bool constraints = true, bool surfaces = true, bool volumes = true)
        {
            if (_owner.Scene == null) return;
            var removeVerlets = verlets ? _owner.Selection._selectedVerlets.ToList() : [];
            // En låst Verlet, eller en som innehåller en låst, tas inte bort, och då inte heller något annat.
            if (removeVerlets.Count > 0 && _owner.Locks.RemoveBlocked(removeVerlets) is { } blocked)
            {
                _owner.SetStatusMessage(blocked);
                return;
            }
            if (!RemovalConfirmed(removeVerlets)) return;
            int removedConstraints = constraints ? _owner.Scene.Constraints.RemoveAll(_owner.Selection.IsSelectedConstraint) : 0;
            var removedFigures = _owner.Scene.Figures.Where(f => (f.IsVolume ? volumes : surfaces) && _owner.Selection.IsSelectedFigure(f)).ToList();
            if (removeVerlets.Count == 0 && removedConstraints == 0 && removedFigures.Count == 0)
            {
                if (_owner.Selection.RootSelected) _owner.SetStatusMessage("Root är scenens översta nivå och går inte att ta bort.");
                return;
            }

            // En sammansatt Verlet tas bort tillsammans med allt den innehåller.
            var ids = _owner.Composites.WithDescendants(removeVerlets).Select(v => v.Id).ToHashSet();
            removedConstraints += _owner.Scene.Constraints.RemoveAll(c => ids.Contains(c.A) || ids.Contains(c.B) || (c.Joint is int j && ids.Contains(j)));
            removedFigures = [.. removedFigures.Union(_owner.Scene.Figures.Where(f => f.Corners.Any(ids.Contains)))];
            _owner.Scene.Figures.RemoveAll(removedFigures.Contains);
            removedConstraints += _owner.Scene.DropBrokenTouches();
            _owner.Scene.Verlets.RemoveAll(v => ids.Contains(v.Id));
            _owner.Scene.DropBrokenTwists();

            string removed = SceneFigure.Count(removedFigures), also = removed != "" ? $" och {removed}" : "";
            string and = removed != "" ? "," : " och";
            _owner.SetStatusMessage(removeVerlets.Count switch
            {
                0 => removedConstraints == 0 ? $"{removed} togs bort." : $"{removedConstraints} constraints{also} togs bort.",
                1 => $"Verlet {removeVerlets[0].Id}{and} {removedConstraints} constraints{also} togs bort.",
                _ => $"{removeVerlets.Count} Verlets{and} {removedConstraints} constraints{also} togs bort."
            });

            // Det som inte togs bort är fortfarande markerat.
            var keepVerlets = _owner.Selection._selectedVerlets.Where(v => !ids.Contains(v.Id)).ToList();
            var remaining = new HashSet<SceneConstraint>(_owner.Scene.Constraints, ReferenceEqualityComparer.Instance);
            var keepConstraints = _owner.Selection._selectedConstraints.Where(remaining.Contains).ToList();
            var keepFigures = _owner.Selection._selectedFigures.Where(_owner.Scene.Figures.Contains).ToList();
            _owner.Selection.SetSelection(keepVerlets, keepConstraints, SceneSelection.LastOf(keepVerlets, keepConstraints, keepFigures), keepFigures);
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        /// <summary>
        /// Varnar när Verlets som ska tas bort ligger på olika nivåer i trädet, till exempel skålen och bollarna i den efter Select All:
        /// en yttre tar med sig allt inuti sig, även det som inte är markerat. False om användaren ångrar sig.
        /// </summary>
        private bool RemovalConfirmed(List<SceneVerlet> selected)
        {
            if (selected.Count < 2 || _owner.ConfirmRemoval == null) return true;
            var byId = _owner.Scene!.Verlets.ToDictionary(v => v.Id);
            int Level(SceneVerlet verlet)
            {
                int level = 1;
                while (level <= byId.Count && verlet.Parent is int parent && byId.TryGetValue(parent, out var outer)) (verlet, level) = (outer, level + 1);
                return level;
            }

            var levels = selected.GroupBy(Level).OrderBy(g => g.Key).ToList();
            if (levels.Count < 2) return true;
            var marked = selected.Select(v => v.Id).ToHashSet();
            var unmarked = _owner.Composites.WithDescendants(selected).Where(v => !marked.Contains(v.Id)).Select(v => v.Id).Distinct().Order().ToList();

            string Names(List<int> ids) => ids.Count <= 5 ? $"Verlet {string.Join(", ", ids)}" : $"{ids.Count} Verlets";
            string message = "De markerade Verletarna ligger på olika nivåer:\n\n" +
                string.Join("\n", levels.Select(g => $"    Nivå {g.Key}: {Names([.. g.Select(v => v.Id).Order()])}")) +
                "\n\nEn yttre Verlet tas bort tillsammans med allt som ligger inuti den." +
                (unmarked.Count > 0 ? $" Därför försvinner också {Names(unmarked)}, som inte är markerad{(unmarked.Count > 1 ? "e" : "")}." : "");
            if (_owner.ConfirmRemoval(message + "\n\nVill du ta bort dem ändå?")) return true;
            _owner.SetStatusMessage("Inget togs bort.");
            return false;
        }

        // ---- Cut, Copy och Paste ----

        /// <summary>
        /// Urklippet för Verlet > Cut, Copy och Paste: de urklippta eller kopierade Verlets, med allt de innehåller, och constraints, ytor och volymer mellan dem,
        /// med sina id och positioner. De yttersta har ingen förälder. Det finns kvar när en annan scen öppnas, och kan
        /// klistras in flera gånger.
        /// </summary>
        private Scene? _clipboard;

        /// <summary>
        /// De yttersta Verlets i scenen som är original till urklippet, efter Copy, eller som har klistrats in från det. Är
        /// en av dem markerad vid Paste läggs nästa kopia bredvid den och inte inuti den, så att Copy följt av Paste, en
        /// eller flera gånger, ger kopior sida vid sida.
        /// </summary>
        private readonly HashSet<SceneVerlet> _clipboardTwins = new(ReferenceEqualityComparer.Instance);

        /// <summary>Sant om det finns något att klistra in med Verlet > Paste.</summary>
        public bool CanPaste => _clipboard is { Verlets.Count: > 0 };

        /// <summary>
        /// Verlet > Cut (Ctrl+X): tar bort de markerade Verlets, med allt de innehåller och alla constraints de ingår i,
        /// och lägger dem i urklippet, se <see cref="_clipboard"/>. Constraints mellan de urklippta följer med i
        /// urklippet; constraints mot andra Verlets, t.ex. inuti mot föräldern, tas bara bort. En låst Verlet, eller en
        /// som innehåller en låst, klipps inte ut. Markerade constraints förblir markerade om de finns kvar.
        /// </summary>
        public void CutSelected()
        {
            if (_owner.Scene == null || _owner.Selection._selectedVerlets.Count == 0) return;
            _owner.Adding.CancelPending();
            var selected = _owner.Selection._selectedVerlets.ToList();
            if (_owner.Locks.RemoveBlocked(selected) is { } blocked)
            {
                _owner.SetStatusMessage(blocked);
                return;
            }

            if (!RemovalConfirmed(selected)) return;

            var (cut, involved, clipboard) = FillClipboard(selected);
            var ids = cut.Select(v => v.Id).ToHashSet();

            var removed = new HashSet<SceneConstraint>(involved, ReferenceEqualityComparer.Instance);
            _owner.Scene.Constraints.RemoveAll(removed.Contains);
            _owner.Scene.Figures.RemoveAll(s => s.Corners.Any(ids.Contains));
            _owner.Scene.DropBrokenTouches();
            _owner.Scene.Verlets.RemoveAll(v => ids.Contains(v.Id));
            _owner.Scene.DropBrokenTwists();

            ShowClipboardMessage("klipptes ut", "togs bort", clipboard, involved.Count);

            var keepConstraints = _owner.Selection._selectedConstraints.Where(c => !removed.Contains(c)).ToList();
            _owner.Composites.ResetCompositePositions();
            _owner.Selection.SetSelection([], keepConstraints, keepConstraints.LastOrDefault());
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        /// <summary>
        /// Verlet > Copy (Ctrl+C): lägger samma sak i urklippet som <see cref="CutSelected"/>, men scenen och markeringen
        /// ändras inte. Därför går också en låst Verlet att kopiera.
        /// </summary>
        public void CopySelected()
        {
            if (_owner.Scene == null || _owner.Selection._selectedVerlets.Count == 0) return;
            _owner.Adding.CancelPending();
            var (copied, involved, clipboard) = FillClipboard(_owner.Selection._selectedVerlets.ToList());
            var top = clipboard.Verlets.Where(v => v.Parent == null).Select(v => v.Id).ToHashSet();
            _clipboardTwins.UnionWith(copied.Where(v => top.Contains(v.Id)));
            ShowClipboardMessage("kopierades", "följde inte med", clipboard, involved.Count);
        }

        /// <summary>
        /// Lägger kopior av <paramref name="selected"/>, med allt de innehåller och constraints mellan dem, i urklippet, utan
        /// att ändra scenen. Returnerar också originalen och alla constraints som något av dem ingår i.
        /// </summary>
        private (List<SceneVerlet> originals, List<SceneConstraint> involved, Scene clipboard) FillClipboard(List<SceneVerlet> selected)
        {
            // En markerad Verlet som ligger i en annan markerad följer med den och är inte ytterst i urklippet.
            var originals = _owner.Composites.WithDescendants(selected).DistinctBy(v => v.Id).ToList();
            var ids = originals.Select(v => v.Id).ToHashSet();
            bool Inside(SceneConstraint c) => ids.Contains(c.A) && ids.Contains(c.B) && (c.Joint is not int j || ids.Contains(j)) && (c.Corners == null || c.Corners.All(ids.Contains));
            var involved = _owner.Scene!.Constraints.Where(c => ids.Contains(c.A) || ids.Contains(c.B) || (c.Joint is int j && ids.Contains(j)) || c.Corners?.Any(ids.Contains) == true).ToList();

            var clipboard = new Scene();
            foreach (var v in originals)
            {
                var copy = v.CopyProperties();
                copy.Id = v.Id;
                copy.Position = v.Position;
                copy.Parent = v.Parent is int p && ids.Contains(p) ? p : null;
                clipboard.Verlets.Add(copy);
            }
            clipboard.Constraints.AddRange(involved.Where(Inside).Select(c => c.CopyFor(id => id)));
            clipboard.Figures.AddRange(_owner.Scene.Figures.Where(s => s.Corners.All(ids.Contains)).Select(s => s.CopyFor(id => id)));
            clipboard.DropBrokenTwists();
            _clipboard = clipboard;
            _clipboardTwins.Clear();
            return (originals, involved, clipboard);
        }

        /// <summary>Säger i statusraden vad som lades i urklippet, och hur många constraints som inte kom med.</summary>
        private void ShowClipboardMessage(string done, string left, Scene clipboard, int involved)
        {
            int top = clipboard.Verlets.Count(v => v.Parent == null);
            int dropped = involved - clipboard.Constraints.Count;
            _owner.SetStatusMessage((top == 1 ? $"Verlet {clipboard.Verlets.First(v => v.Parent == null).Id}" : $"{top} Verlets") +
                $" {done}, med {clipboard.Verlets.Count - top} inre Verlets och {clipboard.Constraints.Count} constraints." +
                (dropped > 0 ? $" {dropped} constraints mot andra Verlets {left}." : "") + " Klistra in med Verlet > Paste (Ctrl+V).");
        }

        /// <summary>
        /// Verlet > Paste (Ctrl+V): lägger in urklippet i scenen. Är en Verlet markerad blir de yttersta i urklippet inre
        /// Verlets i den: de får den som förälder och en constraint inuti mot den, och läggs på en ledig plats i den, som
        /// en kropp vid Import Motion. Annars läggs de fristående, där de låg, eller åt höger om platsen är upptagen. En
        /// låst Verlet, eller en omslutande Verlet runt en kropp, tar inte emot något; då läggs urklippet fristående.
        /// Verlets behåller sina id om alla är lediga, så att en kropps rörelse fortsätter peka på lederna, annars får de
        /// nya. Det inklistrade markeras, och urklippet finns kvar. Är originalet eller en tidigare kopia markerad läggs den
        /// nya bredvid, i samma Verlet som den, se <see cref="_clipboardTwins"/>.
        /// </summary>
        public void Paste()
        {
            if (_owner.Scene == null) return;
            _owner.Adding.CancelPending();
            if (_clipboard is not { Verlets.Count: > 0 } clipboard)
            {
                _owner.SetStatusMessage("Urklippet är tomt. Kopiera en Verlet med Verlet > Copy (Ctrl+C) eller klipp ut den med Verlet > Cut (Ctrl+X) först.");
                return;
            }

            Insert(clipboard, _clipboardTwins, "klistrades in", "det inklistrade");
        }

        /// <summary>
        /// De yttersta Verlets som Verlet > Add... senast har lagt till, och filen de kom från. Är en av dem markerad när
        /// samma fil väljs igen läggs nästa bredvid den, som vid Paste, så att det går att lägga till flera i samma skål.
        /// </summary>
        private readonly HashSet<SceneVerlet> _fileTwins = new(ReferenceEqualityComparer.Instance);
        private string? _fileTwinsPath;

        /// <summary>
        /// Verlet > Add...: lägger till allt i en scenfil, till exempel bollen i Ball.verlet, inuti den markerade Verleten, eller fristående
        /// om ingen är markerad. Det blir som Copy i den filen följt av Paste här, men urklippet ändras inte.
        /// </summary>
        public void AddFromFile(Scene source, string path)
        {
            if (_owner.Scene == null) return;
            _owner.Adding.CancelPending();
            SceneRoot.Detach(source);
            if (source.Verlets.Count == 0)
            {
                _owner.SetStatusMessage($"{Path.GetFileName(path)} innehåller inga Verlets, så inget lades till.");
                return;
            }
            if (!string.Equals(_fileTwinsPath, path, StringComparison.OrdinalIgnoreCase)) _fileTwins.Clear();
            _fileTwinsPath = path;
            Insert(source, _fileTwins, $"från {Path.GetFileName(path)} lades till", "det tillagda");
        }

        /// <summary>Lägger kopior av allt i <paramref name="clipboard"/> i den markerade Verleten, se <see cref="Paste"/>.</summary>
        private void Insert(Scene clipboard, HashSet<SceneVerlet> twins, string done, string inserted)
        {
            var scene = _owner.Scene!;
            var container = _owner.SelectedVerlet;
            if (container != null && twins.Contains(container))
                container = container.Parent is int outer ? scene.Find(outer) : null;
            string note = "";
            if (container != null && _owner.Locks.IsLocked(container))
            {
                note = $" Verlet {container.Id} är låst och tar inte emot något, så {inserted} ligger fristående.";
                container = null;
            }
            else if (container is { Enclosing: true })
            {
                note = $" Verlet {container.Id} omsluter en kropp och tar inte emot något mer, så {inserted} ligger fristående.";
                container = null;
            }

            // Samma id om alla är lediga, annars nya efter scenens största.
            var taken = scene.Verlets.Select(v => v.Id).ToHashSet();
            bool keepIds = clipboard.Verlets.All(v => !taken.Contains(v.Id));
            int nextId = scene.NextId();
            var idMap = clipboard.Verlets.ToDictionary(v => v.Id, v => keepIds ? v.Id : nextId++);

            var copies = new List<SceneVerlet>();
            foreach (var v in clipboard.Verlets)
            {
                var copy = v.CopyProperties();
                copy.Id = idMap[v.Id];
                copy.Position = v.Position;
                copy.Parent = v.Parent is int p ? idMap[p] : container?.Id;
                copies.Add(copy);
            }
            var top = clipboard.Verlets.Zip(copies).Where(pair => pair.First.Parent == null).Select(pair => pair.Second).ToList();

            // Det inklistrade flyttas, utan att vridas, till en ledig plats, som en kropp vid Import Motion.
            var (center, radius) = SceneRoot.Enclosing(top);
            var (spot, free) = FreeSpotForBody(center, radius, container);
            var shift = spot - center;
            foreach (var copy in copies) copy.Position += shift;

            var constraints = clipboard.Constraints.Select(c => c.CopyFor(id => idMap.TryGetValue(id, out var mapped) ? mapped : id)).ToList();
            if (container != null)
                constraints.AddRange(top.Select(v => new SceneConstraint { Type = SceneConstraintType.Inside, A = v.Id, B = container.Id }));

            scene.Verlets.AddRange(copies);
            scene.Constraints.AddRange(constraints);
            scene.Figures.AddRange(clipboard.Figures.Select(s => s.CopyFor(id => idMap[id])));
            scene.DropBrokenTwists();
            twins.UnionWith(top);

            string what = top.Count == 1 ? $"Verlet {top[0].Id}" : $"{top.Count} Verlets";
            string where = container == null ? "fristående" : $"inuti Verlet {container.Id}";
            if (container != null && radius > container.Radius)
                note += $" Verlet {container.Id} är för liten ({container.Radius:0.###} m mot {radius:0.###} m), så constraint inuti är inte uppfylld förrän den görs större.";
            else if (container != null && !free)
                note += $" Det fanns ingen ledig plats i Verlet {container.Id}, så {inserted} ligger i dess mitt.";
            if (!keepIds) note += " Id:na var upptagna, så Verletarna fick nya.";
            _owner.SetStatusMessage($"{what} {done} {where}, med {copies.Count - top.Count} inre Verlets och {constraints.Count} constraints.{note}");

            _owner.Composites.ResetCompositePositions();
            _owner.Selection.SetSelection(top, [], top[^1]);
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        // ---- Resize ----

        /// <summary>
        /// Verlet > Resize: ger varje markerad Verlet den minsta storlek som rymmer allt inuti den, eller, om den inte har något
        /// inuti sig, den största som dess constraints tillåter; se <see cref="SceneResize"/>. Mitten flyttas också när det behövs.
        /// Inget annat i scenen ändras.
        /// </summary>
        public void ResizeSelected()
        {
            if (_owner.Scene is not { } scene || _owner.Selection._selectedVerlets.Count == 0) return;
            _owner.Adding.CancelPending();
            // De minsta först, så att en Verlet som ligger i en annan markerad har sin nya storlek när den yttre räknas.
            var verlets = _owner.Selection._selectedVerlets.OrderBy(v => v.Radius).ToList();
            int resized = 0;
            string message = "";
            foreach (var v in verlets)
            {
                if ((_owner.Locks.ResizeBlocked(v) ?? _owner.Locks.MoveBlocked(v)) is { } blocked) message = blocked;
                else if (SceneResize.Find(scene, v) is not { } size)
                    message = $"Verlet {v.Id} har inget inuti sig och ingen constraint inuti eller utanför, så inget begränsar dess storlek.";
                else if (!(size.Radius > 1e-4f)) message = $"Det finns ingen plats för Verlet {v.Id} med dess constraints, så den ändrades inte.";
                else
                {
                    string kept = size.CenterKept ? " Mitten är kvar där den var." : "";
                    message = $"Verlet {v.Id} har nu radien {size.Radius:0.###} m, den " +
                              (size.Smallest ? "minsta som rymmer allt inuti den." : "största som dess constraints tillåter.") + kept;
                    if (v.Position == size.Center && v.Radius == size.Radius) continue;
                    v.Position = size.Center;
                    _owner.Composites.SetRadius(v, size.Radius); // de inre följer inte med mitten
                    if (size.Smallest && BreaksOutward(scene, v)) message += " Den går in i en annan Verlet eller sticker ut ur den som den ligger i.";
                    resized++;
                }
            }
            _owner.SetStatusMessage(verlets.Count == 1 ? message : $"Resize ändrade {resized} av {verlets.Count} markerade Verlets.");
            if (resized == 0) return;
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        /// <summary>Om Verleten bryter mot en constraint utanför, eller inuti mot en större.</summary>
        private static bool BreaksOutward(Scene scene, SceneVerlet v) => scene.Constraints.Any(c =>
        {
            if (c.A != v.Id && c.B != v.Id || scene.Find(c.A == v.Id ? c.B : c.A) is not { } other) return false;
            float distance = Vector3.Distance(v.Position, other.Position), tolerance = 1e-4f * MathF.Max(1f, other.Radius);
            return c.Type == SceneConstraintType.Outside && distance < v.Radius + other.Radius - tolerance
                || c.Type == SceneConstraintType.Inside && c.A == v.Id && distance + v.Radius > other.Radius + tolerance;
        });

        // ---- Renumber ----

        /// <summary>
        /// Verlet > Renumber: numrerar om alla Verlets i scenen från 1, med den yttersta först och sedan inåt (Scene.RenumberVerlets), och alla constraints från 1 som <see cref="RenumberConstraints"/>. Markeringen
        /// och allt annat är som förut.
        /// </summary>
        public void RenumberVerlets()
        {
            if (_owner.Scene is not { } scene) return;
            _owner.Adding.CancelPending();
            int changed = scene.RenumberVerlets();
            _owner.Selection.RefreshIds();
            int changedConstraints = scene.RenumberConstraints();
            string constraints = scene.Constraints.Count > 0 ? $" och alla constraints nummer 1–{scene.Constraints.Count}" : "";
            _owner.SetStatusMessage(changed + changedConstraints == 0 ? $"Renumber: alla Verlets har redan nummer 1–{scene.Verlets.Count}{constraints}."
                : $"Alla Verlets har nu nummer 1–{scene.Verlets.Count}{constraints}. {changed} Verlets och {changedConstraints} constraints fick ett nytt.");
            RaiseRenumbered(changed + changedConstraints);
        }

        /// <summary>Constraint > Renumber: numrerar om alla constraints i scenen från 1 och uppåt (Scene.RenumberConstraints).</summary>
        public void RenumberConstraints()
        {
            if (_owner.Scene is not { } scene) return;
            _owner.Adding.CancelPending();
            int changed = scene.RenumberConstraints(), count = scene.Constraints.Count;
            _owner.SetStatusMessage(changed == 0 ? $"Renumber: alla constraints har redan nummer 1–{count}."
                                                 : $"{count} constraints har nu nummer 1–{count}, och {changed} av dem fick ett nytt.");
            RaiseRenumbered(changed);
        }

        private void RaiseRenumbered(int changed)
        {
            if (changed == 0) return;
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        /// <summary>Ger alla gemensamma Verlets i scenen det som står i deras filer, se <see cref="SharedVerlets"/>.</summary>
        public void UpdateShared()
        {
            if (_owner.Scene is not { } scene) return;
            SharedVerlets.Update(scene);
            _owner.Composites.ResetCompositePositions();
            if (_owner.Selection._selectedVerlets.Any(v => !scene.Verlets.Contains(v)) || _owner.Selection._selectedConstraints.Any(c => !scene.Constraints.Contains(c)))
                _owner.Selection.SetSelection([], [], null);
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        // ---- Retargeting ----

        /// <summary>
        /// File > Retargeting: gör om de markerade kropparna så att de ser ut som kroppen i <paramref name="model"/>, men med
        /// sin egen rörelse, se <see cref="MotionRetargeting"/>. En kropp är markerad när dess omslutande Verlet, något i den
        /// eller dess rörelse är det. Är ingen markerad och scenen bara har en kropp gäller det den. De omgjorda markeras.
        /// </summary>
        public void Retarget(Scene model, string modelName)
        {
            if (_owner.Scene is not { } scene) return;
            _owner.Adding.CancelPending();
            var motions = MotionConstraints.In(scene).ToList();
            var chosen = _owner.Selection._selectedConstraints.Where(c => c.Type == SceneConstraintType.Motion).Select(c => c.A).ToHashSet();
            foreach (var selected in _owner.Selection._selectedVerlets)
            {
                int steps = 0;
                for (SceneVerlet? v = selected; v != null && steps++ < 100; v = v.Parent is int parent ? scene.Find(parent) : null) chosen.Add(v.Id);
            }
            var bodies = motions.Where(m => chosen.Contains(m.A)).ToList();
            if (bodies.Count == 0 && motions.Count == 1) bodies = motions;
            if (bodies.Count == 0)
            {
                _owner.SetStatusMessage("Retargeting: markera kroppen som ska göras om först.");
                return;
            }

            var done = new List<SceneVerlet>();
            string problems = "";
            foreach (var body in bodies)
            {
                string? problem = scene.Find(body.A) is { } ring && _owner.Locks.IsLocked(ring) ? "Den är låst." : MotionRetargeting.Apply(scene, body, model);
                if (problem == null) done.Add(scene.Find(body.A)!);
                else problems += $" Kroppen i Verlet {body.A} gjordes inte om: {problem}";
            }
            if (done.Count == 0)
            {
                _owner.SetStatusMessage("Retargeting:" + problems);
                return;
            }
            _owner.Composites.ResetCompositePositions();
            _owner.Selection.SetSelection(done, [], done[^1]);
            _owner.SetStatusMessage((done.Count == 1 ? $"Kroppen i Verlet {done[0].Id}" : $"{done.Count} kroppar") + $" ser nu ut som {modelName}, med samma rörelse som förut.{problems}");
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        // ---- Flytta till origo ----

        /// <summary>
        /// View > Origo: flyttar de markerade Verletarna, med allt de innehåller, så att deras mittpunkt hamnar i origo
        /// (0, 0, 0), och lägger origo mitt i vyn. För flera är mittpunkten medelvärdet av deras mittpunkter, och alla
        /// flyttas lika mycket. Zoomen och vridningen behålls. Ligger någon i en låst Verlet flyttas ingen.
        /// </summary>
        public void MoveSelectedToOrigin()
        {
            if (_owner.Scene == null) return;
            var selected = _owner.Selection._selectedVerlets.ToList();
            if (selected.Count == 0)
            {
                _owner.SetStatusMessage("Origo: markera en Verlet först.");
                return;
            }
            // En markerad Verlet inuti en annan markerad följer med den, och flyttas inte en gång till.
            var inner = selected.SelectMany(v => _owner.Composites.DescendantsOf([v])).Select(v => v.Id).ToHashSet();
            var targets = selected.Where(v => !inner.Contains(v.Id)).ToList();
            var locked = _owner.Locks.LockedIds();
            if (targets.Select(v => _owner.Locks.MoveBlocked(v, locked)).FirstOrDefault(m => m != null) is { } blocked)
            {
                _owner.SetStatusMessage(blocked);
                return;
            }
            _owner.Adding.CancelPending();
            var middle = targets.Aggregate(Vector3.Zero, (sum, v) => sum + v.Position) / targets.Count;
            bool moved = middle.Length() > 1e-6f;
            if (moved)
            {
                _owner.RaiseDragStarted(); // ett pågående test stannar innan något flyttas
                foreach (var v in targets) v.Position -= middle;
                _owner.Composites.SyncComposites(); // de inre följer med
                _owner.Viewport.GrowToFit();
            }
            _owner.ViewCenter = Vector2.Zero;
            string what = targets.Count == 1 ? $"Verlet {targets[0].Id}" : $"Mittpunkten för {targets.Count} Verlets";
            _owner.SetStatusMessage(moved ? $"{what} flyttades till origo." : $"{what} ligger redan i origo.");
            if (moved) _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        // ---- Flytta in i en annan Verlet ----

        /// <summary>
        /// Varför <paramref name="verlet"/> inte kan läggas in i <paramref name="target"/>, eller null om den kan det.
        /// Den kan inte läggas i sig själv eller i någon av sina egna inre Verlets, på någon nivå, eftersom den då skulle
        /// innehålla sig själv. En Verlet inuti en låst Verlet kan inte flyttas, en låst Verlet tar inte emot något, och
        /// inte heller en omslutande Verlet runt en kropp, som vid Paste. Utan <paramref name="target"/> gäller det Root, översta nivån.
        /// </summary>
        public string? MoveIntoProblem(SceneVerlet verlet, SceneVerlet? target)
        {
            if (_owner.Scene == null) return "Det finns ingen scen.";
            if (target == null) return verlet.Parent == null ? $"Verlet {verlet.Id} ligger redan i Root." : _owner.Locks.MoveBlocked(verlet);
            if (ReferenceEquals(verlet, target) || verlet.Id == target.Id)
                return $"Verlet {verlet.Id} kan inte läggas i sig själv.";
            if (_owner.Composites.DescendantsOf([verlet]).Any(v => v.Id == target.Id))
                return $"Verlet {target.Id} ligger inuti Verlet {verlet.Id}, så Verlet {verlet.Id} kan inte läggas i den.";
            if (verlet.Parent == target.Id)
                return $"Verlet {verlet.Id} ligger redan i Verlet {target.Id}.";
            if (_owner.Locks.MoveBlocked(verlet) is { } blocked) return blocked;
            if (_owner.Locks.IsLocked(target))
                return $"Verlet {target.Id} är låst och tar inte emot något. Lås upp den med Verlet > Unlock.";
            if (target.Enclosing)
                return $"Verlet {target.Id} omsluter en kropp och tar inte emot något mer.";
            return null;
        }

        /// <summary>
        /// Lägger <paramref name="verlet"/>, med allt den innehåller, in som en inre Verlet i <paramref name="target"/>,
        /// som när man drar den till en annan Verlet i trädet. Den får <paramref name="target"/> som förälder och en
        /// constraint inuti mot den, som vid Paste. Constraints inuti eller utanför mellan de två tas bort först, liksom
        /// constrainten inuti mot den förra föräldern, som den inte längre ligger i. Andra constraints, t.ex. fast avstånd
        /// till Verlets utanför, finns kvar. Den och dess inre Verlets behåller sina koordinater, även om den
        /// då ligger utanför <paramref name="target"/>; statusraden säger det. Den flyttade markeras. Returnerar varför
        /// det inte gick, se <see cref="MoveIntoProblem"/>, eller null. Utan <paramref name="target"/> läggs den i Root, alltså på
        /// översta nivån, där den inte har någon förälder och ingen constraint inuti.
        /// </summary>
        public string? MoveInto(SceneVerlet verlet, SceneVerlet? target)
        {
            if (MoveIntoProblem(verlet, target) is { } problem)
            {
                _owner.SetStatusMessage(problem);
                return problem;
            }
            var scene = _owner.Scene!;
            _owner.Adding.CancelPending();

            int? oldParent = verlet.Parent;
            bool Between(SceneConstraint c, int a, int b) => (c.A == a && c.B == b) || (c.A == b && c.B == a);
            int removed = scene.Constraints.RemoveAll(c =>
                (target != null && c.Type is SceneConstraintType.Inside or SceneConstraintType.Outside && Between(c, verlet.Id, target.Id)) ||
                (c.Type == SceneConstraintType.Inside && oldParent is int p && c.A == verlet.Id && c.B == p));

            var moved = _owner.Composites.WithDescendants([verlet]);
            bool inside = target == null || Vector3.Distance(verlet.Position, target.Position) + verlet.Radius <= target.Radius + 1e-4f;
            verlet.Parent = target?.Id;
            if (target != null) scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Inside, A = verlet.Id, B = target.Id });

            string note = target == null ? "" : verlet.Radius > target.Radius
                ? $" Verlet {target.Id} är för liten ({target.Radius:0.###} m mot {verlet.Radius:0.###} m), så constraint inuti är inte uppfylld förrän den görs större."
                : !inside ? $" Den ligger kvar där den var, helt eller delvis utanför Verlet {target.Id}, så constraint inuti är inte uppfylld än." : "";
            string from = oldParent is int old ? $" från Verlet {old}" : "";
            _owner.SetStatusMessage($"Verlet {verlet.Id} flyttades{from} {(target == null ? "till Root" : $"in i Verlet {target.Id}")}, med {moved.Count - 1} inre Verlets." +
                                    (removed > 0 ? $" {removed} constraints inuti eller utanför togs bort." : "") + note);

            _owner.Composites.ResetCompositePositions();
            _owner.Selection.SetSelection([verlet], [], verlet);
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
            return null;
        }

        /// <summary>
        /// Gör en kopia av varje markerad Verlet, med nytt id och samma egenskaper, förskjuten i vyns plan
        /// med den största radien bland dem, så att kopiorna syns bredvid originalen. Kopiorna får också
        /// originalens constraints: constraints mellan två markerade Verlets kopieras mellan kopiorna,
        /// och constraints mot en Verlet som inte är markerad kopieras mot samma Verlet, så att en kopia
        /// av en boll i skålen också hålls i skålen. En kopia av en Verlet med constraints för utanför får
        /// dessutom en constraint för utanför mot sitt original, så att de inte går igenom varandra.
        /// Markeringen ändras inte, så originalen förblir markerade. Ligger en tidigare kopia redan på platsen läggs den nya
        /// ett steg längre bort.
        /// </summary>
        public void DuplicateSelected()
        {
            if (_owner.Scene == null || _owner.Selection._selectedVerlets.Count == 0) return;
            _owner.Adding.CancelPending();

            float step = _owner.Selection._selectedVerlets.Max(v => v.Radius), shift = step;
            Vector3 Shifted(SceneVerlet v) => _owner.Viewport.WithPlane(v.Position, _owner.Viewport.PlaneOf(v.Position) + new Vector2(shift, shift));
            for (int i = 0; i < 1000 && _owner.Selection._selectedVerlets.Any(v => _owner.Scene.Verlets.Any(o => o.Radius == v.Radius && Vector3.Distance(o.Position, Shifted(v)) < 0.01f * step)); i++)
                shift += step;
            var copyOf = new Dictionary<int, SceneVerlet>();
            // En sammansatt Verlet kopieras med allt den innehåller, och kopiorna av de inre pekar på kopian.
            var originals = _owner.Composites.WithDescendants(_owner.Selection._selectedVerlets);
            foreach (var original in originals)
            {
                var copy = original.CopyProperties();
                copy.Id = _owner.Scene.NextId();
                copy.Position = Shifted(original);
                _owner.Scene.Verlets.Add(copy);
                copyOf[original.Id] = copy;
            }
            foreach (var original in originals.Where(v => v.Parent != null))
                copyOf[original.Id].Parent = copyOf.TryGetValue(original.Parent!.Value, out var parentCopy) ? parentCopy.Id : original.Parent;

            int copiedConstraints = 0;
            foreach (var c in _owner.Scene.Constraints.ToList())
            {
                if (!copyOf.Keys.Any(c.Involves)) continue;
                _owner.Scene.Constraints.Add(c.CopyFor(id => copyOf.TryGetValue(id, out var copied) ? copied.Id : id));
                copiedConstraints++;
            }
            // En yta eller volym kopieras när alla hörnen gör det; annars skulle kopian sitta fast i originalet.
            _owner.Scene.Figures.AddRange(_owner.Scene.Figures.Where(s => s.Corners.All(copyOf.ContainsKey)).Select(s => s.CopyFor(id => copyOf[id].Id)).ToList());
            copiedConstraints -= _owner.Scene.DropBrokenTouches();
            // Bara de markerade får en constraint för utanför mot sitt original; de inre ligger i var sin ring, också när de
            // är markerade tillsammans med den Verlet de ligger i, som efter Select All.
            var inside = _owner.Composites.DescendantsOf(_owner.Selection._selectedVerlets).Select(v => v.Id).ToHashSet();
            foreach (var original in _owner.Selection._selectedVerlets.Where(v => !inside.Contains(v.Id)))
            {
                var copy = copyOf[original.Id];
                if (_owner.Scene.Constraints.Any(c => c.Type == SceneConstraintType.Outside && c.Involves(original.Id) && !c.Involves(copy.Id)))
                {
                    _owner.Scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Outside, A = original.Id, B = copy.Id });
                    copiedConstraints++;
                }
            }

            var copies = _owner.Selection._selectedVerlets.Select(v => copyOf[v.Id]).ToList();
            _owner.Composites.ResetCompositePositions();
            _owner.SetStatusMessage(copies.Count == 1
                ? $"Verlet {copies[0].Id} är en kopia av Verlet {_owner.Selection._selectedVerlets[0].Id}, med {copiedConstraints} constraints."
                : $"{copies.Count} Verlets kopierades, med {copiedConstraints} constraints.");
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        /// <summary>
        /// Verlet > Import: lägger till allt i <paramref name="imported"/> i den öppna scenen som en enda
        /// sammansatt Verlet, utan att ta bort något som redan finns. Den sammansatta är en ring som omsluter
        /// de importerade Verlets, med deras sammanlagda massa, och varje importerad Verlet på översta nivån
        /// får en constraint för inuti mot ringen. De importerade Verlets och constraints får nya id efter
        /// scenens största, så att de inte krockar, och positionerna behålls. Den sammansatta blir markerad.
        /// </summary>
        /// <summary>
        /// File > Import Motion: lägger till ett skelett som Verlets och constraints. Varje led blir en
        /// Verlet, och varje ben mellan två leder en constraint för fast avstånd med benets längd. Varje stag
        /// blir också en constraint för fast avstånd, med avståndet mellan lederna som det är nu. Hela kroppen
        /// läggs i en ny omslutande Verlet med massan <paramref name="totalMass"/>, se <see cref="TestScene.AddEnclosing"/>:
        /// den minsta ringen runt lederna, som var och en har en constraint inuti mot den. Den hålls sedan så liten
        /// som möjligt, se <see cref="SceneComposites.FitEnclosing"/>.
        ///
        /// Den nya omslutande Verleten innehåller bara kroppens leder, och inga Verlets som redan finns i scenen
        /// flyttas eller ändras. Kroppen läggs därför där dess ring inte överlappar någon av dem, se
        /// <see cref="FreeSpotForBody"/>, så att ringen inte heller ser ut att omsluta dem eller knuffar dem i ett test.
        ///
        /// Är en Verlet markerad, <paramref name="container"/>, läggs den omslutande Verleten inuti den: kroppen
        /// flyttas till en ledig plats inuti den, så nära dess mitt som möjligt, ringen får en constraint inuti mot
        /// den, och den markerade blir en sammansatt Verlet som ringen ingår i. En omslutande Verlet runt en annan
        /// kropp tar inte emot en ny kropp, eftersom den då skulle växa runt båda; då läggs kroppen fristående.
        /// Annars ligger kroppen fristående, där den lästes in eller, om platsen är upptagen, åt höger om det som
        /// finns där. Den omslutande Verleten markeras. Returnerar vilken Verlet varje led blev, med ledens namn.
        /// </summary>
        public Dictionary<string, int> AddSkeleton(IReadOnlyList<(string name, Vector3 position, Color color)> joints,
                                                   IReadOnlyList<(string a, string b)> bones,
                                                   IReadOnlyList<(string a, string b)> braces,
                                                   IReadOnlyList<MotionAngle> angles,
                                                   float radius, float mass, float totalMass, string sourceName,
                                                   SceneVerlet? container = null)
        {
            if (_owner.Scene == null) return [];
            _owner.Adding.CancelPending();
            if (container != null && !_owner.Scene.Verlets.Contains(container)) container = null;
            string note = "";
            if (container is { Enclosing: true })
            {
                note = $" Verlet {container.Id} omsluter redan en annan kropp och tar inte emot en till, så den nya ligger fristående.";
                container = null;
            }

            // Kroppen flyttas, utan att vridas, till en plats där ringen runt den inte överlappar något som redan finns.
            var (bodyCenter, bodyRadius) = SceneRoot.Enclosing(joints.Select(j => (j.position, radius)));
            var (spot, free) = FreeSpotForBody(bodyCenter, bodyRadius, container);
            var shift = spot - bodyCenter;
            joints = joints.Select(j => (j.name, j.position + shift, j.color)).ToList();

            var ids = TestScene.AddSkeletonTo(_owner.Scene, joints, bones, braces, angles, radius, mass);
            var enclosing = TestScene.AddEnclosing(_owner.Scene, ids.Values, totalMass);
            string where = "fristående";
            if (container != null)
            {
                enclosing.Parent = container.Id;
                _owner.Scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Inside, A = enclosing.Id, B = container.Id });
                where = enclosing.Radius <= container.Radius
                    ? $"inuti Verlet {container.Id}"
                    : $"inuti Verlet {container.Id}, men den är för liten för kroppen ({container.Radius:0.###} m mot {enclosing.Radius:0.###} m), så constraint inuti är inte uppfylld förrän den görs större";
                if (!free && enclosing.Radius <= container.Radius)
                    note += $" Det fanns ingen ledig plats i Verlet {container.Id}, så kroppen ligger i dess mitt och överlappar det som redan finns där.";
            }
            else if (shift.X != 0f) where += $", {shift.X:0.##} m åt sidan så att den inte överlappar något som redan finns";
            _owner.Composites.ResetCompositePositions();
            _owner.Selection.SetSelection([enclosing], [], enclosing);
            _owner.SetStatusMessage($"Skelettet från {sourceName}: {ids.Count} leder blev Verlets i den omslutande Verlet {enclosing.Id}, {where}, med {bones.Count} ben och {braces.Count} stag som constraints för fast avstånd och {angles.Count} vinklar vid lederna.{note}");
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
            return ids;
        }

        /// <summary>
        /// Var en ny kropp med en omslutande ring med mitten <paramref name="center"/> och radien <paramref name="radius"/>
        /// kan läggas utan att ringen överlappar något som redan finns, med <see cref="TestScene.BodyGap"/> emellan.
        /// Ringen flyttas bara åt sidan, längs x, som syns i både sidvyn och vyn uppifrån. Överlapp räknas i vyns plan.
        ///
        /// Fristående: det som ligger på översta nivån, alla Verlets utan Parent, är i vägen, och ringen flyttas från
        /// där kroppen lästes in åt höger förbi det, så att den aldrig hamnar inuti något. Inuti
        /// <paramref name="container"/>: det som redan ligger i den, med Parent eller en constraint inuti mot den, är i
        /// vägen, och ringen ska rymmas helt i den. Platser i höjd med dess mitt prövas, från mitten och utåt åt båda
        /// håll; finns ingen ledig blir det mitten, och free är false.
        /// </summary>
        private (Vector3 spot, bool free) FreeSpotForBody(Vector3 center, float radius, SceneVerlet? container)
        {
            var scene = _owner.Scene!;
            float gap = TestScene.BodyGap;
            // Avståndet räknas i vyns plan, som ringen ritas i: det är aldrig större än i rummet, så en Verlet som bara
            // ligger på ett annat djup, i den koordinat som inte syns, räknas också som i vägen.
            float Seen(Vector3 a, Vector3 b) => Vector2.Distance(_owner.Viewport.PlaneOf(a), _owner.Viewport.PlaneOf(b));
            bool Blocked(Vector3 at, IEnumerable<SceneVerlet> others) =>
                others.Any(o => Seen(o.Position, at) < o.Radius + radius + gap);

            if (container == null)
            {
                var top = scene.Verlets.Where(v => v.Parent == null).ToList();
                var at = center;
                // Varje varv flyttar ringen förbi en Verlet i vägen, åt höger, så det tar som mest ett varv per Verlet.
                for (int attempt = 0; attempt <= top.Count; attempt++)
                {
                    var blocking = top.Where(o => Seen(o.Position, at) < o.Radius + radius + gap).ToList();
                    if (blocking.Count == 0) return (at, true);
                    at.X = blocking.Max(o => o.X + o.Radius) + radius + gap;
                }
                return (at, false);
            }

            var insideIds = scene.Constraints.Where(c => c.Type == SceneConstraintType.Inside && c.B == container.Id).Select(c => c.A).ToHashSet();
            var contents = scene.Verlets.Where(v => v.Parent == container.Id || insideIds.Contains(v.Id)).ToList();
            var middle = container.Position;
            float room = container.Radius - radius;
            if (room >= 0f)
            {
                float step = MathF.Max(0.01f, MathF.Min(radius, room) / 8f);
                for (float offset = 0f; offset <= room; offset += step)
                    foreach (float sign in offset == 0f ? new[] { 1f } : new[] { 1f, -1f })
                    {
                        var at = middle + new Vector3(sign * offset, 0f, 0f);
                        if (!Blocked(at, contents)) return (at, true);
                    }
            }
            return (middle, contents.Count == 0 || !Blocked(middle, contents));
        }

        public void ImportScene(Scene imported, string sourceName)
        {
            if (_owner.Scene == null) return;
            _owner.Adding.CancelPending();
            if (imported.Verlets.Count == 0)
            {
                _owner.SetStatusMessage($"{sourceName} innehåller inga Verlets, så inget importerades.");
                return;
            }

            // Den sammansatta Verleten är den importerade scenens egen Verlet: den minsta ringen som helt
            // omsluter scenens Verlets på översta nivån. En fil från en äldre version, utan den, får en
            // likadan ring uträknad här.
            var root = SceneRoot.Detach(imported);
            var top = imported.Verlets.Where(v => v.Parent == null).ToList();
            var (center, radius) = SceneRoot.Enclosing(top);

            int nextId = _owner.Scene.NextId();
            var composite = new SceneVerlet
            {
                Id = nextId++,
                Position = center,
                Radius = radius,
                Mass = root?.Mass ?? top.Sum(v => v.Mass),
                Color = root?.Color ?? SceneRenderer.CompositeColor,
                Pinned = root?.Pinned ?? false
            };

            var idMap = new Dictionary<int, int>();
            var copies = new List<SceneVerlet>();
            foreach (var v in imported.Verlets)
            {
                var copy = v.CopyProperties();
                copy.Id = nextId++;
                copy.Position = v.Position;
                idMap[v.Id] = copy.Id;
                copies.Add(copy);
            }
            // De på översta nivån ingår i ringen; sammansatta Verlets i filen behåller sina inre.
            foreach (var (v, copy) in imported.Verlets.Zip(copies))
                copy.Parent = v.Parent is int parent ? idMap[parent] : composite.Id;

            var constraints = imported.Constraints
                .Select(c => c.CopyFor(id => idMap[id]))
                .ToList();
            // Varje Verlet på översta nivån hålls inuti ringen, så att den sammansatta hänger ihop i simuleringen.
            constraints.AddRange(top.Select(v => new SceneConstraint { Type = SceneConstraintType.Inside, A = idMap[v.Id], B = composite.Id }));

            _owner.Scene.Verlets.Add(composite);
            _owner.Scene.Verlets.AddRange(copies);
            _owner.Scene.Constraints.AddRange(constraints);
            _owner.Scene.Figures.AddRange(imported.Figures.Select(s => s.CopyFor(id => idMap[id])));
            _owner.Composites.ResetCompositePositions();

            _owner.Selection.SetSelection([composite], [], composite);
            _owner.SetStatusMessage($"Verlet {composite.Id} är sammansatt av {copies.Count} Verlets och {constraints.Count} constraints från {sourceName}.");
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }
    }
}

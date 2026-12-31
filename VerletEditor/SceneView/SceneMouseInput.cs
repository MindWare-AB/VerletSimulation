using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Mus och tangentbord i SceneView: klick, Ctrl-klick, drag, Alt + drag som vrider det markerade, Shift + drag som ändrar storleken och tangenterna Delete, Esc, Enter och Ctrl+A.</summary>
    internal sealed class SceneMouseInput
    {
        private readonly SceneView _owner;

        internal SceneMouseInput(SceneView owner)
        {
            _owner = owner;
            Hold = new ModifierMove(owner, BeginHold, MoveHeld, EndHold, owner.SuppressMenuOnAltUp);
        }

        /// <summary>Shift, Ctrl och Alt utan musknapp, se <see cref="BeginHold"/>.</summary>
        internal ModifierMove Hold { get; }

        // Var musen var senast, och punkten som vyn vrids kring, om rörelsen inte vrider den yttersta Verleten, se _turning.
        private (Point last, Vector3 pivot) _held;

        /// <summary>
        /// Vad en musrörelse med tangenterna ska göra: Shift ändrar storleken på de markerade Verletarna, ytorna och volymerna eller, när
        /// inget sådant är markerat, vrider den yttersta Verleten med allt inuti, Alt vrider det markerade eller, när inget är markerat, vyn,
        /// Alt + Shift vrider alltid vyn, och annars
        /// vrids den om punkten är tom. På en Verlet eller en constraint händer inget, så att vyn inte vrids medan flera markeras med
        /// Ctrl-klick. Har scenen ingen Verlet med något inuti vrider också Shift vyn. Alt med vänster knapp gör samma sak, se MouseDown.
        /// </summary>
        private bool BeginHold(Keys keys, Point at)
        {
            _turning = null;
            _turningSelected = null;
            _heldResize = null;
            RememberStart();
            if (_owner.Scene == null || _owner.Adding.Placement._placingVerlet) return false;
            if (keys == Keys.Shift && HasSize) return (_heldResize = BeginResize(at)) != null;
            if (keys == Keys.Shift) _turning = SceneTurn.At(new EditorScene3D(_owner), at);
            if (keys == Keys.Alt && !BeginTurnSelected()) return false;
            bool always = keys == Keys.Shift || ((keys & Keys.Alt) != 0 && (keys & Keys.Control) == 0);
            if (!always && _owner.HitTester.ObjectsAt(at).Count > 0) return false;
            _held = (at, RotationPivot());
            return true;
        }

        private void MoveHeld(Point at)
        {
            if (_heldResize is { } resize)
            {
                _owner.Cursor = Cursors.SizeNWSE;
                ResizeTo(resize, at);
                return;
            }
            _owner.Cursor = Cursors.SizeAll;
            Rotate(_held.last, at, _held.pivot);
            _held.last = at;
        }

        // Det som Shift och musen vrider, eller null när vyn vrids, och om scenen har ändrats av det. Under ett test ändras den inte.
        private SceneTurn.Target? _turning;
        private bool _turnChanged;

        /// <summary>
        /// Det markerade som Alt och musen vrider: Verletarna som ett drag skulle flytta, se <see cref="DragTargets"/>, id för dem och allt inuti
        /// dem, och id för dem vars rutnät och textur vrids med.
        /// </summary>
        private sealed record SelectedTurn(List<SceneVerlet> Verlets, HashSet<int> Contents, HashSet<int> Turned)
        {
            /// <summary>En ensam Verlets mitt, annars mitten av den minsta sfären runt Verletarna, eller hörnens eller ändarnas mitt.</summary>
            internal Vector3 Center(bool spheres) => Verlets.Count == 1 ? Verlets[0].Position
                : spheres ? SceneRoot.Enclosing(Verlets).center
                : Verlets.Aggregate(Vector3.Zero, (sum, v) => sum + v.Position) / Verlets.Count;
        }

        private SelectedTurn? _turningSelected;

        // Hur långt musen har flyttats sedan Alt började vrida det markerade, och hur mycket det har vridits av det.
        private (float dx, float dy, Quaternion turn) _selectedTurned;

        /// <summary>
        /// Alt trycks ner: det markerade ska vridas, eller vyn när inget är markerat. False om något av det markerade är låst inuti
        /// något annat, så att inget vrids; statusraden säger varför.
        /// </summary>
        private bool BeginTurnSelected()
        {
            if (_owner.Selection.RootSelected) return true;
            var targets = DragTargets();
            if (_dragBlocked is { } reason)
            {
                _owner.SetStatusMessage(reason);
                _dragBlocked = null;
                return false;
            }
            if (targets.Count == 0) return true;
            HashSet<int> contents = [.. targets.Select(v => v.Id), .. _owner.Composites.DescendantsOf(targets).Select(v => v.Id)];
            _selectedTurned = (0f, 0f, Quaternion.Identity);
            _turningSelected = new SelectedTurn(targets, contents, SceneTurn.WithoutBodies(_owner.Scene!, contents));
            return true;
        }

        /// <summary>Vrider det markerade runt dess mitt så som vyn skulle ha vridits, med det svarta strecket från mitten till musen.</summary>
        private void TurnSelected(SelectedTurn target, float dx, float dy, Point to)
        {
            if (!target.Verlets.All(_owner.Scene!.Verlets.Contains)) return; // Reset View har bytt ut scenens Verlets
            var center = target.Center(_owner.Selection._selectedVerlets.Count > 0);
            RotationLine = (center, to);
            // Räknas från där vridningen började, så att den blir som vyns också när musen dras snett, och går tillbaka med musen.
            var (startDx, startDy, before) = _selectedTurned;
            var whole = _owner.Viewport.TurnBy(startDx + dx, startDy + dy);
            _selectedTurned = (startDx + dx, startDy + dy, whole);
            var turn = Quaternion.Normalize(whole * Quaternion.Conjugate(before));
            // En omslutande Verlet följer det som vrids inuti den, som vid ett drag.
            bool enclosed = target.Verlets.Any(v => v.Parent is int p && _owner.Scene.Find(p) is { Enclosing: true });
            TurnContents(target.Contents, center, turn, keep: !enclosed);
            _owner.Turn.AddOnly(target.Turned, turn);
            _owner.Invalidate();
        }

        /// <summary>Vrider dessa Verlets runt <paramref name="center"/>, i testet om det går och annars i scenen.</summary>
        private void TurnContents(HashSet<int> contents, Vector3 center, Quaternion turn, bool keep)
        {
            if (_owner.TurnInTest(contents, center, turn))
            {
                _turnedInTest = (contents, Quaternion.Normalize(turn * (_turnedInTest?.Turn ?? Quaternion.Identity)));
                return;
            }
            if (!_turnChanged) BeginChange();
            _turnChanged = true;
            foreach (var v in _owner.Scene!.Verlets.Where(v => contents.Contains(v.Id))) v.Position = SceneTurn.Around(v.Position, center, turn);
            _owner.PositionsChanged(keep);
            _owner.RaiseSelectionChanged(EventArgs.Empty); // så att koordinaterna i panelen följer med
        }

        /// <summary>Musen har flyttats: vrider det markerade, den yttersta Verleten med allt inuti, eller vyn kring <paramref name="pivot"/>.</summary>
        private void Rotate(Point from, Point to, Vector3 pivot)
        {
            float dx = to.X - from.X, dy = to.Y - from.Y;
            if (_turningSelected is { } selected)
            {
                TurnSelected(selected, dx, dy, to);
                return;
            }
            if (_turning is not { } target)
            {
                RotationLine = (pivot, to);
                _owner.Viewport.RotateBy(dx, dy, pivot);
                return;
            }
            if (!_owner.Scene!.Verlets.Contains(target.Outer)) return; // Reset View har bytt ut scenens Verlets
            var center = target.Outer.Position;
            var turn = SceneTurn.ByMouse(new EditorScene3D(_owner), dx, dy);
            TurnContents(target.Contents, center, turn, keep: true);
            _owner.Turn.Add(target.Turned, center, turn);
            _owner.Invalidate();
        }

        /// <summary>Medan musen vrider vyn: punkten som den vrids kring och var musen är, som ett streck ritas mellan. Annars null.</summary>
        internal (Vector3 Pivot, Point Mouse)? RotationLine { get; private set; }

        private void HideRotationLine()
        {
            if (RotationLine == null) return;
            RotationLine = null;
            _owner.Invalidate();
        }

        private void EndRotate()
        {
            _turning = null;
            _turningSelected = null;
            HideRotationLine();
            _owner.Viewport.GrowToFit(); // rullningslisterna når allt även i den nya vinkeln
            if (!_turnChanged) return;
            _turnChanged = false;
            _owner.RaiseSceneChanged(EventArgs.Empty);
        }

        private void EndHold()
        {
            _owner.Cursor = Cursors.Default;
            if (_heldResize != null)
            {
                _heldResize = null;
                EndResize();
                return;
            }
            EndRotate();
        }

        // Pågående drag: alla markerade Verlets flyttas, var och en med sin förskjutning från muspekaren.
        private List<(SceneVerlet verlet, Vector2 offset)>? _drag;

        private bool _dragMoved;

        /// <summary>
        /// En pågående ändring av storleken med musen: Verletarna och deras radier när den började, de inre före dem de ligger i, ytornas och
        /// volymernas hörn, och punkten som musens avstånd räknas från, med avståndet, i vyns plan, när den började.
        /// </summary>
        private sealed record Resize(List<(SceneVerlet Verlet, float Radius)> Verlets, CornerResize? Corners, Vector3 Center, float Distance);

        /// <summary>
        /// Hörnen i de markerade ytorna och volymerna, var de låg när ändringen började, de fasta avstånden mellan dem med längden då,
        /// hörnens mitt och det största avståndet dit.
        /// </summary>
        private sealed record CornerResize(List<(SceneVerlet Verlet, Vector3 Position)> Verlets, List<(SceneConstraint Constraint, float Length)> Lengths, Vector3 Middle, float Size);

        /// <summary>Om något markerat har en storlek som Shift och musen kan ändra. En constraint har ingen.</summary>
        private bool HasSize => _owner.Selection._selectedVerlets.Count > 0 || _owner.Selection._selectedFigures.Count > 0;

        // Med vänster knapp, och utan knapp medan Shift hålls nere, se BeginHold.
        private Resize? _resize, _heldResize;

        private bool _resizeChanged;

        // Storleken på en ny Verlet: draget börjar i dess mitt, och först när musen har lämnat punkten, så att ett
        // vanligt klick ger den vanliga radien.
        private bool _resizeAwaitsDrag;

        /// <summary>Den minsta radie, i meter, som musen kan ge en Verlet. Radien måste vara större än 0.</summary>
        private const float MinimumResizeRadius = 0.001f;

        /// <summary>
        /// Börjar ändra radien på alla markerade Verlets som inte är låsta, och storleken på de markerade ytorna och volymerna. Musens avstånd
        /// räknas från Verleten som klickades senast, eller från hörnens mitt. Null om allt är låst. Statusraden säger varför en låst inte ändras.
        /// </summary>
        private Resize? BeginResize(Point at)
        {
            var selected = _owner.Selection._selectedVerlets;
            var free = selected.Where(v => _owner.Locks.ResizeBlocked(v) == null).ToList();
            if (selected.FirstOrDefault(v => !free.Contains(v)) is { } locked) _owner.SetStatusMessage(_owner.Locks.ResizeBlocked(locked)!);
            var corners = BeginCornerResize();
            if (free.Count == 0 && corners == null) return null;
            var center = corners != null && (free.Count == 0 || _owner.Selection._selected is SceneFigure) ? corners.Middle
                : (_owner.Selection._selected is SceneVerlet last && free.Contains(last) ? last : free[^1]).Position;
            // En inre före den som den ligger i, som inte kan bli mindre än att den inre ryms.
            return new Resize([.. free.OrderBy(v => _owner.Composites.DescendantsOf([v]).Count).Select(v => (v, v.Radius))], corners, center, PlaneDistance(center, at));
        }

        /// <summary>Hörnen i de markerade ytorna och volymerna, eller null om inga är markerade eller något hörn är låst, så att formen behålls.</summary>
        private CornerResize? BeginCornerResize()
        {
            var ids = _owner.Selection._selectedFigures.SelectMany(f => f.Corners).ToHashSet();
            var corners = _owner.Scene!.Verlets.Where(v => ids.Contains(v.Id)).ToList();
            if (corners.Count == 0) return null;
            var locked = _owner.Locks.LockedIds();
            if (locked.Count > 0 && corners.Select(v => _owner.Locks.MoveBlocked(v, locked)).FirstOrDefault(r => r != null) is { } reason)
            {
                _owner.SetStatusMessage(reason);
                return null;
            }
            var middle = corners.Aggregate(Vector3.Zero, (sum, v) => sum + v.Position) / corners.Count;
            float size = corners.Max(v => Vector3.Distance(v.Position, middle));
            var lengths = _owner.Scene.Constraints.Where(c => c.Type == SceneConstraintType.Distance && c.Distance != null && ids.Contains(c.A) && ids.Contains(c.B));
            return size > 0 ? new CornerResize([.. corners.Select(v => (v, v.Position))], [.. lengths.Select(c => (c, c.Distance!.Value))], middle, size) : null;
        }

        /// <summary>Musens avstånd, i meter i vyns plan, från en punkt i scenen.</summary>
        private float PlaneDistance(Vector3 position, Point at) =>
            Vector2.Distance(_owner.Viewport.ToPlane(at), _owner.Viewport.PlaneOf(position));

        /// <summary>
        /// Förra klicket: var det var, allt som låg under punkten (se SceneHitTester.ObjectsAt), vilket av det som
        /// valdes och om det var ett Ctrl-klick. Ett nytt likadant klick på samma punkt går vidare till nästa.
        /// </summary>
        private (Point at, List<object> candidates, int index, bool ctrl)? _clickCycle;

        /// <summary>Det som ett klick växlar till när musknappen släpps, om musen inte flyttats.</summary>
        private object? _pendingCycle;

        private Point _mouseDownAt;

        /// <summary>
        /// De Verlets som ett drag flyttar: de markerade, hörnen i de markerade ytorna och volymerna och de som de markerade
        /// constraints sitter mellan. De som ligger i en annan av dem följer med den, t.ex. en led när även kroppens
        /// omslutande Verlet är markerad, och är inte med här. Annars flyttades de två gånger.
        /// </summary>
        /// <remarks>
        /// En låst Verlet som ligger i en annan låst flyttas inte, se <see cref="SceneLocks"/>; varför sparas i
        /// <see cref="_dragBlocked"/> och visas när draget börjar. Den yttersta låsta flyttas som helhet.
        /// </remarks>
        private List<SceneVerlet> DragTargets()
        {
            var figures = _owner.Selection._selectedFigures.SelectMany(f => f.Corners).ToHashSet();
            var selected = _owner.Scene!.Verlets.Where(v => _owner.Selection.IsSelectedVerlet(v.Id) || figures.Contains(v.Id)
                || _owner.Selection._selectedConstraints.Any(c => c.Involves(v.Id))).ToList();
            var carried = _owner.Composites.DescendantsOf(selected).Select(v => v.Id).ToHashSet();
            var locked = _owner.Locks.LockedIds();
            _dragBlocked = null;
            var targets = new List<SceneVerlet>();
            foreach (var v in selected.Where(v => !carried.Contains(v.Id)))
            {
                if (locked.Count > 0 && _owner.Locks.MoveBlocked(v, locked) is { } reason) _dragBlocked ??= reason;
                else targets.Add(v);
            }
            return targets;
        }

        /// <summary>Börjar flytta allt markerat från punkten, se <see cref="DragTargets"/>.</summary>
        private void BeginDrag(Point at)
        {
            var plane = _owner.Viewport.ToPlane(at);
            _drag = DragTargets().Select(v => (v, _owner.Viewport.PlaneOf(v.Position) - plane)).ToList();
        }

        /// <summary>Varför en markerad Verlet inte följer med i draget, eftersom den är låst, eller null.</summary>
        private string? _dragBlocked;

        /// <summary>Hur nära förra klicket, i pixlar, ett klick ska vara för att räknas som samma punkt.</summary>
        private float SamePointPixels => 4f * _owner.DeviceDpi / 96f;

        /// <summary>
        /// Vad ett klick ska gälla: det första under punkten, en constraint vars streck klicket är på och
        /// annars den innersta Verleten, se SceneHitTester.ObjectsAt, eller, om förra klicket var likadant och på samma punkt, nästa, och efter det sista det
        /// första igen. Ger också det som förra klicket gällde, om det här klicket går vidare från det.
        /// </summary>
        private object CycleClick(Point at, List<object> candidates, bool ctrl, out object? previous)
        {
            previous = null;
            int index = 0;
            if (_clickCycle is { } last && last.ctrl == ctrl &&
                SceneHitTester.Distance(new PointF(last.at.X, last.at.Y), at) <= SamePointPixels &&
                last.candidates.SequenceEqual(candidates))
            {
                previous = candidates[last.index];
                index = (last.index + 1) % candidates.Count;
            }
            _clickCycle = (at, candidates, index, ctrl);
            return candidates[index];
        }

        // ---- Mus och tangentbord ----

        internal void MouseDown(MouseEventArgs e)
        {
            Hold.Stop();
            _owner.Focus(); // så att Delete och Esc når kontrollen
            if (e.Button != MouseButtons.Left || _owner.Scene == null) return;
            RememberStart();
            _clickedBody = null;

            bool ctrl = (Control.ModifierKeys & Keys.Control) != 0;
            bool shift = (Control.ModifierKeys & Keys.Shift) != 0;

            bool alt = (Control.ModifierKeys & Keys.Alt) != 0;
            _altClick = false;
            _turning = null;
            _turningSelected = null;

            // Alt + drag vrider det markerade, vad som än ligger under pekaren, och vyn när inget är markerat eller med Alt + Shift, så
            // att det går även när en Verlet fyller hela vyn. Inget markeras, avmarkeras, placeras eller flyttas. Dras inte musen är det ett Alt-klick, som
            // görs när knappen släpps, se AltClick.
            if (alt && !ctrl)
            {
                _altClick = !_owner.Adding.Placement._placingVerlet;
                _owner.SuppressMenuOnAltUp();
                _drag = null;
                _dragMoved = false;
                _resize = null;
                _resizeChanged = false;
                _pendingCycle = null;
                _rotated = false;
                _clearOnClick = false;
                _mouseDownAt = e.Location;
                _rotate = shift || !_altClick || BeginTurnSelected() ? (e.Location, RotationPivot()) : null;
                return;
            }

            if (_owner.Adding.Placement._placingVerlet)
            {
                // Hålls knappen nere och musen dras börjar radien från 0 och är musens avstånd från mitten, så att kanten följer pekaren.
                _drag = null;
                _resizeChanged = false;
                _mouseDownAt = e.Location;
                _undoInForm = _owner.StateBeforeDrag();
                var selection = _owner.Selection;
                _selectedBeforePlacing = ([.. selection._selectedVerlets], [.. selection._selectedConstraints], selection._selected, [.. selection._selectedFigures]);
                _placed = _owner.Adding.PlaceVerlet(e.Location);
                _resize = _placed is { } placed ? new Resize([(placed, 0f)], null, placed.Position, 0f) : null;
                _resizeAwaitsDrag = _resize != null;
                return;
            }


            // Shift + drag ändrar storleken på de markerade Verletarna, ytorna och volymerna, som Shift och musen utan knapp: dras musen utåt från mitten blir
            // de större, inåt mindre, lika mycket som musens avstånd från mitten ändras. Mittpunkterna ligger still, och
            // markeringen ändras inte.
            _resize = null;
            _resizeChanged = false;
            _resizeAwaitsDrag = false;
            if (shift && !ctrl && HasSize)
            {
                _drag = null;
                _resize = BeginResize(e.Location);
                if (_resize != null) _owner.Cursor = Cursors.SizeNWSE;
                return;
            }

            // Ctrl + Alt-klick på en kropp lägger till dess rörelse (MotionConstraint) i markeringen eller tar bort den, i
            // stället för den constraint eller Verlet som ligger under pekaren. Inget dras.
            if (alt && _owner.HitTester.MotionAt(e.Location) is { } motion)
            {
                _drag = null;
                _dragMoved = false;
                _clickCycle = null;
                _pendingCycle = null;
                _owner.Selection.ToggleSelected(motion);
                _owner.SuppressMenuOnAltUp();
                return;
            }

            // Ctrl + Shift-klick på en kropp stänger av dess rörelse under ett test. Markeringen ändras inte, och inget dras.
            if (ctrl && shift && !alt && _owner.HitTester.MotionAt(e.Location) is { } body)
            {
                _drag = null;
                _dragMoved = false;
                _rotate = null;
                _clickCycle = null;
                _pendingCycle = null;
                _owner.RaiseBodyReleaseRequested(body);
                return;
            }

            // Ett vanligt klick på en kropp medan testet går stänger av dess rörelse när knappen släpps, om musen inte har dragits.
            if (!ctrl && !shift && !alt && _owner.TestRunning()) _clickedBody = _owner.HitTester.MotionAt(e.Location);
            _pressedAt = Environment.TickCount64;

            // Det som ett klick här kan markera, i klickordning: bara constraints på ett streck, annars Verlets, den innersta först, och ytor och volymer.
            var candidates = _owner.HitTester.ObjectsAt(e.Location);
            _drag = null;
            _dragMoved = false;

            // På en tom plats vrider ett drag vyn, se SceneViewport.RotateBy, eller med
            // Shift, när inget med en storlek är markerat, den yttersta Verleten. Ett
            // klick på en tom plats utan att musen dras avmarkerar, men först när knappen släpps, så att markeringen
            // behålls när vyn vrids.
            _rotate = null;
            _rotated = false;
            _clearOnClick = false;
            _mouseDownAt = e.Location;
            if (shift && !ctrl) _turning = SceneTurn.At(new EditorScene3D(_owner), e.Location);
            if (candidates.Count == 0)
            {
                _rotate = (e.Location, RotationPivot());
                _clickCycle = null;
                _clearOnClick = !ctrl;
                return;
            }

            // Det första under punkten markeras, och ett nytt klick på samma punkt går vidare till nästa, men inte från ett
            // constraint-streck till Verleten bakom. Ctrl-klick följer samma regler.
            var hit = CycleClick(e.Location, candidates, ctrl, out var previous);

            if (ctrl)
            {
                // Ctrl-klick lägger till en Verlet, constraint, yta eller volym i markeringen, eller tar bort den om
                // den redan är markerad, även en sammansatt Verlet. En tom plats ändrar inte markeringen.
                // Går klicket vidare till nästa större Verlet ångras först förra Ctrl-klicket på punkten,
                // så att det växlar mellan dem och resten av markeringen behålls.
                if (previous != null && !ReferenceEquals(previous, hit)) _owner.Selection.ToggleSelected(previous);
                _owner.Selection.ToggleSelected(hit);
                return;
            }

            // Ett klick som går vidare till nästa markerar bara den, men först när musknappen släpps
            // utan att musen flyttats: trycker man på samma punkt för att dra det markerade dras det i stället.
            _mouseDownAt = e.Location;
            _pendingCycle = null;
            if (previous != null && !ReferenceEquals(previous, hit))
            {
                if (_owner.Selection.IsSelected(previous))
                {
                    _pendingCycle = hit;
                    BeginDrag(e.Location);
                    return;
                }
                _owner.Selection.Selected = hit;
            }
            // Ett klick på något som redan är markerat behåller hela markeringen, så att allt kan dras.
            else if (!_owner.Selection.IsSelected(hit))
                _owner.Selection.Selected = hit;
            else if (!ReferenceEquals(_owner.Selection._selected, hit))
                _owner.Selection.SetSelection(_owner.Selection._selectedVerlets.ToList(), _owner.Selection._selectedConstraints.ToList(), hit, _owner.Selection._selectedFigures.ToList());

            BeginDrag(e.Location);
        }

        // Pågående drag som vrider vyn: var musen var senast och punkten som vyn vrids kring.
        private (Point last, Vector3 pivot)? _rotate;
        private bool _rotated;
        private bool _clearOnClick;


        /// <summary>
        /// Rörelsen för kroppen som ett vanligt klick började på under ett test. Den tas när knappen trycks, eftersom kroppen kan ha gått
        /// vidare när den släpps.
        /// </summary>
        private SceneConstraint? _clickedBody;

        /// <summary>När knappen trycktes, i millisekunder.</summary>
        private long _pressedAt;

        /// <summary>
        /// Om musen fortfarande gör ett klick på <see cref="_clickedBody"/>. Kroppen går, och handen följer gärna med den, så ett kort tryck är
        /// ett klick hur långt musen än hinner, och ett längre är det tills musen har flyttats en bit. Annars blev det ett drag, som stannar testet.
        /// </summary>
        private bool ClickingBody(Point at) =>
            _clickedBody != null && !_rotated && !_dragMoved &&
            (Environment.TickCount64 - _pressedAt < 400 || SceneHitTester.Distance(new PointF(_mouseDownAt.X, _mouseDownAt.Y), at) <= 4f * SamePointPixels);

        /// <summary>Alt hölls nere när knappen trycktes: dras inte musen görs ett Alt-klick när den släpps.</summary>
        private bool _altClick;

        /// <summary>
        /// Alt-klick på en kropp markerar dess rörelse (MotionConstraint), i stället för den constraint eller Verlet som
        /// ligger under pekaren. Finns ingen rörelse där är det som ett vanligt klick.
        /// </summary>
        private void AltClick(Point at)
        {
            if (_owner.HitTester.MotionAt(at) is { } motion)
            {
                _clickCycle = null;
                _owner.Selection.Selected = motion;
                return;
            }
            var candidates = _owner.HitTester.ObjectsAt(at);
            if (candidates.Count == 0) _clickCycle = null;
            _owner.Selection.Selected = candidates.Count == 0 ? null : CycleClick(at, candidates, false, out _);
        }

        /// <summary>
        /// Punkten som vyn vrids kring: den markerade Verletens mitt, mitten av den minsta sfären runt dem om flera är markerade, och
        /// annars mitten av Root, alltså hela scenen.
        /// </summary>
        private Vector3 RotationPivot() =>
            _owner.Selection._selectedVerlets is { Count: > 0 } selected ? SceneRoot.Enclosing(selected).center
            : _owner.Scene is { } scene ? SceneRoot.Of(scene).Position : Vector3.Zero;

        /// <summary>
        /// Ändrar varje radie, och det största avståndet från mitten till ett hörn i de markerade ytorna och volymerna, lika många meter som
        /// musens avstånd från mitten har ändrats sedan den började. Hörnen flyttas så att formen är densamma, och de fasta avstånden mellan
        /// dem ändras i samma takt, så att storleken håller i ett test. Hörnens egna radier ändras inte.
        /// </summary>
        private void ResizeTo(Resize resize, Point at)
        {
            float change = PlaneDistance(resize.Center, at) - resize.Distance;
            bool changed = false;
            foreach (var (verlet, start) in resize.Verlets)
            {
                float wanted = MathF.Max(MinimumResizeRadius, start + change);
                float radius = _owner.Composites.AllowedRadius(verlet, wanted);
                if (radius > wanted) _owner.SetStatusMessage($"Verlet {verlet.Id} kan inte bli mindre än {radius:0.###} m, så att dess inre Verlets ryms.");
                if (radius == verlet.Radius) continue;
                if (!_resizeChanged) BeginChange();
                // Bara den egna radien ändras, inte det som ligger inuti, se SceneComposites.SetRadius.
                _owner.Composites.SetRadius(verlet, radius);
                _resizeChanged = changed = true;
            }
            if (resize.Corners is { } corners)
            {
                float scale = MathF.Max(MinimumResizeRadius, corners.Size + change) / corners.Size;
                _owner.Composites.RememberPositions();
                foreach (var (verlet, start) in corners.Verlets)
                {
                    var position = corners.Middle + scale * (start - corners.Middle);
                    if (position == verlet.Position) continue;
                    if (!_resizeChanged) BeginChange();
                    verlet.Position = position;
                    _resizeChanged = changed = true;
                }
                foreach (var (constraint, length) in corners.Lengths) constraint.Distance = scale * length;
                if (changed) _owner.Composites.SyncComposites(); // det som ligger i ett hörn följer med
            }
            if (!changed) return;
            _owner.Invalidate();
            _owner.RaiseSelectionChanged(EventArgs.Empty); // så att radien i panelen och egenskapsfönstret följer med
        }

        private void EndResize()
        {
            if (!_resizeChanged) return;
            _resizeChanged = false;
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        internal void MouseMove(MouseEventArgs e)
        {
            if (Hold.MouseMove(e)) return;

            if (_rotate is { } rotate)
            {
                if ((e.Button & MouseButtons.Left) == 0) { _rotate = null; HideRotationLine(); return; }
                if (!_rotated && (ClickingBody(e.Location) || SceneHitTester.Distance(new PointF(_mouseDownAt.X, _mouseDownAt.Y), e.Location) <= SamePointPixels)) return;
                // Klicket kan ha ändrat markeringen, som på ett constraint-streck, och därmed vad vyn vrids kring.
                if (!_rotated) rotate.pivot = RotationPivot();
                _rotated = true;
                _owner.Cursor = Cursors.SizeAll;
                Rotate(rotate.last, e.Location, rotate.pivot);
                _rotate = (e.Location, rotate.pivot);
                return;
            }

            if (_resize is { } resize)
            {
                if (_resizeAwaitsDrag && SceneHitTester.Distance(new PointF(_mouseDownAt.X, _mouseDownAt.Y), e.Location) <= SamePointPixels) return;
                _owner.Cursor = Cursors.SizeNWSE;
                if ((e.Button & MouseButtons.Left) == 0) return;
                _resizeAwaitsDrag = false;
                ResizeTo(resize, e.Location);
                return;
            }

            if (_owner.Adding.Placement._placingVerlet) _owner.Cursor = Cursors.Cross;

            else if (_drag == null)
                _owner.Cursor = _owner.HitTester.HitTest(e.Location) switch
                {
                    null => Cursors.Default,
                    _ => Cursors.SizeAll
                };

            if (_drag == null || (e.Button & MouseButtons.Left) == 0) return;
            // En MouseMove utan att musen har flyttats, som kan komma direkt efter ett klick, är inget drag.
            if (!_dragMoved && e.Location == _mouseDownAt) return;
            if (!_dragMoved && _owner.TestRunning() &&
                (ClickingBody(e.Location) || SceneHitTester.Distance(new PointF(_mouseDownAt.X, _mouseDownAt.Y), e.Location) <= SamePointPixels)) return;
            if (!_dragMoved)
            {
                if (_dragBlocked != null) { _owner.SetStatusMessage(_dragBlocked); _dragBlocked = null; }
                if (_drag.Count == 0) return; // allt markerat är låst
                BeginChange();
            }
            var plane = _owner.Viewport.ToPlane(e.Location);
            _owner.Composites.RememberPositions();
            foreach (var (verlet, offset) in _drag)
                verlet.Position = _owner.Viewport.WithPlane(verlet.Position, plane + offset);
            _owner.Composites.SyncComposites(); // de inre i en sammansatt Verlet följer med
            _dragMoved = true;
            _owner.Invalidate();
            _owner.RaiseSelectionChanged(EventArgs.Empty); // så att koordinaterna i panelen följer med
        }

        internal void MouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;

            if (ClickingBody(e.Location)) _owner.RaiseBodyReleaseRequested(_clickedBody!);
            _clickedBody = null;

            if (_rotate != null)
            {
                _rotate = null;
                if (_rotated) EndRotate();
                else if (_altClick) AltClick(_mouseDownAt);
                else if (_clearOnClick) _owner.Selection.Selected = null;

                _rotated = _clearOnClick = _altClick = false;
                return;
            }

            if (_resize != null)
            {
                _resize = null;
                EndResize();
                return;
            }

            // Släpptes knappen på samma punkt var det ett klick, och då växlar det till nästa större Verlet.
            bool click = SceneHitTester.Distance(new PointF(_mouseDownAt.X, _mouseDownAt.Y), e.Location) <= SamePointPixels;
            if (_pendingCycle is { } next)
            {
                _pendingCycle = null;
                if (click)
                {
                    _owner.Selection.Selected = next;
                    _drag = null;
                    if (_dragMoved) _owner.RaiseSceneChanged(EventArgs.Empty);
                    return;
                }
            }

            if (_drag != null && _dragMoved)
            {
                if (!click) _clickCycle = null; // efter ett drag är det inte längre samma punkt

                _owner.Viewport.GrowToFit();
                _owner.RaiseSceneChanged(EventArgs.Empty);
                _owner.Invalidate();
            }
            _drag = null;
        }

        // ---- Esc avbryter det som musen gör ----

        // Hur det var när musknappen trycktes ner, eller när Shift, Ctrl eller Alt trycktes utan den: vyn, rutnätens vridning och scenens första Verlet.
        private (SceneCamera View, SceneTurn.State Turn, SceneVerlet? First) _start;

        // Verletarna och de fasta avstånden precis innan musen ändrade något, eller null om den inte har gjort det. Ett test kan ha flyttat dem sedan _start.
        private (List<(SceneVerlet Verlet, Vector3 Position, float Radius, float? MinRadius)> Verlets, List<(SceneConstraint Constraint, float? Length)> Lengths)? _sceneBefore;

        // Ställer tillbaka det som huvudfönstret håller reda på, se SceneView.StateBeforeDrag.
        private Action? _undoInForm;

        // Det som musen har vridit i ett test som går, och hur mycket.
        private (HashSet<int> Contents, Quaternion Turn)? _turnedInTest;

        // En ny Verlet som placerades när knappen trycktes ner, och det som var markerat innan.
        private SceneVerlet? _placed;
        private (List<SceneVerlet> Verlets, List<SceneConstraint> Constraints, object? Primary, List<SceneFigure> Figures) _selectedBeforePlacing;

        private void RememberStart()
        {
            _sceneBefore = null;
            _undoInForm = null;
            _turnedInTest = null;
            _placed = null;
            if (_owner.Scene is { } scene) _start = (_owner.Viewport.Camera, _owner.Turn.Save(), scene.Verlets.FirstOrDefault());
        }

        /// <summary>Musen ska just börja ändra scenen: minns den, så att Esc kan ställa tillbaka den, och stannar ett pågående test.</summary>
        private void BeginChange()
        {
            _undoInForm ??= _owner.StateBeforeDrag();
            _sceneBefore ??= ([.. _owner.Scene!.Verlets.Select(v => (v, v.Position, v.Radius, v.MinRadius))], [.. _owner.Scene.Constraints.Select(c => (c, c.Distance))]);
            _owner.RaiseDragStarted();
        }

        /// <summary>
        /// Avbryter det som musen håller på med, med eller utan musknapp: scenen, vyn och ett pågående test blir som innan, och en ny Verlet som
        /// placeras tas bort. Inget mer händer förrän knappen eller tangenterna har släppts. False om inget pågick.
        /// </summary>
        private bool Cancel()
        {
            if (!Hold.Cancel() && _rotate == null && _resize == null && _drag == null) return false;

            // Har Reset View bytt ut scenens Verlets under tiden finns inget att ställa tillbaka.
            if (_owner.Scene is { } scene && (_start.First == null || scene.Verlets.Contains(_start.First))) Restore(scene);

            _rotate = null;
            _resize = _heldResize = null;
            _drag = null;
            _turning = null;
            _turningSelected = null;
            _pendingCycle = null;
            _clickCycle = null;
            _dragBlocked = null;
            _rotated = _clearOnClick = _altClick = _dragMoved = _turnChanged = _resizeChanged = _resizeAwaitsDrag = false;
            RememberStart();
            HideRotationLine();
            _owner.Cursor = Cursors.Default;
            _owner.SetStatusMessage("Avbrutet med Esc: allt är som innan musen flyttades.");
            _owner.Invalidate();
            return true;
        }

        private void Restore(Scene scene)
        {
            if (_turnedInTest is { } turned)
            {
                // Testet har gått vidare under tiden, så det vrids tillbaka därifrån det är nu.
                var center = _turningSelected?.Center(_owner.Selection._selectedVerlets.Count > 0) ?? _turning!.Outer.Position;
                _owner.TurnInTest(turned.Contents, center, Quaternion.Conjugate(turned.Turn));
            }
            _owner.Turn.Restore(_start.Turn);
            if (_sceneBefore is { } before)
            {
                foreach (var (verlet, position, radius, minRadius) in before.Verlets)
                    (verlet.Position, verlet.Radius, verlet.MinRadius) = (position, radius, minRadius);
                foreach (var (constraint, length) in before.Lengths) constraint.Distance = length;
            }
            if (_placed is { } placed)
            {
                scene.Verlets.Remove(placed);
                var (verlets, constraints, primary, figures) = _selectedBeforePlacing;
                _owner.Selection.SetSelection(verlets, constraints, primary, figures);
                _owner.RaiseSceneChanged(EventArgs.Empty);
            }
            if (_sceneBefore != null || _placed != null) _owner.PositionsChanged(keep: true);
            if (_owner.Viewport.Camera != _start.View) _owner.Viewport.Camera = _start.View;
            _undoInForm?.Invoke();
            _owner.RaiseSelectionChanged(EventArgs.Empty); // så att panelen och egenskapsfönstret följer med
        }

        internal void KeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && Cancel())
            {
                e.Handled = true;
                return; // markeringen är kvar
            }
            if (e.KeyCode is not (Keys.ShiftKey or Keys.ControlKey or Keys.Menu)) Hold.Stop();
            if (e.KeyCode == Keys.Delete)
            {
                _owner.Editing.DeleteSelected();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                // Avslutar ett pågående tillägg och avmarkerar alla Verlets och constraints. Inget raderas.
                _owner.Adding.CancelPending();
                _owner.Selection.SetSelection([], [], null);
                e.Handled = true;
            }

            // Ctrl+A och Ctrl+Skift+A hanteras här och inte som kortkommandon i menyn, så att
            // Ctrl+A fortsätter markera text i panelens fält och i egenskapsfönstret.
            else if (e.KeyCode == Keys.A && e.Control)
            {
                if (e.Shift) _owner.Selection.SelectAllConstraints();
                else _owner.Selection.SelectAllVerlets();
                e.Handled = true;
            }
            // Ctrl+X, Ctrl+C och Ctrl+V likaså, så att de fortsätter gälla text i egenskapsfönstret.
            else if (e.KeyCode == Keys.X && e.Control && !e.Shift && !e.Alt)
            {
                _owner.Editing.CutSelected();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.C && e.Control && !e.Shift && !e.Alt)
            {
                _owner.Editing.CopySelected();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.V && e.Control && !e.Shift && !e.Alt)
            {
                _owner.Editing.Paste();
                e.Handled = true;
            }
        }
    }
}

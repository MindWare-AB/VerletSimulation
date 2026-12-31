using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>
    /// Ritar en Scene i 2D, ovanifrån eller från sidan, och låter användaren lägga till,
    /// markera, dra och ta bort Verlets och constraints. Allt i scenen är Verlets: en Verlet
    /// som andra ska vara inuti ritas genomskinlig, som en behållare, och alla andra fyllda.
    /// Koordinaten som inte syns i vyn (y ovanifrån, z från sidan) ändras aldrig av att dra.
    /// </summary>
    public class SceneView : UserControl
    {
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Scene? Scene
        {
            get => _scene;
            set
            {
                _scene = value;
                Composites.KeepAsIs(); // scenen visas som den är sparad
                Adding.CancelPending();
                Selection.Selected = null;
                Viewport.ResetRotation();
                Viewport.FitToScene();
            }
        }

        private Scene? _scene;

        /// <summary>Vilka typer av constraints som ritas. Det markerades constraints ritas alltid.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public HashSet<SceneConstraintType> VisibleConstraintTypes { get; } = [.. Enum.GetValues<SceneConstraintType>()];

        /// <summary>
        /// View > Show 3D: scenen ritas med belysta klot och cylindrar, se Scene3DRenderer, i stället för ringar och streck.
        /// Vyn, musen och tangenterna är desamma.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Show3D
        {
            get => _show3D;
            set
            {
                if (value == _show3D) return;
                _show3D = value;
                Invalidate();
            }
        }

        private bool _show3D;

        /// <summary>
        /// View > Show Grid 2D: ett rutnät i vyns plan, xy i From Side och xz i From Top, med rutor som är ungefär en tiondel av vyn, bakom allt i scenen, se
        /// SceneRenderer.PlaneGridLines. Av från start och sparas inte.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowPlaneGrid
        {
            get => _showPlaneGrid;
            set
            {
                if (value == _showPlaneGrid) return;
                _showPlaneGrid = value;
                Invalidate();
            }
        }

        private bool _showPlaneGrid;

        /// <summary>De Verlets som inte syns och inte går att klicka på, se <see cref="VerletCore.Scene.HiddenInside"/>. Bara i 3D; i 2D syns allt.</summary>
        internal Dictionary<int, int> HiddenVerlets() => Show3D && Scene != null ? Scene.HiddenInside() : [];

        /// <summary>
        /// View > Show Grid 3D: klotrutnätet ritas på de Verlets som har andra Verlets inuti sig, i 2D och 3D, se SceneRenderer.HasGrid.
        /// Av från start, och sparas inte.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowSphereGrids
        {
            get => _showSphereGrids;
            set
            {
                if (value == _showSphereGrids) return;
                _showSphereGrids = value;
                Invalidate();
            }
        }

        private bool _showSphereGrids;

        /// <summary>
        /// View > Show Volume: volymerna syns och går att klicka på. En markerad syns ändå, som en markerad constraint. Av när en scen öppnas,
        /// på när en volym läggs till, och sparas inte.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowVolumes
        {
            get => _showVolumes;
            set
            {
                if (value == _showVolumes) return;
                _showVolumes = value;
                Invalidate();
            }
        }

        private bool _showVolumes;

        /// <summary>Om en yta eller volym syns, se <see cref="ShowVolumes"/>.</summary>
        internal bool IsVisible(SceneFigure figure) => !figure.IsVolume || ShowVolumes || Selection.IsSelectedFigure(figure);

        /// <summary>
        /// View > Show Direction: den svarta pilen med hastighetens x, y och z ritas under Test > Iterate, se
        /// SceneRenderer.DrawVelocities. Av från start. Huvudets riktning, se <see cref="Facing"/>, påverkas inte.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowDirection
        {
            get => _showDirection;
            set
            {
                if (value == _showDirection) return;
                _showDirection = value;
                Invalidate();
            }
        }

        private bool _showDirection;

        protected override void Dispose(bool disposing)
        {
            if (disposing) _renderer?.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>Skapar en ny Verlet med egenskaperna från panelen. Id och position sätts av SceneView.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Func<SceneVerlet>? NewVerletFactory { get; set; }

        /// <summary>Instruktion eller meddelande till användaren, t.ex. vad som ska klickas härnäst.</summary>
        [Browsable(false)]
        public string StatusMessage
        {
            get => _statusMessage;
            private set { _statusMessage = value; StatusMessageChanged?.Invoke(this, EventArgs.Empty); }
        }

        private string _statusMessage = "";

        internal void SetStatusMessage(string message) => StatusMessage = message;

        public event EventHandler? SelectionChanged;

        /// <summary>Scenen har ändrats: något har lagts till, flyttats eller tagits bort.</summary>
        public event EventHandler? SceneChanged;

        public event EventHandler? StatusMessageChanged;

        public SceneView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            DoubleBuffered = true;
            BackColor = ColorScheme.Background;
        }

        /// <summary>Svenskt namn på en constrainttyp, för panel och statusrad.</summary>
        public static string NameOf(SceneConstraintType type) => ConstraintKind.Of(type).Name;

        /// <summary>Vyn har panorerats eller zoomats, eller scenens utsträckning har ändrats.</summary>
        public event EventHandler? ViewChanged;

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ViewChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Visas som ett felmeddelande, t.ex. när ingen av två Verlets omsluter den andra.</summary>
        public event EventHandler<string>? ErrorReported;

        /// <summary>Visar en varning innan något tas bort och svarar true om det ska tas bort ändå, se <see cref="SceneEditing.DeleteSelected"/>.</summary>
        internal Func<string, bool>? ConfirmRemoval;

        /// <summary>Visar en varning innan fasta avstånd läggs till mot en yttre Verlet och svarar true om de ska läggas till ändå, se <see cref="ConstraintRules.AddDistanceBetweenSelected"/>.</summary>
        internal Func<string, bool>? ConfirmOuterDistances;

        internal void ReportError(string message)
        {
            StatusMessage = message;
            ErrorReported?.Invoke(this, message);
        }

        /// <summary>Iterate hittade ingen lösning där alla constraints är uppfyllda; texten förklarar varför.</summary>
        public event EventHandler<string>? IterationFailed;

        /// <summary>Ctrl + Shift-klick på en kropp med en rörelse: kroppens rörelse, se SceneHitTester.MotionAt.</summary>
        public event EventHandler<SceneConstraint>? BodyReleaseRequested;

        internal void RaiseBodyReleaseRequested(SceneConstraint motion) => BodyReleaseRequested?.Invoke(this, motion);

        /// <summary>Användaren har lagt till minst en constraint av typen med Constraint > Add, så att typen ska visas.</summary>
        public event EventHandler<SceneConstraintType>? ConstraintAdded;

        internal void RaiseConstraintAdded(SceneConstraintType type) => ConstraintAdded?.Invoke(this, type);

        /// <summary>En yta eller volym har lagts till med Surface > Add eller Volume > Add.</summary>
        public event EventHandler<SceneFigure>? FigureAdded;

        internal void RaiseFigureAdded(SceneFigure figure) => FigureAdded?.Invoke(this, figure);

        /// <summary>
        /// Om scenen simuleras just nu. Då räknas musen som dragen först när den har flyttats några pixlar, så att ett
        /// klick på något som rör sig inte blir ett drag, som stannar testet.
        /// </summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal Func<bool> TestRunning { get; set; } = () => false;

        /// <summary>Hur den yttersta Verleten har vridits med Shift och musen.</summary>
        internal SceneTurn Turn { get; } = new();

        /// <summary>
        /// Vrider det som ligger i en Verlet, med dessa id, runt en punkt i testet som går, utan att det stannar. False om inget test går.
        /// </summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal Func<HashSet<int>, System.Numerics.Vector3, System.Numerics.Quaternion, bool> TurnInTest { get; set; } = (_, _, _) => false;

        /// <summary>
        /// Hämtas innan musen ändrar scenen: det som huvudfönstret ska göra om Esc avbryter, för att ett pågående test ska gå vidare och
        /// scenen inte räknas som ändrad.
        /// </summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal Func<Action> StateBeforeDrag { get; set; } = () => () => { };

        /// <summary>
        /// Användaren börjar ändra scenen med musen: dra Verlets eller ändra en radie med Shift + drag. Skickas vid
        /// den första flytten, innan något har ändrats, så att ett test i huvudfönstret hinner stanna.
        /// </summary>
        public event EventHandler? DragStarted;

        /// <summary>
        /// Anropas när Verletarnas positioner eller radier har ändrats utifrån, t.ex. av ett simuleringssteg i
        /// huvudfönstret: de sammansatta Verlets följer sina inre i stället för att flytta dem, vyn zoomar ut om
        /// något hamnar utanför, och vyn och egenskapsfönstrets koordinater ritas om. Scenen räknas inte som
        /// ändrad av vyn; det sköter den som anropar. Med <paramref name="keep"/> visas allt precis som det är, till exempel
        /// ett sparat läge, och de sammansatta Verlets följer inte sina inre.
        /// </summary>
        public void PositionsChanged(bool keep = false)
        {
            if (keep) Composites.KeepAsIs();
            else Composites.ResetCompositePositions();
            Viewport.GrowToFit();
            Invalidate();
        }

        /// <summary>Väljer bort allt, t.ex. när scenens Verlets har bytts ut och markeringen pekar på de gamla.</summary>
        public void ClearSelection() => Selection.SetSelection([], [], null);

        /// <summary>
        /// Ändrar radien för bara <paramref name="verlet"/>, t.ex. i egenskapsfönstret, och säger till om den blev större än
        /// den valda för att de inre ska rymmas; se SceneComposites.SetRadius.
        /// </summary>
        public void SetRadius(SceneVerlet verlet, float radius)
        {
            Composites.SetRadius(verlet, radius);
            if (verlet.Radius > radius)
                SetStatusMessage($"Verlet {verlet.Id} kan inte bli mindre än {verlet.Radius:0.###} m, så att dess inre Verlets ryms.");
        }

        /// <summary>
        /// Skalar allt inuti <paramref name="verlet"/> med <paramref name="factor"/> när skalfaktorn för dess rörelse har ändrats i
        /// egenskapsfönstret; se SceneComposites.ScaleContents.
        /// </summary>
        public void ScaleContents(SceneVerlet verlet, float factor) => Composites.ScaleContents(verlet, factor);

        /// <summary>
        /// Anropas när en egenskap har ändrats i egenskapsfönstret. En ny position flyttar också allt inuti den valda Verleten lika
        /// mycket, se SceneComposites.MoveContentsOfSelected. Annars ändras bara den valda: varken de som ligger inuti den eller
        /// de som den ligger i, se SceneComposites.KeepAsIs.
        /// </summary>
        public void OnEdited()
        {
            Composites.MoveContentsOfSelected();
            Composites.KeepAsIs();
            Viewport.GrowToFit();
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData) =>
            (keyData & ~Keys.Shift) == Keys.Escape || keyData == Keys.Enter || base.IsInputKey(keyData);

        // Sant efter ett Alt-klick, tills Alt släpps.
        private bool _suppressAltUp;

        /// <summary>
        /// Ett Alt-klick har gjorts i vyn: när Alt släpps ska menyraden inte aktiveras, som den annars gör när Alt trycks
        /// och släpps.
        /// </summary>
        internal void SuppressMenuOnAltUp() => _suppressAltUp = true;

        public override bool PreProcessMessage(ref Message msg)
        {
            const int WM_KEYUP = 0x0101, WM_SYSKEYUP = 0x0105;
            if (_suppressAltUp && (msg.Msg == WM_SYSKEYUP || msg.Msg == WM_KEYUP) &&
                ((Keys)(int)(long)msg.WParam & Keys.KeyCode) == Keys.Menu)
            {
                _suppressAltUp = false;
                Input.Hold.Stop();
                return true; // släppet av Alt skickas inte vidare, så att menyraden inte aktiveras
            }
            return base.PreProcessMessage(ref msg);
        }

        // ---- Delarna ----
        //
        // Delarna skapas första gången de behövs, så att de finns även om basklassen anropar en
        // överlagrad metod redan medan kontrollen skapas.

        internal SceneViewport Viewport => _viewport ??= new(this);
        private SceneViewport? _viewport;
        internal SceneSelection Selection => _selection ??= new(this);
        private SceneSelection? _selection;
        internal SceneComposites Composites => _composites ??= new(this);
        private SceneComposites? _composites;
        internal SceneRenderer Renderer => _renderer ??= new(this);
        private SceneRenderer? _renderer;
        internal SceneHitTester HitTester => _hitTester ??= new(this);
        private SceneHitTester? _hitTester;
        internal SceneMouseInput Input => _input ??= new(this);
        private SceneMouseInput? _input;
        internal SceneAdding Adding => _adding ??= new(this);
        private SceneAdding? _adding;
        internal SceneEditing Editing => _editing ??= new(this);
        private SceneEditing? _editing;
        internal SceneIterator Iterator => _iterator ??= new(this);
        private SceneIterator? _iterator;
        internal SceneLocks Locks => _locks ??= new(this);
        private SceneLocks? _locks;

        internal void RaiseSelectionChanged(EventArgs e) => SelectionChanged?.Invoke(this, e);
        internal void RaiseSceneChanged(EventArgs e)
        {
            // Dubbletter av constraints tas alltid bort, hur de än har kommit till.
            if (Scene?.RemoveDuplicateConstraints() is { Count: > 0 } removed)
            {
                var kept = Selection._selectedConstraints.Where(c => !removed.Contains(c)).ToList();
                if (kept.Count < Selection._selectedConstraints.Count)
                    Selection.SetSelection(Selection._selectedVerlets.ToList(), kept,
                        Selection._selected is SceneConstraint c && removed.Contains(c) ? (object?)kept.LastOrDefault() ?? Selection._selectedVerlets.LastOrDefault() : Selection._selected,
                        Selection._selectedFigures.ToList());
                SetStatusMessage($"{StatusMessage} {removed.Count} dubbletter av constraints togs bort.".Trim());
            }
            SceneChanged?.Invoke(this, e);
        }
        internal void RaiseDragStarted() => DragStarted?.Invoke(this, EventArgs.Empty);
        internal void RaiseViewChanged(EventArgs e) => ViewChanged?.Invoke(this, e);
        internal void RaiseIterationFailed(string message) => IterationFailed?.Invoke(this, message);

        // ---- Händelser från kontrollen, vidare till delarna ----

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Renderer.Paint(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Input.MouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Input.MouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            Input.MouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            Input.KeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            Input.Hold.KeyUp();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            Input.Hold.Stop();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Input.Hold.Stop();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            _suppressAltUp = false; // släpps Alt i ett annat fönster, som efter Alt+Tab, märks det inte här
            Input.Hold.Stop();
        }

        // ---- Publika medlemmar, vidare till delarna ----

        /// <summary>
        /// Punkten i scenen, i meter, under en punkt i vyn, med vyns zoom, mitt och vridning. Djupet mot betraktaren går
        /// inte att läsa ur en 2D-punkt, så punkten ligger i planet genom origo som är vänt mot betraktaren: z = 0 från
        /// sidan och y = 0 ovanifrån.
        /// </summary>
        public Vector3 WorldAt(Point at) => Viewport.WithPlane(Vector3.Zero, Viewport.ToPlane(at));

        /// <inheritdoc cref="SceneViewport.View"/>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public EditorView View
        {
            get => Viewport.View;
            set => Viewport.View = value;
        }

        /// <inheritdoc cref="SceneViewport.MinZoom"/>
        public const float MinZoom = SceneViewport.MinZoom, MaxZoom = SceneViewport.MaxZoom;

        /// <inheritdoc cref="SceneViewport.Zoom"/>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float Zoom
        {
            get => Viewport.Zoom;
            set => Viewport.Zoom = value;
        }

        /// <inheritdoc cref="SceneViewport.ViewCenter"/>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Vector2 ViewCenter
        {
            get => Viewport.ViewCenter;
            set => Viewport.ViewCenter = value;
        }

        /// <inheritdoc cref="SceneViewport.VisibleSize"/>
        [Browsable(false)]
        public SizeF VisibleSize => Viewport.VisibleSize;

        /// <inheritdoc cref="SceneViewport.ContentExtent"/>
        [Browsable(false)]
        public float ContentExtent => Viewport.ContentExtent;

        /// <inheritdoc cref="SceneViewport.Camera"/>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SceneCamera Camera
        {
            get => Viewport.Camera;
            set => Viewport.Camera = value;
        }

        /// <inheritdoc cref="SceneViewport.FitToScene"/>
        public void FitToScene(bool resetZoom = true) => Viewport.FitToScene(resetZoom);

        /// <summary>
        /// View > Center: ställer vyn helt som vid start, utan kamerarotation, med zoom 1 och origo mitt i vyn. Inga
        /// Verlets flyttas.
        /// </summary>
        public void ResetView()
        {
            Viewport.ResetRotation();
            Viewport.FitToScene();
        }

        /// <summary>
        /// View > Reset: vyn som när editorn startar, från sidan, som <see cref="ResetView"/>, och planet i Show Grid 2D rakt igen om det har
        /// vridits med den yttersta Verleten, se <see cref="SceneTurn"/>. Inga Verlets flyttas eller vrids tillbaka.
        /// </summary>
        public void ResetViewAndGrid()
        {
            Turn.Plane = Matrix4x4.Identity;
            Viewport.View = EditorView.Side;
            ResetView();
        }

        /// <inheritdoc cref="SceneSelection.Selected"/>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public object? Selected
        {
            get => Selection.Selected;
            set => Selection.Selected = value;
        }

        /// <inheritdoc cref="SceneSelection.SelectedVerlets"/>
        [Browsable(false)]
        public IReadOnlyList<SceneVerlet> SelectedVerlets => Selection.SelectedVerlets;

        /// <inheritdoc cref="SceneSelection.SelectedFigures"/>
        [Browsable(false)]
        public IReadOnlyList<SceneFigure> SelectedFigures => Selection.SelectedFigures;

        /// <inheritdoc cref="SceneSelection.SelectedConstraints"/>
        [Browsable(false)]
        public IReadOnlyList<SceneConstraint> SelectedConstraints => Selection.SelectedConstraints;

        /// <inheritdoc cref="SceneEditing.ResizeSelected"/>
        public void ResizeSelected() => Editing.ResizeSelected();

        /// <inheritdoc cref="SceneEditing.RenumberVerlets"/>
        public void RenumberVerlets() => Editing.RenumberVerlets();

        /// <inheritdoc cref="SceneEditing.RenumberConstraints"/>
        public void RenumberConstraints() => Editing.RenumberConstraints();

        /// <inheritdoc cref="SceneSelection.ToggleSelected"/>
        internal void ToggleSelected(object item) => Selection.ToggleSelected(item);

        /// <inheritdoc cref="SceneSelection.DeselectAllVerlets"/>
        public void DeselectAllVerlets() => Selection.DeselectAllVerlets();

        /// <inheritdoc cref="SceneSelection.DeselectAllConstraints"/>
        public void DeselectAllConstraints() => Selection.DeselectAllConstraints();

        /// <summary>View > Undo: markerar det som var markerat förut.</summary>
        internal void RestoreSelection(List<SceneVerlet> verlets, List<SceneConstraint> constraints, List<SceneFigure> figures, object? primary)
        {
            Adding.CancelPending();
            Selection.SetSelection(verlets, constraints, primary, figures);
        }

        /// <inheritdoc cref="SceneSelection.SelectAllVerlets"/>
        public void SelectAllVerlets() => Selection.SelectAllVerlets();

        /// <inheritdoc cref="SceneSelection.SelectAllConstraints"/>
        public void SelectAllConstraints(SceneConstraintType? type = null) => Selection.SelectAllConstraints(type);

        /// <inheritdoc cref="SceneSelection.ConstraintsWithinSelected"/>
        internal IEnumerable<SceneConstraint> ConstraintsWithinSelected() => Selection.ConstraintsWithinSelected();

        /// <inheritdoc cref="ColorScheme.Inside"/>
        public static readonly Color InsideColor = ColorScheme.Inside;

        /// <inheritdoc cref="ColorScheme.Outside"/>
        public static readonly Color OutsideColor = ColorScheme.Outside;

        /// <inheritdoc cref="SceneRenderer.CompositeColor"/>
        public static readonly Color CompositeColor = SceneRenderer.CompositeColor;

        /// <inheritdoc cref="SceneRenderer.FormatMeters"/>
        public static string FormatMeters(float meters) => SceneRenderer.FormatMeters(meters);

        /// <inheritdoc cref="SceneAdding.BeginAddVerlet"/>
        public void BeginAddVerlet() => Adding.BeginAddVerlet();

        /// <inheritdoc cref="SceneAdding.AddConstraint"/>
        public void AddConstraint(SceneConstraintType type) => Adding.AddConstraint(type);

        /// <inheritdoc cref="SceneAdding.CancelPending"/>
        public void CancelPending() => Adding.CancelPending();

        /// <inheritdoc cref="SceneAdding.DefaultAngleRange"/>
        public const float DefaultAngleRange = SceneAdding.DefaultAngleRange;

        /// <inheritdoc cref="SceneEditing.DeleteSelected"/>
        public void DeleteSelected(bool verlets = true, bool constraints = true, bool surfaces = true, bool volumes = true) =>
            Editing.DeleteSelected(verlets, constraints, surfaces, volumes);

        /// <inheritdoc cref="FigureAdding.Add"/>
        public void AddFigure(bool volume) => Adding.Figures.Add(volume);

        /// <inheritdoc cref="SceneSelection.SelectAllFigures"/>
        public void SelectAllFigures(bool volumes) => Selection.SelectAllFigures(volumes);

        /// <inheritdoc cref="SceneSelection.DeselectAllFigures"/>
        public void DeselectAllFigures(bool volumes) => Selection.DeselectAllFigures(volumes);

        /// <inheritdoc cref="SceneEditing.MoveSelectedToOrigin"/>
        public void MoveSelectedToOrigin() => Editing.MoveSelectedToOrigin();

        /// <inheritdoc cref="SceneEditing.DuplicateSelected"/>
        public void DuplicateSelected() => Editing.DuplicateSelected();

        /// <inheritdoc cref="SceneEditing.Retarget"/>
        public void Retarget(Scene model, string modelName) => Editing.Retarget(model, modelName);

        /// <inheritdoc cref="SceneEditing.CutSelected"/>
        public void CutSelected() => Editing.CutSelected();

        /// <inheritdoc cref="SceneEditing.CopySelected"/>
        public void CopySelected() => Editing.CopySelected();

        /// <inheritdoc cref="SceneEditing.Paste"/>
        public void Paste() => Editing.Paste();

        /// <summary>
        /// Varje Verlets hastighet i m/s, efter id, som Test > Iterate sätter efter varje steg från simuleringen. Null, eller
        /// en Verlet som saknas, betyder ingen hastighet. Varje Verlet med inre Verlets får en pil som visar den, se
        /// SceneRenderer.DrawVelocities. Att sätta den ritar om vyn.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public IReadOnlyDictionary<int, Vector3>? Velocities
        {
            get => _velocities;
            set
            {
                if (ReferenceEquals(value, _velocities)) return;
                _velocities = value;
                Invalidate();
            }
        }

        private IReadOnlyDictionary<int, Vector3>? _velocities;

        /// <inheritdoc cref="SceneFacing"/>
        internal SceneFacing Facing { get; } = new();

        /// <inheritdoc cref="SceneEditing.MoveIntoProblem"/>
        public string? MoveIntoProblem(SceneVerlet verlet, SceneVerlet? target) => Editing.MoveIntoProblem(verlet, target);

        /// <inheritdoc cref="SceneEditing.MoveInto"/>
        public string? MoveInto(SceneVerlet verlet, SceneVerlet? target) => Editing.MoveInto(verlet, target);

        /// <inheritdoc cref="SceneEditing.CanPaste"/>
        [Browsable(false)]
        public bool CanPaste => Editing.CanPaste;

        /// <inheritdoc cref="SceneLocks.LockSelected"/>
        public void LockSelected() => Locks.LockSelected();

        /// <inheritdoc cref="SceneLocks.UnlockSelected"/>
        public void UnlockSelected() => Locks.UnlockSelected();

        /// <inheritdoc cref="SceneLocks.IsLocked"/>
        public bool IsLocked(SceneVerlet verlet) => Locks.IsLocked(verlet);

        /// <inheritdoc cref="SceneLocks.MoveBlocked"/>
        public string? MoveBlocked(SceneVerlet verlet) => Locks.MoveBlocked(verlet);

        /// <inheritdoc cref="SceneLocks.ResizeBlocked"/>
        public string? ResizeBlocked(SceneVerlet verlet) => Locks.ResizeBlocked(verlet);

        /// <inheritdoc cref="SceneEditing.AddSkeleton"/>
        public Dictionary<string, int> AddSkeleton(IReadOnlyList<(string name, Vector3 position, Color color)> joints,
                                                   IReadOnlyList<(string a, string b)> bones,
                                                   IReadOnlyList<(string a, string b)> braces,
                                                   IReadOnlyList<MotionAngle> angles,
                                                   float radius, float mass, float totalMass, string sourceName,
                                                   SceneVerlet? container = null) =>
            Editing.AddSkeleton(joints, bones, braces, angles, radius, mass, totalMass, sourceName, container);

        /// <summary>
        /// Den markerade Verlet som något nytt ska läggas inuti: den som klickades senast, eller, om ingen sådan
        /// finns, den enda markerade Verleten. Null om ingen Verlet är markerad.
        /// </summary>
        public SceneVerlet? SelectedVerlet =>
            Selection._selected as SceneVerlet ?? (Selection._selectedVerlets.Count == 1 ? Selection._selectedVerlets[0] : null);

        /// <inheritdoc cref="SceneEditing.UpdateShared"/>
        public void UpdateShared() => Editing.UpdateShared();

        /// <inheritdoc cref="SceneEditing.AddFromFile"/>
        public void AddFromFile(Scene source, string path) => Editing.AddFromFile(source, path);

        /// <inheritdoc cref="SceneEditing.ImportScene"/>
        public void ImportScene(Scene imported, string sourceName) => Editing.ImportScene(imported, sourceName);

        /// <inheritdoc cref="SceneIterator.DefaultMaxIterations"/>
        public const int DefaultMaxIterations = SceneIterator.DefaultMaxIterations;

        /// <inheritdoc cref="SceneIterator.DefaultIterateTolerance"/>
        public const float DefaultIterateTolerance = SceneIterator.DefaultIterateTolerance;

        /// <inheritdoc cref="SceneIterator.MaxIterations"/>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int MaxIterations
        {
            get => Iterator.MaxIterations;
            set => Iterator.MaxIterations = value;
        }

        /// <inheritdoc cref="SceneIterator.IterateTolerance"/>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float IterateTolerance
        {
            get => Iterator.IterateTolerance;
            set => Iterator.IterateTolerance = value;
        }

        /// <inheritdoc cref="SceneIterator.IterateConstraints"/>
        public void IterateConstraints() => Iterator.IterateConstraints();
    }
}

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
                Composites.ResetCompositePositions();
                Adding.CancelPending();
                Selection.Selected = null;
                Viewport.FitToScene();
            }
        }

        private Scene? _scene;

        /// <summary>Vilka typer av constraints som ritas. Det markerades constraints ritas alltid.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public HashSet<SceneConstraintType> VisibleConstraintTypes { get; } = [.. Enum.GetValues<SceneConstraintType>()];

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
            BackColor = Color.FromArgb(20, 20, 28);
        }

        /// <summary>Svenskt namn på en constrainttyp, för panel och statusrad.</summary>
        public static string NameOf(SceneConstraintType type) => type switch
        {
            SceneConstraintType.Distance => "fast avstånd",
            SceneConstraintType.Inside => "inuti",
            SceneConstraintType.Angle => "vinkel",
            _ => "utanför"
        };

        /// <summary>Vyn har panorerats eller zoomats, eller scenens utsträckning har ändrats.</summary>
        public event EventHandler? ViewChanged;

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ViewChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Visas som ett felmeddelande, t.ex. när ingen av två Verlets omsluter den andra.</summary>
        public event EventHandler<string>? ErrorReported;

        internal void ReportError(string message)
        {
            StatusMessage = message;
            ErrorReported?.Invoke(this, message);
        }

        /// <summary>
        /// Man försökte skapa eller lägga en Body där den inte får ligga; texten förklarar varför. En Body får inte
        /// ligga i en annan Body, utom en InnerBody i en InnerBody, se Body.NestingRule.
        /// </summary>
        public event EventHandler<string>? BodyRuleBroken;

        internal void ReportBodyRule(string message)
        {
            StatusMessage = "En Body kan inte ligga där. Ändringen gjordes inte.";
            BodyRuleBroken?.Invoke(this, message);
        }

        /// <summary>
        /// Om <paramref name="verlet"/> är scenens yttersta Body, <see cref="VerletCore.Scene.RootBody"/>. Den kan markeras och
        /// dras och ingå i constraints som en vanlig Verlet, men finns inte bland scenens Verlets, så den kan inte tas bort eller kopieras.
        /// </summary>
        internal bool IsRootBody(SceneVerlet verlet) => Scene?.RootBody is { } root && ReferenceEquals(root, verlet);

        /// <summary>Felmeddelandet när scenens yttersta Body är markerad för något den inte kan vara med i.</summary>
        internal const string RootBodyNotAllowed =
            "Scenens yttersta Body kan inte tas bort eller kopieras. Alla Verlets i scenen ingår i den. Skapa en ny med File > New Body.";

        /// <summary>
        /// Kontrollerar att scenen har en yttersta Body, som nya Verlets kan läggas i. Saknas den visas ett
        /// felmeddelande om att File > New Body > Inner eller Outer behövs först, och false returneras.
        /// </summary>
        internal bool RequireRootBody(string what)
        {
            if (Scene == null) return false;
            if (Scene.RootBody != null) return true;
            ReportBodyRule($"{what} gjordes inte: scenen saknar en Body, och en Verlet får aldrig stå fristående.\n\n" +
                "Skapa en scen med en Body med File > New Body > Inner eller File > New Body > Outer först.");
            return false;
        }

        /// <summary>
        /// Kontrollerar att scenen följer regeln för kroppar i kroppar efter en ändring som har lagt till Verlets och
        /// constraints sist i scenen. Bryter den mot regeln tas de bort igen, så att scenen blir som före ändringen,
        /// ett felmeddelande visas, och false returneras.
        /// </summary>
        internal bool KeepIfNestingAllowed(int verletsBefore, int constraintsBefore, string what)
        {
            if (Scene == null || SceneBodies.NestingError(Scene) is not { } error) return true;
            Scene.Verlets.RemoveRange(verletsBefore, Scene.Verlets.Count - verletsBefore);
            Scene.Constraints.RemoveRange(constraintsBefore, Scene.Constraints.Count - constraintsBefore);
            Composites.ResetCompositePositions();
            ReportBodyRule($"{what} gjordes inte.\n\n{error}");
            Invalidate();
            return false;
        }

        /// <summary>Iterate hittade ingen lösning där alla constraints är uppfyllda; texten förklarar varför.</summary>
        public event EventHandler<string>? IterationFailed;

        /// <summary>Anropas av panelen när något ändrats utanför vyn, t.ex. en position.</summary>
        public void OnEdited()
        {
            Composites.SyncComposites(); // en sammansatt Verlet som fått ny position tar med sig sina inre
            Viewport.GrowToFit();
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData == Keys.Escape || keyData == Keys.Enter || base.IsInputKey(keyData);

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

        internal void RaiseSelectionChanged(EventArgs e) => SelectionChanged?.Invoke(this, e);
        internal void RaiseSceneChanged(EventArgs e) => SceneChanged?.Invoke(this, e);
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

        // ---- Publika medlemmar, vidare till delarna ----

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

        /// <inheritdoc cref="SceneViewport.GridStep"/>
        [Browsable(false)]
        public float GridStep => Viewport.GridStep;

        /// <inheritdoc cref="SceneViewport.FitToScene"/>
        public void FitToScene(bool resetZoom = true) => Viewport.FitToScene(resetZoom);

        /// <inheritdoc cref="SceneViewport.CenterOn"/>
        public void CenterOn(Vector3 p) => Viewport.CenterOn(p);

        /// <inheritdoc cref="SceneViewport.FrameCircle"/>
        public void FrameCircle(Vector3 center, float radius) => Viewport.FrameCircle(center, radius);

        // ---- Test i huvudfönstret ----

        /// <summary>
        /// TestBody under ett test i huvudfönstret, med mittpunkt och radie i meter, eller null utan test. Den ritas som en
        /// blå genomskinlig ring bakom allt annat, och finns inte i scenen.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public (Vector3 Center, float Radius)? TestRing
        {
            get => _testRing;
            set { _testRing = value; Invalidate(); }
        }

        private (Vector3 Center, float Radius)? _testRing;

        /// <summary>
        /// Om Shift + drag med vänster knapp flyttar kroppen i ett test, se <see cref="ShiftDragged"/>. Annars gör Shift
        /// ingenting särskilt, och klicket markerar som vanligt.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShiftDragEnabled { get; set; }

        /// <summary>
        /// Under Shift + drag, när <see cref="ShiftDragEnabled"/> är satt: hur långt musen har flyttats sedan förra gången,
        /// i meter i scenen, i vyns plan; den dolda koordinaten är 0. Markeringen ändras inte.
        /// </summary>
        public event Action<Vector3>? ShiftDragged;

        /// <summary>När vänster knapp släpps efter ett drag med Shift, se <see cref="ShiftDragged"/>.</summary>
        public event Action? ShiftDragEnded;

        /// <summary>När ett vanligt drag av markerade Verlets börjar, alltså när användaren börjar flytta något i scenen.</summary>
        public event Action? DragStarted;

        internal void RaiseShiftDragged(Vector3 move) => ShiftDragged?.Invoke(move);
        internal void RaiseShiftDragEnded() => ShiftDragEnded?.Invoke();
        internal void RaiseDragStarted() => DragStarted?.Invoke();

        /// <summary>
        /// Scenens positioner har ändrats utifrån, t.ex. av ett test: de sammansatta Verlets glömmer var de låg, så att
        /// deras inre inte flyttas en gång till, och vyn ritas om.
        /// </summary>
        public void PositionsChanged()
        {
            Composites.ResetCompositePositions();
            Viewport.GrowToFit();
            Invalidate();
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

        /// <inheritdoc cref="SceneSelection.SelectedConstraints"/>
        [Browsable(false)]
        public IReadOnlyList<SceneConstraint> SelectedConstraints => Selection.SelectedConstraints;

        /// <inheritdoc cref="SceneSelection.DeselectAllVerlets"/>
        public void DeselectAllVerlets() => Selection.DeselectAllVerlets();

        /// <inheritdoc cref="SceneSelection.DeselectAllConstraints"/>
        public void DeselectAllConstraints() => Selection.DeselectAllConstraints();

        /// <inheritdoc cref="SceneSelection.SelectAllVerlets"/>
        public void SelectAllVerlets() => Selection.SelectAllVerlets();

        /// <inheritdoc cref="SceneSelection.SelectAllConstraints"/>
        public void SelectAllConstraints() => Selection.SelectAllConstraints();

        /// <inheritdoc cref="SceneRenderer.InsideColor"/>
        public static readonly Color InsideColor = SceneRenderer.InsideColor;

        /// <inheritdoc cref="SceneRenderer.OutsideColor"/>
        public static readonly Color OutsideColor = SceneRenderer.OutsideColor;

        /// <inheritdoc cref="SceneRenderer.CompositeColor"/>
        public static readonly Color CompositeColor = SceneRenderer.CompositeColor;

        /// <inheritdoc cref="SceneRenderer.FormatMeters"/>
        public static string FormatMeters(float meters) => SceneRenderer.FormatMeters(meters);

        /// <inheritdoc cref="SceneAdding.BeginAddVerlet"/>
        public void BeginAddVerlet() => Adding.BeginAddVerlet();

        /// <inheritdoc cref="SceneAdding.BeginAddConstraint"/>
        public void BeginAddConstraint(SceneConstraintType type) => Adding.BeginAddConstraint(type);

        /// <inheritdoc cref="SceneAdding.CancelPending"/>
        public void CancelPending() => Adding.CancelPending();

        /// <inheritdoc cref="SceneAdding.DefaultAngleRange"/>
        public const float DefaultAngleRange = SceneAdding.DefaultAngleRange;

        /// <inheritdoc cref="SceneEditing.DeleteSelected"/>
        public void DeleteSelected(bool verlets = true, bool constraints = true) => Editing.DeleteSelected(verlets, constraints);

        /// <inheritdoc cref="SceneEditing.DuplicateSelected"/>
        public void DuplicateSelected() => Editing.DuplicateSelected();

        /// <inheritdoc cref="SceneEditing.AddSkeleton"/>
        public Dictionary<string, int> AddSkeleton(IReadOnlyList<(string name, Vector3 position, Color color)> joints,
                                                   IReadOnlyList<(string a, string b)> bones,
                                                   IReadOnlyList<(string a, string b)> braces,
                                                   IReadOnlyList<MotionAngle> angles,
                                                   float radius, float mass, float totalMass, string sourceName) =>
            Editing.AddSkeleton(joints, bones, braces, angles, radius, mass, totalMass, sourceName);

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

        /// <inheritdoc cref="SceneIterator.UpdateBodies"/>
        public bool UpdateBodies() => Iterator.UpdateBodies();

        /// <inheritdoc cref="SceneIterator.UpdateBodiesIfValid"/>
        public string? UpdateBodiesIfValid() => Iterator.UpdateBodiesIfValid();
    }
}

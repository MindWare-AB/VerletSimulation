using System.Numerics;

namespace VerletEditor
{
    // View > Undo: ångrar det senaste som bara ändrar det som syns: vyn, vad som är markerat och kryssvalen i menyn View.
    // Verletarnas data ändras aldrig, så en flyttad Verlet flyttas inte tillbaka.
    public partial class EditorForm
    {
        // Så många ändringar kan ångras; de äldsta glöms.
        private const int MaxViewUndo = 100;

        /// <summary>
        /// En ändring att ångra: vyn, vad som var markerat eller kryssvalen, som det var före den. Bara ett av dem är satt. Efter View > Reset
        /// har vyn också hur rutnätets plan var vridet.
        /// </summary>
        private sealed record ViewUndoStep(SceneCamera? View = null, SelectionState? Selection = null, bool[]? Shown = null, Matrix4x4? Plane = null);

        /// <summary>Det markerade. Objekten själva sparas, inte id, som kan ha återanvänts när något har tagits bort.</summary>
        private sealed record SelectionState(List<SceneVerlet> Verlets, List<SceneConstraint> Constraints, List<SceneFigure> Figures, object? Primary)
        {
            public bool SameItems(SelectionState other) =>
                Verlets.SequenceEqual(other.Verlets) && Constraints.SequenceEqual(other.Constraints) && Figures.SequenceEqual(other.Figures);
        }

        // Den senaste sist.
        private readonly List<ViewUndoStep> _viewUndo = [];

        // Vyn efter den senaste avslutade ändringen, och om en ändring pågår just nu.
        private SceneCamera _settledView = new();
        private bool _viewChanging;

        // Det markerade och kryssvalen efter den senaste ändringen, och om det markerade håller på att ändras.
        private SelectionState _settledSelection = new([], [], [], null);
        private bool[] _settledShown = [];
        private bool _selectionChanging;

        // Kryssvalen i menyn View som bara ändrar hur scenen visas.
        private ToolStripMenuItem[] ShownItems() =>
        [
            show3DMenuItem, showGrid2DMenuItem, showGridMenuItem, showDistanceMenuItem, showInsideMenuItem,
            showOutsideMenuItem, showAngleMenuItem, showSurfaceMenuItem, showVolumeInsideMenuItem, showVolumeOutsideMenuItem, showDirectionMenuItem
        ];

        private bool _undoing;

        // En rörelse, t.ex. ett drag med musen eller flera steg med zoomreglaget, är många små ändringar. De räknas som
        // en enda, som är klar när vyn har stått still så här länge och ingen musknapp är nedtryckt.
        private System.Windows.Forms.Timer _viewSettleTimer = null!;

        private void InitViewUndo()
        {
            components ??= new System.ComponentModel.Container();
            _viewSettleTimer = new System.Windows.Forms.Timer(components) { Interval = 400 };
            _viewSettleTimer.Tick += (_, _) => { if (MouseButtons == MouseButtons.None) SettleView(); };
            undoViewMenuItem.Click += (_, _) => UndoView();
            sceneView.ViewChanged += (_, _) => RememberView();
            sceneView.SelectionChanged += (_, _) => RememberSelection();
            foreach (var item in ShownItems()) item.CheckedChanged += (_, _) => RememberShown();
            ClearViewUndo();
        }

        /// <summary>View > Reset: vyn och rutnätet som från början, som en enda ändring att ångra.</summary>
        private void ResetViewAndGrid()
        {
            SettleSelection();
            SettleView();
            var before = new ViewUndoStep(View: _settledView, Plane: sceneView.Turn.Plane);
            sceneView.ResetViewAndGrid();
            SettleView();
            bool moved = _settledView != before.View;
            if (moved) _viewUndo.RemoveAt(_viewUndo.Count - 1); // den som RememberView lade till, utan rutnätet
            if (moved || before.Plane != sceneView.Turn.Plane) AddUndo(before);
            UpdateViewMenuChecks();
            sceneView.SetStatusMessage("Reset: vyn är som från början, från sidan, med origo mitt på skärmen och rutnätet rakt. Inga Verlets är flyttade.");
            UpdateMenus();
        }

        private void AddUndo(ViewUndoStep undo)
        {
            _viewUndo.Add(undo);
            if (_viewUndo.Count > MaxViewUndo) _viewUndo.RemoveAt(0);
        }

        /// <summary>Vyn har kanske ändrats: vid början av en ändring sparas vyn som den var innan.</summary>
        private void RememberView()
        {
            // Skickas även när bara scenens utsträckning har ändrats, och då är vyn densamma.
            if (!_viewChanging && sceneView.Camera == _settledView) return;
            if (!_viewChanging)
            {
                _viewChanging = true;
                SettleSelection(); // det som markerades före vyn ångras för sig
                AddUndo(new ViewUndoStep(View: _settledView));
            }
            _viewSettleTimer.Stop();
            _viewSettleTimer.Start();
        }

        /// <summary>Den pågående ändringen av vyn är klar; nästa blir en ny att ångra.</summary>
        private void SettleView()
        {
            _viewSettleTimer.Stop();
            _viewChanging = false;
            _settledView = sceneView.Camera;
            // En rörelse som slutade där den började är inget att ångra.
            if (_viewUndo.Count > 0 && _viewUndo[^1] is { View: { } view, Plane: null } && view == _settledView)
                _viewUndo.RemoveAt(_viewUndo.Count - 1);
        }

        /// <summary>
        /// Det markerade har kanske ändrats. Ett klick kan ändra det i flera steg, så det jämförs först när klicket är
        /// färdigbehandlat, och räknas som en enda ändring.
        /// </summary>
        private void RememberSelection()
        {
            if (_undoing || _selectionChanging) return;
            if (!IsHandleCreated)
            {
                SettleSelection();
                return;
            }
            _selectionChanging = true;
            BeginInvoke(SettleSelection);
        }

        private void SettleSelection()
        {
            _selectionChanging = false;
            var before = _settledSelection;
            _settledSelection = CurrentSelection();
            // Skickas även när bara egenskaperna hos det markerade har ändrats, och då är markeringen densamma.
            if (_settledSelection.SameItems(before)) return;
            SettleView();
            AddUndo(new ViewUndoStep(Selection: before));
        }

        private SelectionState CurrentSelection() =>
            new([.. sceneView.SelectedVerlets], [.. sceneView.SelectedConstraints], [.. sceneView.SelectedFigures], sceneView.Selected);

        /// <summary>Ett kryssval i menyn View har ändrats av användaren, inte av att en scen öppnas.</summary>
        private void RememberShown()
        {
            if (_undoing || _updatingControls) return;
            SettleSelection();
            SettleView();
            AddUndo(new ViewUndoStep(Shown: _settledShown));
            _settledShown = CurrentShown();
        }

        private bool[] CurrentShown() => [.. ShownItems().Select(item => item.Checked)];

        /// <summary>Glömmer historiken, när en annan scen visas.</summary>
        private void ClearViewUndo()
        {
            _viewUndo.Clear();
            _settledSelection = CurrentSelection();
            _settledShown = CurrentShown();
            SettleView();
        }

        /// <summary>
        /// View > Undo: ångrar den senaste ändringen. Var det vyn ställs den tillbaka, med zoom, position och vridning; var
        /// det markeringen eller ett kryssval blir det som förut. Flera i rad går
        /// längre tillbaka. Verletarnas data ändras aldrig.
        /// </summary>
        private void UndoView()
        {
            SettleSelection();
            SettleView();
            while (_viewUndo.Count > 0)
            {
                var undo = _viewUndo[^1];
                _viewUndo.RemoveAt(_viewUndo.Count - 1);
                string? done;
                _undoing = true;
                try
                {
                    done = Undo(undo);
                }
                finally
                {
                    _undoing = false;
                }
                _settledSelection = CurrentSelection();
                _settledShown = CurrentShown();
                SettleView();
                if (done == null) continue;
                sceneView.SetStatusMessage(done);
                UpdateMenus();
                return;
            }
            sceneView.SetStatusMessage("Undo: det finns inget att ångra.");
            UpdateMenus();
        }

        /// <summary>Ångrar ett steg och ger texten till statusraden, eller null om det inte ändrade något.</summary>
        private string? Undo(ViewUndoStep undo)
        {
            if (undo.Selection is { } selection)
            {
                // Det som har tagits bort sedan dess kan inte markeras igen.
                var verlets = selection.Verlets.Where(_scene.Verlets.Contains).ToList();
                var constraints = selection.Constraints.Where(_scene.Constraints.Contains).ToList();
                var figures = selection.Figures.Where(_scene.Figures.Contains).ToList();
                var target = new SelectionState(verlets, constraints, figures, selection.Primary switch
                {
                    SceneVerlet v when verlets.Contains(v) => v,
                    SceneConstraint c when constraints.Contains(c) => c,
                    SceneFigure s when figures.Contains(s) => s,
                    _ => SceneSelection.LastOf(verlets, constraints, figures)
                });
                if (target.SameItems(CurrentSelection())) return null;
                sceneView.RestoreSelection(target.Verlets, target.Constraints, target.Figures, target.Primary);
                return "Undo: markeringen är som före den senaste ändringen.";
            }
            if (undo.Shown is { } shown)
            {
                var items = ShownItems();
                for (int i = 0; i < items.Length; i++) items[i].Checked = shown[i];
                return "Undo: kryssvalen i menyn View är som före den senaste ändringen.";
            }
            if (undo.View is { } view)
            {
                _settledView = view; // så att återställningen inte själv räknas som en ändring
                if (undo.Plane is { } plane) sceneView.Turn.Plane = plane;
                sceneView.Camera = view;
                UpdateViewMenuChecks();
            }
            return "Undo: vyn är tillbaka som före den senaste ändringen. Scenen är inte ändrad.";
        }

        private void UpdateViewMenuChecks()
        {
            topViewMenuItem.Checked = sceneView.View == EditorView.Top;
            sideViewMenuItem.Checked = sceneView.View == EditorView.Side;
        }
    }
}

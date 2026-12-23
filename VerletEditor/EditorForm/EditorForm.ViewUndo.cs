using System.Numerics;

namespace VerletEditor
{
    // View > Undo: ångrar den senaste förflyttningen, av vyn eller av Verlets, men inga ändringar av konstruktionen.
    public partial class EditorForm
    {
        // Så många förflyttningar kan ångras; de äldsta glöms.
        private const int MaxViewUndo = 100;

        /// <summary>
        /// En förflyttning att ångra: vyn före den, om vyn ändrades, och var varje flyttad Verlet var före och efter,
        /// efter id, om Verlets flyttades. Origo ändrar båda.
        /// </summary>
        private sealed record MoveUndo(SceneCamera? View, Dictionary<int, (Vector3 before, Vector3 after)>? Verlets);

        // Den senaste sist.
        private readonly List<MoveUndo> _viewUndo = [];

        // Vyn efter den senaste avslutade ändringen, och om en ändring pågår just nu.
        private SceneCamera _settledView = new();
        private bool _viewChanging;

        // Var alla Verlets var när ett drag, eller Origo, började, tills det är klart.
        private Dictionary<int, Vector3>? _positionsBeforeMove;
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
            sceneView.DragStarted += (_, _) => BeginMove();
            sceneView.SceneChanged += (_, _) => EndMove();
            ClearViewUndo();
        }

        private void AddUndo(MoveUndo undo)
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
                AddUndo(new MoveUndo(_settledView, null));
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
            if (_viewUndo.Count > 0 && _viewUndo[^1] is { Verlets: null } last && last.View == _settledView)
                _viewUndo.RemoveAt(_viewUndo.Count - 1);
        }

        /// <summary>Verlets börjar flyttas med musen eller Origo. Skickas innan något har flyttats.</summary>
        private void BeginMove()
        {
            if (_undoing) return;
            SettleView(); // en ändring av vyn före förflyttningen ångras för sig
            _positionsBeforeMove = _scene.Verlets.ToDictionary(v => v.Id, v => v.Position);
        }

        /// <summary>Förflyttningen är klar. Ändrades bara en radie finns inget att ångra här.</summary>
        private void EndMove()
        {
            if (_undoing || _positionsBeforeMove is not { } before) return;
            _positionsBeforeMove = null;
            var moved = _scene.Verlets.Where(v => before.TryGetValue(v.Id, out var old) && old != v.Position)
                .ToDictionary(v => v.Id, v => (before[v.Id], v.Position));
            if (moved.Count == 0) return;
            // Har vyn ändrats under förflyttningen, som av Origo, ångras de tillsammans.
            if (_viewChanging && _viewUndo.Count > 0) _viewUndo[^1] = _viewUndo[^1] with { Verlets = moved };
            else AddUndo(new MoveUndo(null, moved));
            SettleView();
        }

        /// <summary>Glömmer historiken, när en annan scen visas.</summary>
        private void ClearViewUndo()
        {
            _positionsBeforeMove = null;
            _viewUndo.Clear();
            SettleView();
        }

        /// <summary>
        /// View > Undo: ångrar den senaste förflyttningen. Var det vyn ställs den tillbaka, med zoom, position och
        /// vridning; var det Verlets flyttas de tillbaka. Flera i rad går längre tillbaka. Inget läggs till eller tas
        /// bort, och radier och constraints ändras inte.
        /// </summary>
        private void UndoView()
        {
            SettleView();
            if (_viewUndo.Count == 0)
            {
                sceneView.SetStatusMessage("Undo: det finns ingen förflyttning att ångra.");
                return;
            }
            var undo = _viewUndo[^1];
            _viewUndo.RemoveAt(_viewUndo.Count - 1);
            _undoing = true;
            try
            {
                if (undo.Verlets != null) sceneView.MoveBack(undo.Verlets);
                if (undo.View is { } view)
                {
                    _settledView = view; // så att återställningen inte själv räknas som en ändring
                    sceneView.Camera = view;
                    UpdateViewMenuChecks();
                }
            }
            finally
            {
                _undoing = false;
            }
            SettleView();
            sceneView.SetStatusMessage(undo.Verlets != null
                ? "Undo: Verletarna är tillbaka där de var före den senaste förflyttningen."
                : "Undo: vyn är tillbaka som före den senaste ändringen. Scenen är inte ändrad.");
        }

        private void UpdateViewMenuChecks()
        {
            topViewMenuItem.Checked = sceneView.View == EditorView.Top;
            sideViewMenuItem.Checked = sceneView.View == EditorView.Side;
        }
    }
}

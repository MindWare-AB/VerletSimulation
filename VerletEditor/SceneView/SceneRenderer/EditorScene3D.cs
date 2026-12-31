using System.Numerics;

namespace VerletEditor
{
    /// <summary>Editorns vy för <see cref="Scene3DRenderer"/>, med View > Show 3D: samma läge som i 2D, och editorns färger och markering.</summary>
    internal sealed class EditorScene3D(SceneView owner) : IScene3DView
    {
        public Scene? Scene => owner.Scene;
        public bool Shows3D => owner.Show3D;
        public Size ClientSize => owner.ClientSize;
        public int DeviceDpi => owner.DeviceDpi;
        public float PixelsPerMeter => owner.Viewport.PixelsPerMeter;
        public PointF OriginOnScreen => owner.Viewport.ToScreen(Vector3.Zero);
        public Matrix4x4 ScreenAxes => owner.Viewport.ScreenAxesMatrix;
        public Vector3 PositionOf(SceneVerlet verlet, int index) => verlet.Position;
        public Color ColorOf(SceneVerlet verlet) => verlet.Pinned ? ColorScheme.Verlet : ColorScheme.VerletFill;
        public bool IsBowl(SceneVerlet verlet) => false; // en tom Verlet visas alltid fylld i editorn
        public bool IsSelected(SceneVerlet verlet) => owner.Selection.IsSelectedVerlet(verlet.Id);
        public bool IsSelected(SceneConstraint constraint) => owner.Selection.IsSelectedConstraint(constraint);
        public bool IsSelected(SceneFigure figure) => owner.Selection.IsSelectedFigure(figure);
        public bool IsVisible(SceneConstraint constraint) => owner.Renderer.IsVisible(constraint);
        public bool IsVisible(SceneFigure figure) => owner.IsVisible(figure);
        public bool HasGrid(SceneVerlet verlet) => owner.Renderer.HasGrid(verlet);
        public float YawOf(SceneVerlet verlet, IReadOnlyDictionary<int, SceneVerlet> byId) => owner.Turn.IsRolling(verlet.Id) ? 0f : owner.Facing.YawOf(verlet, byId);
        public Quaternion TurnOf(SceneVerlet verlet) => owner.Turn.Of(verlet.Id);
        public IReadOnlyList<BackdropLine> BackdropLines => owner.Renderer.PlaneGridLines();
        public void Invalidate() => owner.Invalidate();
    }
}

namespace VerletEditor
{
    /// <summary>
    /// En SplitContainer som flyttar avskiljaren medan man drar i den, så att panelerna ritas om direkt. Den vanliga
    /// SplitContainer visar bara en streckad linje under dragningen och ändrar panelerna först när musknappen släpps.
    /// </summary>
    public class LiveSplitContainer : SplitContainer
    {
        // Avståndet från avskiljarens kant till muspekaren när dragningen började, eller null när ingen dragning pågår.
        private int? _dragOffset;

        private bool IsVertical => Orientation == Orientation.Vertical;

        private int Along(Point p) => IsVertical ? p.X : p.Y;

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && !IsSplitterFixed && SplitterRectangle.Contains(e.Location))
            {
                _dragOffset = Along(e.Location) - SplitterDistance;
                Capture = true;
                return;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragOffset is not int offset)
            {
                base.OnMouseMove(e); // sätter bl.a. muspekaren över avskiljaren
                return;
            }

            int length = IsVertical ? Width : Height;
            int max = Math.Max(Panel1MinSize, length - SplitterWidth - Panel2MinSize);
            int distance = Math.Clamp(Along(e.Location) - offset, Panel1MinSize, max);
            if (distance == SplitterDistance) return;

            SplitterDistance = distance;
            // Rita om panelerna nu, och inte först när musen står still.
            Panel1.Update();
            Panel2.Update();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragOffset != null)
            {
                _dragOffset = null;
                Capture = false;
                return;
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            _dragOffset = null;
            base.OnMouseCaptureChanged(e);
        }
    }
}

namespace VerletEditor
{
    // Musens position i statusraden: i pixlar på skärmen och i meter i scenen.
    public partial class EditorForm
    {
        private readonly ToolStripStatusLabel mouseScreenLabel = new() { Name = "mouseScreenLabel" };
        private readonly ToolStripStatusLabel mouseWorldLabel = new() { Name = "mouseWorldLabel" };

        // Var musen är i ritfönstret, eller null när den är utanför.
        private Point? _mouseAt;

        private void InitMousePosition()
        {
            // Fast bredd efter en lång text, så att fälten och statustexten inte hoppar när siffrorna ändras.
            foreach (var (label, widest, tip) in new[]
            {
                (mouseScreenLabel, "Skärm: -8888, -8888 px", "Musens position på skärmen, i pixlar från övre vänstra hörnet."),
                (mouseWorldLabel, "Värld: x -888,88  y -888,88  z -888,88 m", "Musens position i scenen, i meter, i planet genom origo som är vänt mot dig.")
            })
            {
                label.AutoSize = false;
                label.TextAlign = ContentAlignment.MiddleLeft;
                label.BorderSides = ToolStripStatusLabelBorderSides.Left;
                label.ToolTipText = tip;
                label.Size = new Size(TextRenderer.MeasureText(widest, statusStrip.Font).Width + 8, statusLabel.Height);
                statusStrip.Items.Insert(statusStrip.Items.IndexOf(zoomLabel), label);
            }
            sceneView.MouseMove += (_, e) => { _mouseAt = e.Location; UpdateMousePosition(); };
            sceneView.MouseLeave += (_, _) => { _mouseAt = null; UpdateMousePosition(); };
            UpdateMousePosition();
        }

        /// <summary>Visar musens position, eller ett streck när den är utanför ritfönstret.</summary>
        private void UpdateMousePosition()
        {
            if (_mouseAt is not { } at)
            {
                mouseScreenLabel.Text = "Skärm: –";
                mouseWorldLabel.Text = "Värld: –";
                return;
            }
            var screen = sceneView.PointToScreen(at);
            var world = sceneView.WorldAt(at);
            mouseScreenLabel.Text = $"Skärm: {screen.X}, {screen.Y} px";
            mouseWorldLabel.Text = $"Värld: x {Meters(world.X)}  y {Meters(world.Y)}  z {Meters(world.Z)} m";
        }

        // Avrundat först, och + 0 så att ett litet negativt tal inte visas som -0,00.
        private static string Meters(float value) => (MathF.Round(value, 2) + 0f).ToString("0.00");
    }
}

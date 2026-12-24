using System.Diagnostics;

namespace VerletEditor
{
    // Antalet ritade bilder per sekund i statusraden, medan ett test går.
    public partial class EditorForm
    {
        private readonly ToolStripStatusLabel frameRateLabel = new() { Name = "frameRateLabel" };

        // Hur ofta fältet uppdateras: tillräckligt sällan för att siffran ska gå att läsa.
        private readonly System.Windows.Forms.Timer _frameRateTimer = new() { Interval = 500 };
        private readonly Stopwatch _frameRateClock = new();
        private int _paintedFrames;

        private void InitFrameRate()
        {
            // Fast bredd efter en lång text, så att statusraden inte hoppar när siffrorna ändras.
            frameRateLabel.AutoSize = false;
            frameRateLabel.TextAlign = ContentAlignment.MiddleLeft;
            frameRateLabel.BorderSides = ToolStripStatusLabelBorderSides.Left;
            frameRateLabel.ToolTipText = "Ritade bilder per sekund medan ett test går.";
            frameRateLabel.Size = new Size(TextRenderer.MeasureText("F/S: 888,8", statusStrip.Font).Width + 8, statusLabel.Height);
            statusStrip.Items.Insert(statusStrip.Items.IndexOf(zoomLabel), frameRateLabel);

            sceneView.Paint += (_, _) => _paintedFrames++;
            _frameRateTimer.Tick += (_, _) => UpdateFrameRate();
            FormClosed += (_, _) => _frameRateTimer.Stop();
            UpdateFrameRate();
            _frameRateTimer.Start();
        }

        /// <summary>
        /// Visar hur många bilder per sekund som har ritats sedan förra gången. Utan ett test som går ritas vyn bara om när
        /// något ändras, och då säger antalet inget om farten; fältet visar i stället ett streck.
        /// </summary>
        private void UpdateFrameRate()
        {
            double seconds = _frameRateClock.Elapsed.TotalSeconds;
            // Klockan går bara medan testet går, så att den första mätningen inte räknar med tiden före starten.
            if (!SceneTestRunning) { _frameRateClock.Reset(); frameRateLabel.Text = "F/S: –"; }
            else
            {
                if (seconds > 0) frameRateLabel.Text = $"F/S: {_paintedFrames / seconds:0.0}";
                _frameRateClock.Restart();
            }
            _paintedFrames = 0;
        }
    }
}

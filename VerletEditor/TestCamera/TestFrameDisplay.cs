using VerletSimulation;

namespace VerletEditor
{
    /// <summary>
    /// Visar vilken bildruta i rörelsefilen som spelas i ett testfönster, uppe till vänster i simuleringsvyn, och
    /// knapparna Previous och Next bredvid varandra under texten, som Test > Step använder. Texten uppdateras varje
    /// gång vyn ritas om, alltså efter varje steg.
    /// </summary>
    public sealed class TestFrameDisplay
    {
        private readonly MotionDrive _drive;
        private readonly SceneMotion _motion;
        private readonly Label _label;
        private readonly FlowLayoutPanel _buttons;
        private readonly Button _previous;
        private readonly Button _next;

        private TestFrameDisplay(SimulationView view, MotionDrive drive, SceneMotion motion, Action previous, Action next)
        {
            _drive = drive;
            _motion = motion;
            int Px(int logical) => view.LogicalToDeviceUnits(logical);
            _label = new Label
            {
                AutoSize = true,
                Location = new Point(Px(8), Px(8)),
                Padding = new Padding(Px(6), Px(3), Px(6), Px(3)),
                BackColor = Color.FromArgb(35, 35, 45),
                ForeColor = Color.Gainsboro,
                Font = new Font(view.Font.FontFamily, view.Font.Size * 1.15f, FontStyle.Bold),
            };
            Button StepButton(string text, Action click)
            {
                var button = new Button
                {
                    Text = text,
                    AutoSize = true,
                    MinimumSize = new Size(Px(80), 0),
                    UseVisualStyleBackColor = true,
                    Margin = new Padding(0, 0, Px(6), 0),
                };
                button.Click += (_, _) => click();
                return button;
            }
            _previous = StepButton("Previous", previous);
            _next = StepButton("Next", next);
            // Knapparna bredvid varandra, Previous till vänster och Next till höger, i en panel som får sin bredd av dem.
            _buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.FromArgb(35, 35, 45),
                Padding = new Padding(0),
                Margin = new Padding(0),
                Visible = false,
            };
            _buttons.Controls.AddRange([_previous, _next]);
            view.Controls.Add(_label);
            view.Controls.Add(_buttons);
            view.Invalidated += (_, _) => Refresh();
            Refresh();
            // Panelen läggs under texten, som får sin höjd först när den har en text.
            _buttons.Location = new Point(Px(8), _label.Bottom + Px(6));
        }

        /// <summary>
        /// Lägger till texten och knapparna i testfönstrets simuleringsvy. <paramref name="previous"/> körs när Previous
        /// trycks och <paramref name="next"/> när Next trycks. Null om vyn inte hittas.
        /// </summary>
        public static TestFrameDisplay? Install(Form window, MotionDrive drive, SceneMotion motion, Action previous, Action next) =>
            TestCamera.FindView(window) is { } view ? new TestFrameDisplay(view, drive, motion, previous, next) : null;

        /// <summary>Om knapparna Previous och Next visas, alltså om Test > Step är aktivt.</summary>
        public bool Stepping
        {
            get => _buttons.Visible;
            set => _buttons.Visible = value;
        }

        /// <summary>Om Previous går att trycka på, alltså om det finns en sparad bildruta att backa till.</summary>
        public bool CanGoBack
        {
            get => _previous.Enabled;
            set => _previous.Enabled = value;
        }

        /// <summary>Visar den bildruta som spelas nu: dess plats i filen, numret i filen och varvet.</summary>
        public void Refresh()
        {
            string text;
            if (_drive.FrameCount <= 1)
                text = "Viloställning";
            else
            {
                int index = _drive.FrameIndex;
                string file = _motion.MotionFile.Length > 0 ? $" i {_motion.MotionFile}" : "";
                text = $"Bildruta {index + 1} av {_drive.FrameCount}   (nr {_motion.FirstFrameNumber + index}{file})   varv {_drive.Loop + 1}";
            }
            // Rotens position med millimeter, så att det syns att kroppen förflyttas även med ett steg på en bildruta.
            var root = _drive.RootPosition;
            text += $"\nRot: x {root.X:0.000}  y {root.Y:0.000}  z {root.Z:0.000} m";
            if (_label.Text != text) _label.Text = text;
        }
    }
}

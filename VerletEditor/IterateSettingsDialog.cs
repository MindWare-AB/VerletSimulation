namespace VerletEditor
{
    /// <summary>
    /// Constraint > Iterate Settings: största antal varv för Iterate och toleransen, i millimeter, inom
    /// vilken varje constraint måste vara uppfylld. Värdena gäller tills editorn stängs.
    /// </summary>
    public class IterateSettingsDialog : Form
    {
        private readonly NumericUpDown _rounds;
        private readonly NumericUpDown _tolerance;

        /// <summary>Största antal varv som kan väljas.</summary>
        public const int MaxRounds = 1_000_000;

        public int Rounds => (int)_rounds.Value;

        /// <summary>Toleransen i meter.</summary>
        public float Tolerance => (float)_tolerance.Value / 1000f;

        public IterateSettingsDialog(int rounds, float tolerance)
        {
            Text = "Iterate Settings";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Font = SystemFonts.MessageBoxFont ?? Font;

            int Px(int logical) => LogicalToDeviceUnits(logical);

            _rounds = new NumericUpDown
            {
                Minimum = 1,
                Maximum = MaxRounds,
                Increment = 100,
                ThousandsSeparator = true,
                Value = Math.Clamp(rounds, 1, MaxRounds),
                Width = Px(140),
                Anchor = AnchorStyles.Left
            };
            _tolerance = new NumericUpDown
            {
                DecimalPlaces = 4,
                Minimum = 0.0001m,
                Maximum = 1000m,
                Increment = 0.1m,
                Value = Math.Clamp(Math.Round((decimal)tolerance * 1000m, 4), 0.0001m, 1000m),
                Width = Px(140),
                Anchor = AnchorStyles.Left
            };

            var grid = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Padding = new Padding(Px(16)),
            };
            Label LabelFor(string text) => new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, Px(6), Px(12), Px(6)) };
            grid.Controls.Add(LabelFor("Största antal varv:"), 0, 0);
            grid.Controls.Add(_rounds, 1, 0);
            grid.Controls.Add(LabelFor("Tolerans (mm):"), 0, 1);
            grid.Controls.Add(_tolerance, 1, 1);
            grid.Controls.Add(new Label
            {
                Text = "Iterate flyttar Verletarna och ändrar aldrig längden på ett fast avstånd.\n\nIterate avbryts med ett felmeddelande om inte alla constraints är uppfyllda inom toleransen när antalet varv är nått.",
                AutoSize = true,
                MaximumSize = new Size(Px(340), 0),
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, Px(8), 0, Px(8))
            }, 0, 2);
            grid.SetColumnSpan(grid.GetControlFromPosition(0, 2)!, 2);

            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(Px(80), 0) };
            var cancel = new Button { Text = "Avbryt", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(Px(80), 0) };
            var reset = new Button { Text = "Standard", AutoSize = true, MinimumSize = new Size(Px(80), 0) };
            reset.Click += (_, _) =>
            {
                _rounds.Value = SceneView.DefaultMaxIterations;
                _tolerance.Value = Math.Round((decimal)SceneView.DefaultIterateTolerance * 1000m, 4);
            };
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
            buttons.Controls.AddRange([cancel, ok, reset]);
            grid.Controls.Add(buttons, 0, 3);
            grid.SetColumnSpan(buttons, 2);

            Controls.Add(grid);
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }
}

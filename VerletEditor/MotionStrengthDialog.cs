namespace VerletEditor
{
    /// <summary>
    /// Test > Motion Strength: hur hårt varje led dras mot sin plats i rörelsens aktuella bildruta, i procent av
    /// avståndet per delsteg. 0 stänger av dragningen. Värdet gäller tills editorn stängs.
    /// </summary>
    public class MotionStrengthDialog : Form
    {
        private readonly NumericUpDown _percent;

        /// <summary>Styrkan som andel, från 0 till 1.</summary>
        public float Strength => (float)_percent.Value / 100f;

        public MotionStrengthDialog(float strength)
        {
            Text = "Motion Strength";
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

            _percent = new NumericUpDown
            {
                DecimalPlaces = 1,
                Minimum = 0m,
                Maximum = 100m,
                Increment = 1m,
                Value = Math.Clamp(Math.Round((decimal)strength * 100m, 1), 0m, 100m),
                Width = Px(100),
                Anchor = AnchorStyles.Left
            };

            var grid = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Padding = new Padding(Px(16)),
            };
            grid.Controls.Add(new Label { Text = "Styrka (% per delsteg):", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, Px(6), Px(12), Px(6)) }, 0, 0);
            grid.Controls.Add(_percent, 1, 0);
            grid.Controls.Add(new Label
            {
                Text = "Hur stor del av avståndet till sin plats i rörelsens aktuella bildruta, räknat från roten, som varje led dras i varje delsteg. 0 stänger av dragningen. Ändringen gäller även testfönster som redan är öppna.",
                AutoSize = true,
                MaximumSize = new Size(Px(340), 0),
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, Px(8), 0, Px(8))
            }, 0, 1);
            grid.SetColumnSpan(grid.GetControlFromPosition(0, 1)!, 2);

            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(Px(80), 0) };
            var cancel = new Button { Text = "Avbryt", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(Px(80), 0) };
            var reset = new Button { Text = "Standard", AutoSize = true, MinimumSize = new Size(Px(80), 0) };
            reset.Click += (_, _) => _percent.Value = Math.Round((decimal)MotionDrive.DefaultStrength * 100m, 1);
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
            buttons.Controls.AddRange([cancel, ok, reset]);
            grid.Controls.Add(buttons, 0, 2);
            grid.SetColumnSpan(buttons, 2);

            Controls.Add(grid);
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }
}

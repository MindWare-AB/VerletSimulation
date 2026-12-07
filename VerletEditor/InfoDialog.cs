namespace VerletEditor
{
    /// <summary>
    /// Informationsfönster som ser ut som en MessageBox men är bredare. En MessageBox väljer själv sin
    /// bredd (444 pixlar vid 100 % skalning för hjälptexten), så den här är 50 % bredare: 666 pixlar.
    /// </summary>
    public class InfoDialog : Form
    {
        /// <summary>Fönstrets bredd i pixlar vid 100 % skalning: 50 % bredare än en MessageBox med samma text.</summary>
        public const int LogicalWidth = 666;

        public InfoDialog(string text, string title)
        {
            Text = title;
            Font = SystemFonts.MessageBoxFont ?? Font;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            BackColor = SystemColors.Window;

            int Px(int logical) => LogicalToDeviceUnits(logical);
            int iconSize = Px(32);
            int margin = Px(24);
            int gap = Px(16);
            int frame = Width - ClientSize.Width; // fönsterkanten, så att hela fönstret blir LogicalWidth brett
            int textWidth = Px(LogicalWidth) - frame - 2 * margin - iconSize - gap;

            var icon = new PictureBox
            {
                Image = SystemIcons.GetStockIcon(StockIconId.Info, iconSize).ToBitmap(),
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(iconSize, iconSize),
                Margin = new Padding(0, 0, gap, 0)
            };
            var label = new Label
            {
                Text = text,
                AutoSize = true,
                MinimumSize = new Size(textWidth, 0),
                MaximumSize = new Size(textWidth, 0),
                Margin = Padding.Empty
            };
            var ok = new Button
            {
                Text = "OK",
                DialogResult = DialogResult.OK,
                AutoSize = true,
                MinimumSize = new Size(Px(88), Px(26)),
                Anchor = AnchorStyles.Right
            };

            var content = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(margin),
                Margin = Padding.Empty
            };
            content.Controls.Add(icon, 0, 0);
            content.Controls.Add(label, 1, 0);

            // Knappraden har systemets grå färg, som i en MessageBox.
            var buttons = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = SystemColors.Control,
                Padding = new Padding(Px(12), Px(10), Px(12), Px(10)),
                Margin = Padding.Empty,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill
            };
            buttons.Controls.Add(ok);

            var layout = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty
            };
            layout.Controls.Add(content, 0, 0);
            layout.Controls.Add(buttons, 0, 1);
            Controls.Add(layout);

            AcceptButton = ok;
            CancelButton = ok;
        }
    }
}

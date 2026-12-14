namespace VerletSimulation
{
    /// <summary>
    /// Label som ritas dubbelbuffrat och helt själv, så att text som ändras ofta inte flimrar eller syns
    /// halvritad medan resten av fönstret ritas om. Varje ritning fyller hela ytan med bakgrundsfärgen och
    /// ritar texten ovanpå, i bufferten, så att Windows aldrig hinner sudda ytan i en annan färg först.
    /// </summary>
    public class BufferedLabel : Label
    {
        public BufferedLabel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.Opaque |
                     ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, false);
            DoubleBuffered = true;
        }

        /// <summary>Byter texten bara om den har ändrats, så att statusraden inte ritas om i onödan.</summary>
        public void SetText(string text)
        {
            if (text != Text) Text = text;
        }

        /// <summary>
        /// En dockad etikett får sin bredd (Top, Bottom), höjd (Left, Right) eller båda (Fill) bara av
        /// dockningen. Label sätter annars tillbaka storleken den fick när den skapades varje gång texten
        /// ändras, t.ex. 100 pixlar bred, och sedan sträcker dockningen ut den igen. Under tiden syns
        /// fönstrets ljusa bakgrund där etiketten nyss var, och statusraden blinkar mellan mörkt och vitt.
        /// Dockningen anger inga BoundsSpecified, så den påverkas inte.
        /// </summary>
        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
        {
            if (Dock is DockStyle.Top or DockStyle.Bottom or DockStyle.Fill && (specified & BoundsSpecified.Width) != 0)
                width = Width;
            if (Dock is DockStyle.Left or DockStyle.Right or DockStyle.Fill && (specified & BoundsSpecified.Height) != 0)
                height = Height;
            base.SetBoundsCore(x, y, width, height, specified);
        }

        // Bakgrunden ritas i OnPaint, i samma buffert som texten.
        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        /// <summary>Hur lång tid den senaste ritningen av etiketten tog, i millisekunder.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public double LastPaintMs { get; private set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            PaintLabel(e);
            LastPaintMs = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        private void PaintLabel(PaintEventArgs e)
        {
            var back = BackColor.A == 255 ? BackColor : Parent?.BackColor ?? SystemColors.Control;
            using (var brush = new SolidBrush(back))
                e.Graphics.FillRectangle(brush, ClientRectangle);

            var area = new Rectangle(Padding.Left, Padding.Top,
                                     Math.Max(0, ClientSize.Width - Padding.Horizontal),
                                     Math.Max(0, ClientSize.Height - Padding.Vertical));
            const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis;
            // Flera rader kan inte centreras lodrätt av TextRenderer, så texten mäts och flyttas ner till mitten.
            var size = TextRenderer.MeasureText(e.Graphics, Text, Font, area.Size, flags);
            int top = TextAlign switch
            {
                ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight => area.Top,
                ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => area.Bottom - size.Height,
                _ => area.Top + (area.Height - size.Height) / 2
            };
            var textArea = new Rectangle(area.Left, Math.Max(area.Top, top), area.Width, Math.Min(area.Height, size.Height));
            TextRenderer.DrawText(e.Graphics, Text, Font, textArea, ForeColor, back, flags);
        }
    }
}

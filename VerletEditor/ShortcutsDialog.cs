namespace VerletEditor
{
    /// <summary>
    /// Help > Keys and Mouse: beskriver vad musen och tangentkombinationerna gör. Fönstret hindrar inte editorn, så att
    /// det kan ligga framme medan man provar. Ändras en tangent i editorn ska texten här ändras också.
    /// </summary>
    public class ShortcutsDialog : Form
    {
        private static readonly (string heading, (string keys, string text)[] rows)[] Sections =
        [
            ("Musen i vyn",
            [
                ("Klick", "Markerar. Ett nytt klick på samma ställe går vidare till nästa som ligger där."),
                ("Klick på en gubbe under testet", "Stänger också av gubbens rörelse, så att den ramlar ihop. F7 ställer tillbaka."),
                ("Ctrl + Shift + klick på en gubbe", "Detsamma utan att markera, och även när testet stegas."),
                ("Ctrl + klick", "Lägger till i markeringen eller tar bort ur den."),
                ("Alt + klick", "Markerar gubbens rörelse."),
                ("Ctrl + Alt + klick", "Lägger till gubbens rörelse i markeringen eller tar bort den."),
                ("Drag på en Verlet, constraint, yta eller volym", "Flyttar den, eller allt markerat om den redan är markerad."),
                ("Drag på en tom plats", "Vrider världen runt den markerade Verleten, eller runt Root om ingen är markerad. Ett svart streck visas från mittpunkten till muspekaren."),
                ("Alt + flytta musen", "Vrider det markerade runt dess mitt, med allt inuti, på samma sätt som vyn vrids. Är inget markerat vrids världen. Ingen musknapp behövs."),
                ("Alt + Shift + flytta musen", "Vrider alltid världen, även när en Verlet fyller hela vyn och när något är markerat. Ingen musknapp behövs."),
                ("Shift + flytta musen", "Ändrar storleken på det markerade, även en yta eller volym: utåt från mitten blir det större, inåt mindre. Ingen musknapp behövs. Är inget markerat vrids den yttersta Verleten med allt inuti."),
                ("Ctrl + flytta musen", "Vrider vyn utan musknapp, om man börjar på en tom plats."),
            ]),
            ("Musen i trädet",
            [
                ("Klick", "Markerar samma Verlet eller constraint i vyn."),
                ("Ctrl + klick", "Lägger till i markeringen eller tar bort ur den."),
                ("Shift + klick", "Markerar alla rader från den som klickades senast."),
                ("Drag till en annan Verlet", "Lägger in Verleten i den."),
                ("Drag till Root", "Flyttar ut Verleten till översta nivån."),
            ]),
            ("Tangenter i vyn",
            [
                ("Delete", "Tar bort det markerade."),
                ("Esc", "Medan du drar med musen: avbryter och ställer tillbaka allt som det var innan. Annars avbryter den när en Verlet ska placeras, och avmarkerar allt."),
                ("Ctrl + A", "Markerar alla Verlets direkt inuti den markerade, eller direkt under Root om ingen är markerad."),
                ("Ctrl + Shift + A", "Markerar alla constraints inom den markerade Verleten."),
                ("Ctrl + X, Ctrl + C, Ctrl + V", "Klipper ut eller kopierar de markerade Verletarna, och klistrar in dem."),
            ]),
            ("Menyernas kortkommandon",
            [
                ("Ctrl + N, Ctrl + O, Ctrl + S", "Ny scen, öppna och spara."),
                ("Ctrl + B", "Lägger till en Verlet där du klickar."),
                ("Ctrl + D", "Gör en kopia av de markerade Verletarna."),
                ("Ctrl + Shift + I", "Importerar en sparad scen som en sammansatt Verlet."),
                ("Ctrl + I", "Flyttar Verletarna tills alla constraints är uppfyllda."),
                ("Ctrl + 1, Ctrl + 2", "Visar scenen ovanifrån eller från sidan."),
                ("F5", "Startar testet (Test > Iterate)."),
                ("Insert", "Slår på eller av Step, så att F5 tar ett steg i taget."),
                ("F7", "Stoppar testet och ställer tillbaka scenen (Reset View)."),
                ("F1", "Visar det här fönstret."),
            ]),
        ];

        public ShortcutsDialog()
        {
            Text = "Keys and Mouse";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            Font = SystemFonts.MessageBoxFont ?? Font;

            int Px(int logical) => LogicalToDeviceUnits(logical);
            var bold = new Font(Font, FontStyle.Bold);
            Disposed += (_, _) => bold.Dispose();

            var grid = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Padding = new Padding(Px(16), Px(8), Px(16), Px(12)),
            };
            int row = 0;
            foreach (var (heading, rows) in Sections)
            {
                var title = new Label { Text = heading, Font = bold, AutoSize = true, Margin = new Padding(0, Px(10), 0, Px(4)) };
                grid.Controls.Add(title, 0, row++);
                grid.SetColumnSpan(title, 2);
                foreach (var (keys, text) in rows)
                {
                    grid.Controls.Add(new Label { Text = keys, AutoSize = true, Margin = new Padding(0, Px(1), Px(20), Px(1)) }, 0, row);
                    grid.Controls.Add(new Label { Text = text, AutoSize = true, Margin = new Padding(0, Px(1), 0, Px(1)) }, 1, row++);
                }
            }

            var close = new Button { Text = "Stäng", AutoSize = true, MinimumSize = new Size(Px(80), 0), Anchor = AnchorStyles.Right, Margin = new Padding(0, Px(12), 0, 0) };
            close.Click += (_, _) => Close();
            grid.Controls.Add(close, 1, row);
            Controls.Add(grid);
            CancelButton = close; // Esc stänger

            // Får inte allt plats på höjden rullas innehållet.
            var size = grid.PreferredSize;
            int highest = (Screen.PrimaryScreen?.WorkingArea.Height ?? size.Height) - Px(60);
            if (size.Height > highest)
            {
                AutoScroll = true;
                size = new Size(size.Width + SystemInformation.VerticalScrollBarWidth, highest);
            }
            ClientSize = size;
        }
    }
}

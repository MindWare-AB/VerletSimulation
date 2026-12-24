namespace VerletSimulation;

partial class Form1
{
    /// <summary>
    ///  Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary>
    ///  Clean up any resources being used.
    /// </summary>
    /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    /// <summary>
    ///  Required method for Designer support - do not modify
    ///  the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
        simulationView = new SimulationView();
        menuStrip = new MenuStrip();
        fileMenu = new ToolStripMenuItem();
        newMenuItem = new ToolStripMenuItem();
        openMenuItem = new ToolStripMenuItem();
        saveMenuItem = new ToolStripMenuItem();
        fileSeparator = new ToolStripSeparator();
        exitMenuItem = new ToolStripMenuItem();
        bodyMenu = new ToolStripMenuItem();
        addBodyMenuItem = new ToolStripMenuItem();
        iterateBodyMenuItem = new ToolStripMenuItem();
        simulationMenu = new ToolStripMenuItem();
        bodiesMenuItem = new ToolStripMenuItem();
        ballsMenuItem = new ToolStripMenuItem();
        viewMenu = new ToolStripMenuItem();
        view2DMenuItem = new ToolStripMenuItem();
        view3DMenuItem = new ToolStripMenuItem();
        statusStrip = new StatusStrip();
        menuStrip.SuspendLayout();
        SuspendLayout();
        //
        // menuStrip
        //
        menuStrip.Items.AddRange(new ToolStripItem[] { fileMenu, bodyMenu, simulationMenu, viewMenu });
        menuStrip.Name = "menuStrip";
        //
        // fileMenu
        //
        fileMenu.DropDownItems.AddRange(new ToolStripItem[] { newMenuItem, openMenuItem, saveMenuItem, fileSeparator, exitMenuItem });
        fileMenu.Name = "fileMenu";
        fileMenu.Text = "&File";
        //
        // newMenuItem
        //
        newMenuItem.Name = "newMenuItem";
        newMenuItem.ShortcutKeys = Keys.Control | Keys.N;
        newMenuItem.Text = "&New";
        newMenuItem.Click += NewMenuItem_Click;
        //
        // openMenuItem
        //
        openMenuItem.Name = "openMenuItem";
        openMenuItem.ShortcutKeys = Keys.Control | Keys.O;
        openMenuItem.Text = "&Open…";
        openMenuItem.Click += OpenMenuItem_Click;
        //
        // saveMenuItem
        //
        saveMenuItem.Name = "saveMenuItem";
        saveMenuItem.ShortcutKeys = Keys.Control | Keys.S;
        saveMenuItem.Text = "&Save";
        saveMenuItem.Click += SaveMenuItem_Click;
        //
        // fileSeparator
        //
        fileSeparator.Name = "fileSeparator";
        //
        // exitMenuItem
        //
        exitMenuItem.Name = "exitMenuItem";
        exitMenuItem.Text = "E&xit";
        exitMenuItem.Click += ExitMenuItem_Click;
        //
        // bodyMenu
        //
        bodyMenu.DropDownItems.AddRange(new ToolStripItem[] { addBodyMenuItem, iterateBodyMenuItem });
        bodyMenu.Name = "bodyMenu";
        bodyMenu.Text = "&Body";
        //
        // addBodyMenuItem
        //
        addBodyMenuItem.Name = "addBodyMenuItem";
        addBodyMenuItem.Text = "&Add";
        addBodyMenuItem.Click += AddBodyMenuItem_Click;
        //
        // iterateBodyMenuItem
        //
        iterateBodyMenuItem.Name = "iterateBodyMenuItem";
        iterateBodyMenuItem.ShortcutKeys = Keys.F6;
        iterateBodyMenuItem.Text = "&Iterate";
        iterateBodyMenuItem.Click += IterateBodyMenuItem_Click;
        //
        // simulationMenu
        //
        simulationMenu.DropDownItems.AddRange(new ToolStripItem[] { bodiesMenuItem, ballsMenuItem });
        simulationMenu.Name = "simulationMenu";
        simulationMenu.Text = "&Simulation";
        //
        // bodiesMenuItem
        //
        bodiesMenuItem.Checked = true;
        bodiesMenuItem.Name = "bodiesMenuItem";
        bodiesMenuItem.Text = "&Bodies";
        bodiesMenuItem.Click += BodiesMenuItem_Click;
        //
        // ballsMenuItem
        //
        ballsMenuItem.Name = "ballsMenuItem";
        ballsMenuItem.Text = "Ba&lls";
        ballsMenuItem.Click += BallsMenuItem_Click;
        //
        // viewMenu
        //
        viewMenu.DropDownItems.AddRange(new ToolStripItem[] { view2DMenuItem, view3DMenuItem });
        viewMenu.Name = "viewMenu";
        viewMenu.Text = "&View";
        //
        // view2DMenuItem
        //
        view2DMenuItem.Name = "view2DMenuItem";
        view2DMenuItem.Text = "&2D";
        view2DMenuItem.Click += View2DMenuItem_Click;
        //
        // view3DMenuItem
        //
        view3DMenuItem.Checked = true;
        view3DMenuItem.Name = "view3DMenuItem";
        view3DMenuItem.Text = "&3D";
        view3DMenuItem.Click += View3DMenuItem_Click;
        //
        // simulationView
        //
        simulationView.Dock = DockStyle.Fill;
        simulationView.Name = "simulationView";
        //
        // statusStrip
        //
        statusStrip.Name = "statusStrip";
        //
        // Form1
        //
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1600, 900);
        Controls.Add(simulationView);
        Controls.Add(menuStrip);
        Controls.Add(statusStrip);
        MainMenuStrip = menuStrip;
        Text = "VerletSimulation";
        menuStrip.ResumeLayout(false);
        menuStrip.PerformLayout();
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private SimulationView simulationView;
    private MenuStrip menuStrip;
    private ToolStripMenuItem viewMenu;
    private ToolStripMenuItem view2DMenuItem;
    private ToolStripMenuItem view3DMenuItem;
    private StatusStrip statusStrip;
    private ToolStripMenuItem fileMenu;
    private ToolStripMenuItem newMenuItem;
    private ToolStripMenuItem openMenuItem;
    private ToolStripMenuItem saveMenuItem;
    private ToolStripSeparator fileSeparator;
    private ToolStripMenuItem exitMenuItem;
    private ToolStripMenuItem bodyMenu;
    private ToolStripMenuItem addBodyMenuItem;
    private ToolStripMenuItem iterateBodyMenuItem;
    private ToolStripMenuItem simulationMenu;
    private ToolStripMenuItem bodiesMenuItem;
    private ToolStripMenuItem ballsMenuItem;
}

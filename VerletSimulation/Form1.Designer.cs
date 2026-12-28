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
        // simulationView
        // 
        simulationView.BackColor = Color.FromArgb(140, 140, 140);
        simulationView.Dock = DockStyle.Fill;
        simulationView.Location = new Point(0, 69);
        simulationView.Margin = new Padding(9, 10, 9, 10);
        simulationView.Name = "simulationView";
        simulationView.Size = new Size(3844, 2006);
        simulationView.TabIndex = 0;
        // 
        // menuStrip
        // 
        menuStrip.ImageScalingSize = new Size(48, 48);
        menuStrip.Items.AddRange(new ToolStripItem[] { fileMenu, bodyMenu, simulationMenu, viewMenu });
        menuStrip.Location = new Point(0, 0);
        menuStrip.Name = "menuStrip";
        menuStrip.Padding = new Padding(17, 6, 0, 6);
        menuStrip.Size = new Size(3844, 69);
        menuStrip.TabIndex = 1;
        // 
        // fileMenu
        // 
        fileMenu.DropDownItems.AddRange(new ToolStripItem[] { newMenuItem, openMenuItem, saveMenuItem, fileSeparator, exitMenuItem });
        fileMenu.Name = "fileMenu";
        fileMenu.Size = new Size(103, 57);
        fileMenu.Text = "&File";
        // 
        // newMenuItem
        // 
        newMenuItem.Name = "newMenuItem";
        newMenuItem.ShortcutKeys = Keys.Control | Keys.N;
        newMenuItem.Size = new Size(459, 66);
        newMenuItem.Text = "&New";
        newMenuItem.Click += NewMenuItem_Click;
        // 
        // openMenuItem
        // 
        openMenuItem.Name = "openMenuItem";
        openMenuItem.ShortcutKeys = Keys.Control | Keys.O;
        openMenuItem.Size = new Size(459, 66);
        openMenuItem.Text = "&Open…";
        openMenuItem.Click += OpenMenuItem_Click;
        // 
        // saveMenuItem
        // 
        saveMenuItem.Name = "saveMenuItem";
        saveMenuItem.ShortcutKeys = Keys.Control | Keys.S;
        saveMenuItem.Size = new Size(459, 66);
        saveMenuItem.Text = "&Save";
        saveMenuItem.Click += SaveMenuItem_Click;
        // 
        // fileSeparator
        // 
        fileSeparator.Name = "fileSeparator";
        fileSeparator.Size = new Size(456, 6);
        // 
        // exitMenuItem
        // 
        exitMenuItem.Name = "exitMenuItem";
        exitMenuItem.Size = new Size(459, 66);
        exitMenuItem.Text = "E&xit";
        exitMenuItem.Click += ExitMenuItem_Click;
        // 
        // bodyMenu
        // 
        bodyMenu.DropDownItems.AddRange(new ToolStripItem[] { addBodyMenuItem, iterateBodyMenuItem });
        bodyMenu.Name = "bodyMenu";
        bodyMenu.Size = new Size(128, 57);
        bodyMenu.Text = "&Body";
        // 
        // addBodyMenuItem
        // 
        addBodyMenuItem.Name = "addBodyMenuItem";
        addBodyMenuItem.Size = new Size(378, 66);
        addBodyMenuItem.Text = "&Add";
        addBodyMenuItem.Click += AddBodyMenuItem_Click;
        // 
        // iterateBodyMenuItem
        // 
        iterateBodyMenuItem.Name = "iterateBodyMenuItem";
        iterateBodyMenuItem.ShortcutKeys = Keys.F6;
        iterateBodyMenuItem.Size = new Size(378, 66);
        iterateBodyMenuItem.Text = "&Iterate";
        iterateBodyMenuItem.Click += IterateBodyMenuItem_Click;
        // 
        // simulationMenu
        // 
        simulationMenu.DropDownItems.AddRange(new ToolStripItem[] { bodiesMenuItem, ballsMenuItem });
        simulationMenu.Name = "simulationMenu";
        simulationMenu.Size = new Size(216, 57);
        simulationMenu.Text = "&Simulation";
        // 
        // bodiesMenuItem
        // 
        bodiesMenuItem.Checked = true;
        bodiesMenuItem.CheckState = CheckState.Checked;
        bodiesMenuItem.Name = "bodiesMenuItem";
        bodiesMenuItem.Size = new Size(538, 66);
        bodiesMenuItem.Text = "&Bodies";
        bodiesMenuItem.Click += BodiesMenuItem_Click;
        // 
        // ballsMenuItem
        // 
        ballsMenuItem.Name = "ballsMenuItem";
        ballsMenuItem.Size = new Size(538, 66);
        ballsMenuItem.Text = "Ba&lls";
        ballsMenuItem.Click += BallsMenuItem_Click;
        // 
        // viewMenu
        // 
        viewMenu.DropDownItems.AddRange(new ToolStripItem[] { view2DMenuItem, view3DMenuItem });
        viewMenu.Name = "viewMenu";
        viewMenu.Size = new Size(124, 57);
        viewMenu.Text = "&View";
        // 
        // view2DMenuItem
        // 
        view2DMenuItem.Name = "view2DMenuItem";
        view2DMenuItem.Size = new Size(262, 66);
        view2DMenuItem.Text = "&2D";
        view2DMenuItem.Click += View2DMenuItem_Click;
        // 
        // view3DMenuItem
        // 
        view3DMenuItem.Checked = true;
        view3DMenuItem.CheckState = CheckState.Checked;
        view3DMenuItem.Name = "view3DMenuItem";
        view3DMenuItem.Size = new Size(262, 66);
        view3DMenuItem.Text = "&3D";
        view3DMenuItem.Click += View3DMenuItem_Click;
        // 
        // statusStrip
        // 
        statusStrip.ImageScalingSize = new Size(48, 48);
        statusStrip.Location = new Point(0, 2075);
        statusStrip.Name = "statusStrip";
        statusStrip.Padding = new Padding(3, 0, 40, 0);
        statusStrip.Size = new Size(3844, 22);
        statusStrip.TabIndex = 2;
        // 
        // Form1
        // 
        AutoScaleDimensions = new SizeF(20F, 48F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(3844, 2097);
        Controls.Add(simulationView);
        Controls.Add(menuStrip);
        Controls.Add(statusStrip);
        MainMenuStrip = menuStrip;
        Margin = new Padding(9, 10, 9, 10);
        Name = "Form1";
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

namespace VerletMotion;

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
        ballMenu = new ToolStripMenuItem();
        addBallMenuItem = new ToolStripMenuItem();
        iterateBallMenuItem = new ToolStripMenuItem();
        stopBallMenuItem = new ToolStripMenuItem();
        statusStrip = new StatusStrip();
        collisionStatusLabel = new ToolStripStatusLabel();
        menuStrip.SuspendLayout();
        statusStrip.SuspendLayout();
        SuspendLayout();
        //
        // menuStrip
        //
        menuStrip.Items.AddRange(new ToolStripItem[] { fileMenu, ballMenu });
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
        // ballMenu
        //
        ballMenu.DropDownItems.AddRange(new ToolStripItem[] { addBallMenuItem, iterateBallMenuItem, stopBallMenuItem });
        ballMenu.Name = "ballMenu";
        ballMenu.Text = "&Ball";
        //
        // addBallMenuItem
        //
        addBallMenuItem.Name = "addBallMenuItem";
        addBallMenuItem.Text = "&Add";
        addBallMenuItem.Click += AddBallMenuItem_Click;
        //
        // iterateBallMenuItem
        //
        iterateBallMenuItem.Name = "iterateBallMenuItem";
        iterateBallMenuItem.ShortcutKeys = Keys.F6;
        iterateBallMenuItem.Text = "&Iterate";
        iterateBallMenuItem.Click += IterateBallMenuItem_Click;
        //
        // stopBallMenuItem
        //
        stopBallMenuItem.Name = "stopBallMenuItem";
        stopBallMenuItem.ShortcutKeys = Keys.F7;
        stopBallMenuItem.Text = "&Stop";
        stopBallMenuItem.Click += StopBallMenuItem_Click;
        //
        // statusStrip
        //
        statusStrip.Items.AddRange(new ToolStripItem[] { collisionStatusLabel });
        statusStrip.Name = "statusStrip";
        //
        // collisionStatusLabel
        //
        collisionStatusLabel.Name = "collisionStatusLabel";
        collisionStatusLabel.Text = "Inre kollisioner: -";
        //
        // simulationView
        //
        simulationView.Dock = DockStyle.Fill;
        simulationView.Name = "simulationView";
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
        Text = "VerletMotion";
        menuStrip.ResumeLayout(false);
        menuStrip.PerformLayout();
        statusStrip.ResumeLayout(false);
        statusStrip.PerformLayout();
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private SimulationView simulationView;
    private MenuStrip menuStrip;
    private ToolStripMenuItem fileMenu;
    private ToolStripMenuItem newMenuItem;
    private ToolStripMenuItem openMenuItem;
    private ToolStripMenuItem saveMenuItem;
    private ToolStripSeparator fileSeparator;
    private ToolStripMenuItem exitMenuItem;
    private ToolStripMenuItem ballMenu;
    private ToolStripMenuItem addBallMenuItem;
    private ToolStripMenuItem iterateBallMenuItem;
    private ToolStripMenuItem stopBallMenuItem;
    private StatusStrip statusStrip;
    private ToolStripStatusLabel collisionStatusLabel;
}

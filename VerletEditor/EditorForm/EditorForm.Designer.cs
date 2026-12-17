namespace VerletEditor
{
    partial class EditorForm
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
            menuStrip = new MenuStrip();
            fileMenu = new ToolStripMenuItem();
            newMenuItem = new ToolStripMenuItem();
            newInnerMenuItem = new ToolStripMenuItem();
            newOuterMenuItem = new ToolStripMenuItem();
            openMenuItem = new ToolStripMenuItem();
            saveMenuItem = new ToolStripMenuItem();
            saveAsMenuItem = new ToolStripMenuItem();
            importMotionMenuItem = new ToolStripMenuItem();
            fileSeparator = new ToolStripSeparator();
            exitMenuItem = new ToolStripMenuItem();
            verletMenu = new ToolStripMenuItem();
            addVerletMenuItem = new ToolStripMenuItem();
            removeVerletMenuItem = new ToolStripMenuItem();
            duplicateVerletMenuItem = new ToolStripMenuItem();
            selectAllVerletsMenuItem = new ToolStripMenuItem();
            importVerletsMenuItem = new ToolStripMenuItem();
            deselectAllVerletsMenuItem = new ToolStripMenuItem();
            deselectAllConstraintsMenuItem = new ToolStripMenuItem();
            selectAllConstraintsMenuItem = new ToolStripMenuItem();
            iterateConstraintsMenuItem = new ToolStripMenuItem();
            iterateSettingsMenuItem = new ToolStripMenuItem();
            constraintMenu = new ToolStripMenuItem();
            addConstraintMenuItem = new ToolStripMenuItem();
            addDistanceMenuItem = new ToolStripMenuItem();
            addInsideMenuItem = new ToolStripMenuItem();
            addOutsideMenuItem = new ToolStripMenuItem();
            addAngleMenuItem = new ToolStripMenuItem();
            removeConstraintMenuItem = new ToolStripMenuItem();
            statusStrip = new StatusStrip();
            statusLabel = new ToolStripStatusLabel();
            zoomLabel = new ToolStripStatusLabel();
            zoomTrackBar = new TrackBar();
            zoomHost = new ToolStripControlHost(zoomTrackBar);
            viewMenu = new ToolStripMenuItem();
            testMenu = new ToolStripMenuItem();
            testRestPoseMenuItem = new ToolStripMenuItem();
            testLockRootMenuItem = new ToolStripMenuItem();
            testMotionStrengthMenuItem = new ToolStripMenuItem();
            testStepMenuItem = new ToolStripMenuItem();
            testSeparator = new ToolStripSeparator();
            testIterateMenuItem = new ToolStripMenuItem();
            testResetViewMenuItem = new ToolStripMenuItem();
            topViewMenuItem = new ToolStripMenuItem();
            sideViewMenuItem = new ToolStripMenuItem();
            viewSeparator = new ToolStripSeparator();
            showDistanceMenuItem = new ToolStripMenuItem();
            showInsideMenuItem = new ToolStripMenuItem();
            showOutsideMenuItem = new ToolStripMenuItem();
            showAngleMenuItem = new ToolStripMenuItem();
            viewPanel = new Panel();
            hScrollBar = new HScrollBar();
            vScrollBar = new VScrollBar();
            sceneView = new SceneView();
            propertyGrid = new PropertyGrid();
            menuStrip.SuspendLayout();
            statusStrip.SuspendLayout();
            viewPanel.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)zoomTrackBar).BeginInit();
            SuspendLayout();
            //
            // menuStrip
            //
            menuStrip.Items.AddRange(new ToolStripItem[] { fileMenu, verletMenu, constraintMenu, viewMenu, testMenu });
            menuStrip.Location = new Point(0, 0);
            menuStrip.Name = "menuStrip";
            menuStrip.Size = new Size(1100, 24);
            menuStrip.TabIndex = 0;
            //
            // fileMenu
            //
            fileMenu.DropDownItems.AddRange(new ToolStripItem[] { newMenuItem, openMenuItem, saveMenuItem, saveAsMenuItem, importMotionMenuItem, fileSeparator, exitMenuItem });
            fileMenu.Name = "fileMenu";
            fileMenu.Text = "&File";
            //
            // newMenuItem
            //
            newMenuItem.DropDownItems.AddRange(new ToolStripItem[] { newInnerMenuItem, newOuterMenuItem });
            newMenuItem.Name = "newMenuItem";
            newMenuItem.Text = "&New Body";
            //
            // newInnerMenuItem
            //
            newInnerMenuItem.Name = "newInnerMenuItem";
            newInnerMenuItem.ShortcutKeys = Keys.Control | Keys.N;
            newInnerMenuItem.Text = "&Inner";
            //
            // newOuterMenuItem
            //
            newOuterMenuItem.Name = "newOuterMenuItem";
            newOuterMenuItem.Text = "&Outer";
            //
            // openMenuItem
            //
            openMenuItem.Name = "openMenuItem";
            openMenuItem.ShortcutKeys = Keys.Control | Keys.O;
            openMenuItem.Text = "&Open Body…";
            //
            // saveMenuItem
            //
            saveMenuItem.Name = "saveMenuItem";
            saveMenuItem.ShortcutKeys = Keys.Control | Keys.S;
            saveMenuItem.Text = "&Save Body";
            //
            // saveAsMenuItem
            //
            saveAsMenuItem.Name = "saveAsMenuItem";
            saveAsMenuItem.ShortcutKeys = Keys.Control | Keys.Shift | Keys.S;
            saveAsMenuItem.Text = "Save &As…";
            //
            // importMotionMenuItem
            //
            importMotionMenuItem.Name = "importMotionMenuItem";
            importMotionMenuItem.ShortcutKeys = Keys.F5;
            importMotionMenuItem.Text = "Import &Motion…";
            //
            // fileSeparator
            //
            fileSeparator.Name = "fileSeparator";
            //
            // exitMenuItem
            //
            exitMenuItem.Name = "exitMenuItem";
            exitMenuItem.Text = "E&xit";
            //
            // verletMenu
            //
            verletMenu.DropDownItems.AddRange(new ToolStripItem[] { addVerletMenuItem, removeVerletMenuItem, duplicateVerletMenuItem, selectAllVerletsMenuItem, deselectAllVerletsMenuItem, importVerletsMenuItem });
            verletMenu.Name = "verletMenu";
            verletMenu.Text = "&Verlet";
            //
            // addVerletMenuItem
            //
            addVerletMenuItem.Name = "addVerletMenuItem";
            addVerletMenuItem.ShortcutKeys = Keys.Control | Keys.B;
            addVerletMenuItem.Text = "&Add";
            //
            // removeVerletMenuItem
            //
            removeVerletMenuItem.Name = "removeVerletMenuItem";
            removeVerletMenuItem.Text = "&Remove";
            //
            // duplicateVerletMenuItem
            //
            duplicateVerletMenuItem.Name = "duplicateVerletMenuItem";
            duplicateVerletMenuItem.ShortcutKeys = Keys.Control | Keys.D;
            duplicateVerletMenuItem.Text = "&Duplicate";
            //
            // selectAllVerletsMenuItem
            //
            selectAllVerletsMenuItem.Name = "selectAllVerletsMenuItem";
            selectAllVerletsMenuItem.ShortcutKeyDisplayString = "Ctrl+A";
            selectAllVerletsMenuItem.Text = "Select A&ll";
            //
            // deselectAllVerletsMenuItem
            //
            deselectAllVerletsMenuItem.Name = "deselectAllVerletsMenuItem";
            deselectAllVerletsMenuItem.Text = "Dese&lect All";
            //
            // importVerletsMenuItem
            //
            importVerletsMenuItem.Name = "importVerletsMenuItem";
            importVerletsMenuItem.ShortcutKeys = Keys.Control | Keys.Shift | Keys.I;
            importVerletsMenuItem.Text = "&Import...";
            //
            // constraintMenu
            //
            constraintMenu.DropDownItems.AddRange(new ToolStripItem[] { addConstraintMenuItem, removeConstraintMenuItem, selectAllConstraintsMenuItem, deselectAllConstraintsMenuItem, iterateConstraintsMenuItem, iterateSettingsMenuItem });
            constraintMenu.Name = "constraintMenu";
            constraintMenu.Text = "&Constraint";
            //
            // addConstraintMenuItem
            //
            addConstraintMenuItem.DropDownItems.AddRange(new ToolStripItem[] { addDistanceMenuItem, addInsideMenuItem, addOutsideMenuItem, addAngleMenuItem });
            addConstraintMenuItem.Name = "addConstraintMenuItem";
            addConstraintMenuItem.Text = "&Add";
            //
            // addDistanceMenuItem
            //
            addDistanceMenuItem.Name = "addDistanceMenuItem";
            addDistanceMenuItem.Text = "Fixed &Distance";
            //
            // addInsideMenuItem
            //
            addInsideMenuItem.Name = "addInsideMenuItem";
            addInsideMenuItem.Text = "&Inside";
            //
            // addOutsideMenuItem
            //
            addOutsideMenuItem.Name = "addOutsideMenuItem";
            addOutsideMenuItem.Text = "&Outside";
            //
            // addAngleMenuItem
            //
            addAngleMenuItem.Name = "addAngleMenuItem";
            addAngleMenuItem.Text = "&Angle";
            //
            // removeConstraintMenuItem
            //
            removeConstraintMenuItem.Name = "removeConstraintMenuItem";
            removeConstraintMenuItem.Text = "&Remove";
            //
            // selectAllConstraintsMenuItem
            //
            selectAllConstraintsMenuItem.Name = "selectAllConstraintsMenuItem";
            selectAllConstraintsMenuItem.ShortcutKeyDisplayString = "Ctrl+Shift+A";
            selectAllConstraintsMenuItem.Text = "Select A&ll";
            //
            // deselectAllConstraintsMenuItem
            //
            deselectAllConstraintsMenuItem.Name = "deselectAllConstraintsMenuItem";
            deselectAllConstraintsMenuItem.Text = "Dese&lect All";
            //
            // iterateConstraintsMenuItem
            //
            iterateConstraintsMenuItem.Name = "iterateConstraintsMenuItem";
            iterateConstraintsMenuItem.ShortcutKeys = Keys.Control | Keys.I;
            iterateConstraintsMenuItem.Text = "&Iterate";
            //
            // iterateSettingsMenuItem
            //
            iterateSettingsMenuItem.Name = "iterateSettingsMenuItem";
            iterateSettingsMenuItem.Text = "Iterate &Settings…";
            //
            // statusStrip
            //
            statusStrip.Items.AddRange(new ToolStripItem[] { statusLabel, zoomLabel, zoomHost });
            statusStrip.Location = new Point(0, 728);
            statusStrip.Name = "statusStrip";
            statusStrip.Size = new Size(1100, 22);
            statusStrip.TabIndex = 3;
            //
            // statusLabel
            //
            statusLabel.Name = "statusLabel";
            statusLabel.Spring = true;
            statusLabel.Text = "";
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            //
            //
            // zoomLabel
            //
            zoomLabel.Name = "zoomLabel";
            zoomLabel.Text = "Zoom 100 %";
            //
            // zoomTrackBar
            //
            zoomTrackBar.AutoSize = false;
            zoomTrackBar.Name = "zoomTrackBar";
            zoomTrackBar.Size = new Size(160, 22);
            zoomTrackBar.TickStyle = TickStyle.None;
            //
            // zoomHost
            //
            zoomHost.AutoSize = false;
            zoomHost.Name = "zoomHost";
            zoomHost.Size = new Size(160, 22);
            zoomHost.ToolTipText = "Zoom: förstorar och förminskar vyn";
            //
            // viewMenu
            //
            viewMenu.DropDownItems.AddRange(new ToolStripItem[] { topViewMenuItem, sideViewMenuItem, viewSeparator, showDistanceMenuItem, showInsideMenuItem, showOutsideMenuItem, showAngleMenuItem });
            viewMenu.Name = "viewMenu";
            viewMenu.Text = "Vie&w";
            //
            // testMenu
            //
            testMenu.DropDownItems.AddRange(new ToolStripItem[] { testRestPoseMenuItem, testLockRootMenuItem, testMotionStrengthMenuItem, testSeparator, testIterateMenuItem, testStepMenuItem, testResetViewMenuItem });
            testMenu.Name = "testMenu";
            testMenu.Text = "&Test";
            //
            // testRestPoseMenuItem
            //
            testRestPoseMenuItem.Name = "testRestPoseMenuItem";
            testRestPoseMenuItem.Text = "&Rest Pose…";
            //
            // testLockRootMenuItem
            //
            testLockRootMenuItem.CheckOnClick = true;
            testLockRootMenuItem.Name = "testLockRootMenuItem";
            testLockRootMenuItem.ShortcutKeys = Keys.F8;
            testLockRootMenuItem.Text = "&Lock Root";
            testLockRootMenuItem.ToolTipText = "Nya testfönster låser rot-Verleten på sin startposition, så att den inte faller";
            //
            // testMotionStrengthMenuItem
            //
            testMotionStrengthMenuItem.Name = "testMotionStrengthMenuItem";
            testMotionStrengthMenuItem.Text = "Motion &Strength…";
            testMotionStrengthMenuItem.ToolTipText = "Hur hårt lederna dras mot sin plats i rörelsens aktuella bildruta";
            //
            // testStepMenuItem
            //
            testStepMenuItem.CheckOnClick = true;
            testStepMenuItem.Name = "testStepMenuItem";
            testStepMenuItem.ShortcutKeys = Keys.F9;
            testStepMenuItem.Text = "S&tep";
            testStepMenuItem.ToolTipText = "Pausar testfönstren; Next stegar fram en bildruta i rörelsefilen";
            //
            // testSeparator
            //
            testSeparator.Name = "testSeparator";
            //
            // testIterateMenuItem
            //
            testIterateMenuItem.Name = "testIterateMenuItem";
            testIterateMenuItem.ShortcutKeys = Keys.F6;
            testIterateMenuItem.Text = "&Iterate Body";
            //
            // testResetViewMenuItem
            //
            testResetViewMenuItem.Name = "testResetViewMenuItem";
            testResetViewMenuItem.ShortcutKeys = Keys.F7;
            testResetViewMenuItem.Text = "Reset &View";
            //
            // topViewMenuItem
            //
            topViewMenuItem.Name = "topViewMenuItem";
            topViewMenuItem.ShortcutKeys = Keys.Control | Keys.D1;
            topViewMenuItem.Text = "From &Top (x–z)";
            //
            // sideViewMenuItem
            //
            sideViewMenuItem.Checked = true;
            sideViewMenuItem.CheckState = CheckState.Checked;
            sideViewMenuItem.Name = "sideViewMenuItem";
            sideViewMenuItem.ShortcutKeys = Keys.Control | Keys.D2;
            sideViewMenuItem.Text = "From &Side (x–y)";
            //
            // viewSeparator
            //
            viewSeparator.Name = "viewSeparator";
            //
            // showDistanceMenuItem
            //
            showDistanceMenuItem.Checked = true;
            showDistanceMenuItem.CheckOnClick = true;
            showDistanceMenuItem.CheckState = CheckState.Checked;
            showDistanceMenuItem.Name = "showDistanceMenuItem";
            showDistanceMenuItem.Text = "Show Fixed &Distance";
            //
            // showInsideMenuItem
            //
            showInsideMenuItem.Checked = true;
            showInsideMenuItem.CheckOnClick = true;
            showInsideMenuItem.CheckState = CheckState.Checked;
            showInsideMenuItem.Name = "showInsideMenuItem";
            showInsideMenuItem.Text = "Show &Inside";
            //
            // showOutsideMenuItem
            //
            showOutsideMenuItem.Checked = true;
            showOutsideMenuItem.CheckOnClick = true;
            showOutsideMenuItem.CheckState = CheckState.Checked;
            showOutsideMenuItem.Name = "showOutsideMenuItem";
            showOutsideMenuItem.Text = "Show &Outside";
            //
            // showAngleMenuItem
            //
            showAngleMenuItem.Checked = true;
            showAngleMenuItem.CheckOnClick = true;
            showAngleMenuItem.CheckState = CheckState.Checked;
            showAngleMenuItem.Name = "showAngleMenuItem";
            showAngleMenuItem.Text = "Show &Angle";
            //
            // viewPanel
            //
            viewPanel.Controls.Add(sceneView);
            viewPanel.Controls.Add(vScrollBar);
            viewPanel.Controls.Add(hScrollBar);
            viewPanel.Dock = DockStyle.Fill;
            viewPanel.Location = new Point(0, 24);
            viewPanel.Name = "viewPanel";
            viewPanel.Size = new Size(1100, 704);
            viewPanel.TabIndex = 1;
            //
            // hScrollBar
            //
            hScrollBar.Dock = DockStyle.Bottom;
            hScrollBar.Name = "hScrollBar";
            hScrollBar.TabIndex = 1;
            //
            // vScrollBar
            //
            vScrollBar.Dock = DockStyle.Right;
            vScrollBar.Name = "vScrollBar";
            vScrollBar.TabIndex = 2;
            //
            // sceneView
            //
            sceneView.BackColor = Color.FromArgb(20, 20, 28);
            sceneView.Dock = DockStyle.Fill;
            sceneView.Name = "sceneView";
            sceneView.TabIndex = 0;
            //
            // propertyGrid
            //
            propertyGrid.Dock = DockStyle.Right;
            propertyGrid.Location = new Point(1100, 24);
            propertyGrid.Name = "propertyGrid";
            propertyGrid.PropertySort = PropertySort.Categorized;
            propertyGrid.Size = new Size(300, 704);
            propertyGrid.TabIndex = 4;
            propertyGrid.ToolbarVisible = false;
            //
            // EditorForm
            //
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1400, 750);
            Controls.Add(viewPanel);
            Controls.Add(propertyGrid);
            Controls.Add(statusStrip);
            Controls.Add(menuStrip);
            MainMenuStrip = menuStrip;
            Name = "EditorForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "VerletEditor";
            WindowState = FormWindowState.Maximized;
            menuStrip.ResumeLayout(false);
            menuStrip.PerformLayout();
            statusStrip.ResumeLayout(false);
            statusStrip.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)zoomTrackBar).EndInit();
            viewPanel.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private MenuStrip menuStrip;
        private ToolStripMenuItem fileMenu;
        private ToolStripMenuItem newMenuItem;
        private ToolStripMenuItem newInnerMenuItem;
        private ToolStripMenuItem newOuterMenuItem;
        private ToolStripMenuItem openMenuItem;
        private ToolStripMenuItem saveMenuItem;
        private ToolStripMenuItem saveAsMenuItem;
        private ToolStripMenuItem importMotionMenuItem;
        private ToolStripSeparator fileSeparator;
        private ToolStripMenuItem exitMenuItem;
        private ToolStripMenuItem verletMenu;
        private ToolStripMenuItem addVerletMenuItem;
        private ToolStripMenuItem removeVerletMenuItem;
        private ToolStripMenuItem duplicateVerletMenuItem;
        private ToolStripMenuItem selectAllVerletsMenuItem;
        private ToolStripMenuItem importVerletsMenuItem;
        private ToolStripMenuItem deselectAllVerletsMenuItem;
        private ToolStripMenuItem deselectAllConstraintsMenuItem;
        private ToolStripMenuItem selectAllConstraintsMenuItem;
        private ToolStripMenuItem iterateConstraintsMenuItem;
        private ToolStripMenuItem iterateSettingsMenuItem;
        private ToolStripMenuItem constraintMenu;
        private ToolStripMenuItem addConstraintMenuItem;
        private ToolStripMenuItem addDistanceMenuItem;
        private ToolStripMenuItem addInsideMenuItem;
        private ToolStripMenuItem addOutsideMenuItem;
        private ToolStripMenuItem addAngleMenuItem;
        private ToolStripMenuItem removeConstraintMenuItem;
        private StatusStrip statusStrip;
        private ToolStripStatusLabel statusLabel;
        private ToolStripStatusLabel zoomLabel;
        private TrackBar zoomTrackBar;
        private ToolStripControlHost zoomHost;
        private ToolStripMenuItem viewMenu;
        private ToolStripMenuItem testMenu;
        private ToolStripMenuItem testRestPoseMenuItem;
        private ToolStripMenuItem testLockRootMenuItem;
        private ToolStripMenuItem testMotionStrengthMenuItem;
        private ToolStripMenuItem testStepMenuItem;
        private ToolStripSeparator testSeparator;
        private ToolStripMenuItem testIterateMenuItem;
        private ToolStripMenuItem testResetViewMenuItem;
        private ToolStripMenuItem topViewMenuItem;
        private ToolStripMenuItem sideViewMenuItem;
        private ToolStripSeparator viewSeparator;
        private ToolStripMenuItem showDistanceMenuItem;
        private ToolStripMenuItem showInsideMenuItem;
        private ToolStripMenuItem showOutsideMenuItem;
        private ToolStripMenuItem showAngleMenuItem;
        private Panel viewPanel;
        private HScrollBar hScrollBar;
        private VScrollBar vScrollBar;
        private SceneView sceneView;
        private PropertyGrid propertyGrid;
    }
}

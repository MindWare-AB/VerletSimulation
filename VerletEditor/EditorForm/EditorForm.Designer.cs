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
            openMenuItem = new ToolStripMenuItem();
            reopenMenuItem = new ToolStripMenuItem();
            saveMenuItem = new ToolStripMenuItem();
            saveAsMenuItem = new ToolStripMenuItem();
            importMotionMenuItem = new ToolStripMenuItem();
            retargetingMenuItem = new ToolStripMenuItem();
            fileSeparator = new ToolStripSeparator();
            importSeparator = new ToolStripSeparator();
            restPoseMenuItem = new ToolStripMenuItem();
            exitMenuItem = new ToolStripMenuItem();
            verletMenu = new ToolStripMenuItem();
            addVerletMenuItem = new ToolStripMenuItem();
            addFromFileMenuItem = new ToolStripMenuItem();
            removeVerletMenuItem = new ToolStripMenuItem();
            duplicateVerletMenuItem = new ToolStripMenuItem();
            resizeVerletMenuItem = new ToolStripMenuItem();
            verletCutSeparator = new ToolStripSeparator();
            verletSelectSeparator = new ToolStripSeparator();
            cutVerletMenuItem = new ToolStripMenuItem();
            copyVerletMenuItem = new ToolStripMenuItem();
            pasteVerletMenuItem = new ToolStripMenuItem();
            selectAllVerletsMenuItem = new ToolStripMenuItem();
            renumberVerletsMenuItem = new ToolStripMenuItem();
            importVerletsMenuItem = new ToolStripMenuItem();
            verletImportSeparator = new ToolStripSeparator();
            constraintIterateSeparator = new ToolStripSeparator();
            deselectAllVerletsMenuItem = new ToolStripMenuItem();
            deselectAllConstraintsMenuItem = new ToolStripMenuItem();
            selectAllSeparator = new ToolStripSeparator();
            selectAllConstraintsMenuItem = new ToolStripMenuItem();
            selectConstraintsMenuItem = new ToolStripMenuItem();
            selectDistanceMenuItem = new ToolStripMenuItem();
            selectInsideMenuItem = new ToolStripMenuItem();
            selectOutsideMenuItem = new ToolStripMenuItem();
            selectAngleMenuItem = new ToolStripMenuItem();
            selectMotionMenuItem = new ToolStripMenuItem();
            iterateConstraintsMenuItem = new ToolStripMenuItem();
            iterateSettingsMenuItem = new ToolStripMenuItem();
            renumberConstraintsMenuItem = new ToolStripMenuItem();
            constraintMenu = new ToolStripMenuItem();
            surfaceMenu = new ToolStripMenuItem();
            volumeMenu = new ToolStripMenuItem();
            addSurfaceConstraintMenuItem = new ToolStripMenuItem();
            addVolumeInsideMenuItem = new ToolStripMenuItem();
            addVolumeOutsideMenuItem = new ToolStripMenuItem();
            selectSurfaceConstraintMenuItem = new ToolStripMenuItem();
            selectVolumeInsideMenuItem = new ToolStripMenuItem();
            selectVolumeOutsideMenuItem = new ToolStripMenuItem();
            showSurfaceMenuItem = new ToolStripMenuItem();
            showVolumeInsideMenuItem = new ToolStripMenuItem();
            showVolumeOutsideMenuItem = new ToolStripMenuItem();
            addSurfaceMenuItem = new ToolStripMenuItem();
            addVolumeMenuItem = new ToolStripMenuItem();
            removeSurfaceMenuItem = new ToolStripMenuItem();
            removeVolumeMenuItem = new ToolStripMenuItem();
            selectAllSurfacesMenuItem = new ToolStripMenuItem();
            selectAllVolumesMenuItem = new ToolStripMenuItem();
            deselectAllSurfacesMenuItem = new ToolStripMenuItem();
            deselectAllVolumesMenuItem = new ToolStripMenuItem();
            addConstraintMenuItem = new ToolStripMenuItem();
            addDistanceMenuItem = new ToolStripMenuItem();
            addInsideMenuItem = new ToolStripMenuItem();
            addOutsideMenuItem = new ToolStripMenuItem();
            addAngleMenuItem = new ToolStripMenuItem();
            removeConstraintMenuItem = new ToolStripMenuItem();
            statusStrip = new StatusStrip();
            viewMenu = new ToolStripMenuItem();
            testMenu = new ToolStripMenuItem();
            testStepMenuItem = new ToolStripMenuItem();
            helpMenu = new ToolStripMenuItem();
            shortcutsMenuItem = new ToolStripMenuItem();
            testIterateMenuItem = new ToolStripMenuItem();
            testResetViewMenuItem = new ToolStripMenuItem();
            undoViewMenuItem = new ToolStripMenuItem();
            originViewMenuItem = new ToolStripMenuItem();
            centerViewMenuItem = new ToolStripMenuItem();
            resetViewMenuItem = new ToolStripMenuItem();
            centerSeparator = new ToolStripSeparator();
            topViewMenuItem = new ToolStripMenuItem();
            sideViewMenuItem = new ToolStripMenuItem();
            undoViewSeparator = new ToolStripSeparator();
            viewSeparator = new ToolStripSeparator();
            show3DMenuItem = new ToolStripMenuItem();
            showGrid2DMenuItem = new ToolStripMenuItem();
            showGridMenuItem = new ToolStripMenuItem();
            showDistanceMenuItem = new ToolStripMenuItem();
            showInsideMenuItem = new ToolStripMenuItem();
            showOutsideMenuItem = new ToolStripMenuItem();
            showAngleMenuItem = new ToolStripMenuItem();
            showDirectionMenuItem = new ToolStripMenuItem();
            mainSplit = new LiveSplitContainer();
            viewPanel = new Panel();
            hScrollBar = new HScrollBar();
            vScrollBar = new VScrollBar();
            sceneView = new SceneView();
            propertyGrid = new PropertyGrid();
            propertyHeading = new Label();
            rightSplit = new SplitContainer();
            verletTree = new TreeView();
            menuStrip.SuspendLayout();
            statusStrip.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)mainSplit).BeginInit();
            mainSplit.Panel1.SuspendLayout();
            mainSplit.Panel2.SuspendLayout();
            mainSplit.SuspendLayout();
            viewPanel.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)rightSplit).BeginInit();
            rightSplit.Panel1.SuspendLayout();
            rightSplit.Panel2.SuspendLayout();
            rightSplit.SuspendLayout();
            SuspendLayout();
            //
            // menuStrip
            //
            menuStrip.Items.AddRange(new ToolStripItem[] { fileMenu, verletMenu, surfaceMenu, volumeMenu, constraintMenu, viewMenu, testMenu, helpMenu });
            menuStrip.Location = new Point(0, 0);
            menuStrip.Name = "menuStrip";
            menuStrip.Size = new Size(1100, 24);
            menuStrip.TabIndex = 0;
            //
            // fileMenu
            //
            fileMenu.DropDownItems.AddRange(new ToolStripItem[] { newMenuItem, openMenuItem, reopenMenuItem, saveMenuItem, saveAsMenuItem, importSeparator, restPoseMenuItem, importMotionMenuItem, retargetingMenuItem, fileSeparator, exitMenuItem });
            fileMenu.Name = "fileMenu";
            fileMenu.Text = "&File";
            //
            // newMenuItem
            //
            newMenuItem.Name = "newMenuItem";
            newMenuItem.ShortcutKeys = Keys.Control | Keys.N;
            newMenuItem.Text = "&New";
            //
            // openMenuItem
            //
            openMenuItem.Name = "openMenuItem";
            openMenuItem.ShortcutKeys = Keys.Control | Keys.O;
            openMenuItem.Text = "&Open…";
            //
            // reopenMenuItem
            //
            reopenMenuItem.Name = "reopenMenuItem";
            reopenMenuItem.Text = "Reo&pen";
            //
            // saveMenuItem
            //
            saveMenuItem.Name = "saveMenuItem";
            saveMenuItem.ShortcutKeys = Keys.Control | Keys.S;
            saveMenuItem.Text = "&Save";
            //
            // saveAsMenuItem
            //
            saveAsMenuItem.Name = "saveAsMenuItem";
            saveAsMenuItem.Text = "Save &As…";
            //
            // importMotionMenuItem
            //
            importMotionMenuItem.Name = "importMotionMenuItem";
            importMotionMenuItem.Text = "Import &Motion…";
            //
            // retargetingMenuItem
            //
            retargetingMenuItem.Name = "retargetingMenuItem";
            retargetingMenuItem.Text = "Re&targeting";
            //
            // importSeparator
            //
            importSeparator.Name = "importSeparator";
            //
            // restPoseMenuItem
            //
            restPoseMenuItem.Name = "restPoseMenuItem";
            restPoseMenuItem.Text = "&Rest Pose…";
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
            verletMenu.DropDownItems.AddRange(new ToolStripItem[] { addVerletMenuItem, addFromFileMenuItem, removeVerletMenuItem, duplicateVerletMenuItem, resizeVerletMenuItem, verletCutSeparator, cutVerletMenuItem, copyVerletMenuItem, pasteVerletMenuItem, verletSelectSeparator, selectAllVerletsMenuItem, deselectAllVerletsMenuItem, verletImportSeparator, renumberVerletsMenuItem, importVerletsMenuItem });
            verletMenu.Name = "verletMenu";
            verletMenu.Text = "&Verlet";
            //
            // addVerletMenuItem
            //
            addVerletMenuItem.Name = "addVerletMenuItem";
            addVerletMenuItem.ShortcutKeys = Keys.Control | Keys.B;
            addVerletMenuItem.Text = "Add &New";
            // 
            // addFromFileMenuItem
            // 
            addFromFileMenuItem.Name = "addFromFileMenuItem";
            addFromFileMenuItem.Text = "&Add...";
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
            // resizeVerletMenuItem
            //
            resizeVerletMenuItem.Name = "resizeVerletMenuItem";
            resizeVerletMenuItem.Text = "Resi&ze";
            //
            // verletCutSeparator
            //
            verletCutSeparator.Name = "verletCutSeparator";
            //
            // verletSelectSeparator
            //
            verletSelectSeparator.Name = "verletSelectSeparator";
            //
            // cutVerletMenuItem
            //
            cutVerletMenuItem.Name = "cutVerletMenuItem";
            cutVerletMenuItem.ShortcutKeyDisplayString = "Ctrl+X";
            cutVerletMenuItem.Text = "Cu&t";
            //
            // copyVerletMenuItem
            //
            copyVerletMenuItem.Name = "copyVerletMenuItem";
            copyVerletMenuItem.ShortcutKeyDisplayString = "Ctrl+C";
            copyVerletMenuItem.Text = "&Copy";
            //
            // pasteVerletMenuItem
            //
            pasteVerletMenuItem.Name = "pasteVerletMenuItem";
            pasteVerletMenuItem.ShortcutKeyDisplayString = "Ctrl+V";
            pasteVerletMenuItem.Text = "&Paste";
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
            // verletImportSeparator
            //
            verletImportSeparator.Name = "verletImportSeparator";
            //
            // constraintIterateSeparator
            //
            constraintIterateSeparator.Name = "constraintIterateSeparator";
            //
            // renumberVerletsMenuItem
            //
            renumberVerletsMenuItem.Name = "renumberVerletsMenuItem";
            renumberVerletsMenuItem.Text = "Re&number";
            //
            // importVerletsMenuItem
            //
            importVerletsMenuItem.Name = "importVerletsMenuItem";
            importVerletsMenuItem.ShortcutKeys = Keys.Control | Keys.Shift | Keys.I;
            importVerletsMenuItem.Text = "&Import...";
            //
            // constraintMenu
            //
            constraintMenu.DropDownItems.AddRange(new ToolStripItem[] { addConstraintMenuItem, removeConstraintMenuItem, selectConstraintsMenuItem, deselectAllConstraintsMenuItem, constraintIterateSeparator, renumberConstraintsMenuItem, iterateConstraintsMenuItem, iterateSettingsMenuItem });
            constraintMenu.Name = "constraintMenu";
            constraintMenu.Text = "&Constraint";
            //
            // surfaceMenu
            //
            surfaceMenu.DropDownItems.AddRange(new ToolStripItem[] { addSurfaceMenuItem, removeSurfaceMenuItem, selectAllSurfacesMenuItem, deselectAllSurfacesMenuItem });
            surfaceMenu.Name = "surfaceMenu";
            surfaceMenu.Text = "&Surface";
            //
            // addSurfaceMenuItem
            //
            addSurfaceMenuItem.Name = "addSurfaceMenuItem";
            addSurfaceMenuItem.Text = "&Add";
            //
            // removeSurfaceMenuItem
            //
            removeSurfaceMenuItem.Name = "removeSurfaceMenuItem";
            removeSurfaceMenuItem.Text = "&Remove";
            //
            // selectAllSurfacesMenuItem
            //
            selectAllSurfacesMenuItem.Name = "selectAllSurfacesMenuItem";
            selectAllSurfacesMenuItem.Text = "&Select All";
            //
            // deselectAllSurfacesMenuItem
            //
            deselectAllSurfacesMenuItem.Name = "deselectAllSurfacesMenuItem";
            deselectAllSurfacesMenuItem.Text = "Dese&lect All";
            //
            // volumeMenu
            //
            volumeMenu.DropDownItems.AddRange(new ToolStripItem[] { addVolumeMenuItem, removeVolumeMenuItem, selectAllVolumesMenuItem, deselectAllVolumesMenuItem });
            volumeMenu.Name = "volumeMenu";
            volumeMenu.Text = "V&olume";
            //
            // addVolumeMenuItem
            //
            addVolumeMenuItem.Name = "addVolumeMenuItem";
            addVolumeMenuItem.Text = "&Add";
            //
            // removeVolumeMenuItem
            //
            removeVolumeMenuItem.Name = "removeVolumeMenuItem";
            removeVolumeMenuItem.Text = "&Remove";
            //
            // selectAllVolumesMenuItem
            //
            selectAllVolumesMenuItem.Name = "selectAllVolumesMenuItem";
            selectAllVolumesMenuItem.Text = "&Select All";
            //
            // deselectAllVolumesMenuItem
            //
            deselectAllVolumesMenuItem.Name = "deselectAllVolumesMenuItem";
            deselectAllVolumesMenuItem.Text = "Dese&lect All";
            //
            // addConstraintMenuItem
            //
            addConstraintMenuItem.DropDownItems.AddRange(new ToolStripItem[] { addDistanceMenuItem, addInsideMenuItem, addOutsideMenuItem, addAngleMenuItem, addSurfaceConstraintMenuItem, addVolumeInsideMenuItem, addVolumeOutsideMenuItem });
            addConstraintMenuItem.Name = "addConstraintMenuItem";
            addConstraintMenuItem.Text = "&Add";
            //
            // addDistanceMenuItem
            //
            addDistanceMenuItem.Name = "addDistanceMenuItem";
            addDistanceMenuItem.Text = "&Fixed";
            //
            // addInsideMenuItem
            //
            addInsideMenuItem.Name = "addInsideMenuItem";
            addInsideMenuItem.Text = "&Inside";
            //
            // addSurfaceConstraintMenuItem
            //
            addSurfaceConstraintMenuItem.Name = "addSurfaceConstraintMenuItem";
            addSurfaceConstraintMenuItem.Text = "S&urface";
            //
            // addVolumeInsideMenuItem
            //
            addVolumeInsideMenuItem.Name = "addVolumeInsideMenuItem";
            addVolumeInsideMenuItem.Text = "&Volume Inside";
            //
            // addVolumeOutsideMenuItem
            //
            addVolumeOutsideMenuItem.Name = "addVolumeOutsideMenuItem";
            addVolumeOutsideMenuItem.Text = "Vo&lume Outside";
            //
            // selectSurfaceConstraintMenuItem
            //
            selectSurfaceConstraintMenuItem.Name = "selectSurfaceConstraintMenuItem";
            selectSurfaceConstraintMenuItem.Text = "S&urface";
            //
            // selectVolumeInsideMenuItem
            //
            selectVolumeInsideMenuItem.Name = "selectVolumeInsideMenuItem";
            selectVolumeInsideMenuItem.Text = "&Volume Inside";
            //
            // selectVolumeOutsideMenuItem
            //
            selectVolumeOutsideMenuItem.Name = "selectVolumeOutsideMenuItem";
            selectVolumeOutsideMenuItem.Text = "Vo&lume Outside";
            //
            // showSurfaceMenuItem
            //
            showSurfaceMenuItem.CheckOnClick = true;
            showSurfaceMenuItem.Name = "showSurfaceMenuItem";
            showSurfaceMenuItem.Text = "Show S&urface";
            //
            // showVolumeInsideMenuItem
            //
            showVolumeInsideMenuItem.CheckOnClick = true;
            showVolumeInsideMenuItem.Name = "showVolumeInsideMenuItem";
            showVolumeInsideMenuItem.Text = "Show &Volume Inside";
            //
            // showVolumeOutsideMenuItem
            //
            showVolumeOutsideMenuItem.CheckOnClick = true;
            showVolumeOutsideMenuItem.Name = "showVolumeOutsideMenuItem";
            showVolumeOutsideMenuItem.Text = "Show Vo&lume Outside";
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
            // selectConstraintsMenuItem
            //
            selectConstraintsMenuItem.DropDownItems.AddRange(new ToolStripItem[] { selectDistanceMenuItem, selectInsideMenuItem, selectOutsideMenuItem, selectAngleMenuItem, selectSurfaceConstraintMenuItem, selectVolumeInsideMenuItem, selectVolumeOutsideMenuItem, selectMotionMenuItem, selectAllSeparator, selectAllConstraintsMenuItem });
            selectConstraintsMenuItem.Name = "selectConstraintsMenuItem";
            selectConstraintsMenuItem.Text = "&Select";
            //
            // selectDistanceMenuItem
            //
            selectDistanceMenuItem.Name = "selectDistanceMenuItem";
            selectDistanceMenuItem.Text = "&Fixed";
            //
            // selectInsideMenuItem
            //
            selectInsideMenuItem.Name = "selectInsideMenuItem";
            selectInsideMenuItem.Text = "&Inside";
            //
            // selectOutsideMenuItem
            //
            selectOutsideMenuItem.Name = "selectOutsideMenuItem";
            selectOutsideMenuItem.Text = "&Outside";
            //
            // selectAngleMenuItem
            //
            selectAngleMenuItem.Name = "selectAngleMenuItem";
            selectAngleMenuItem.Text = "&Angle";
            //
            // selectMotionMenuItem
            //
            selectMotionMenuItem.Name = "selectMotionMenuItem";
            selectMotionMenuItem.Text = "&Motion";
            //
            // selectAllSeparator
            //
            selectAllSeparator.Name = "selectAllSeparator";
            //
            // selectAllConstraintsMenuItem
            //
            selectAllConstraintsMenuItem.Name = "selectAllConstraintsMenuItem";
            selectAllConstraintsMenuItem.ShortcutKeyDisplayString = "Ctrl+Shift+A";
            selectAllConstraintsMenuItem.Text = "A&ll";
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
            // renumberConstraintsMenuItem
            //
            renumberConstraintsMenuItem.Name = "renumberConstraintsMenuItem";
            renumberConstraintsMenuItem.Text = "Re&number";
            //
            // iterateSettingsMenuItem
            //
            iterateSettingsMenuItem.Name = "iterateSettingsMenuItem";
            iterateSettingsMenuItem.Text = "Iterate &Settings…";
            //
            // statusStrip
            //
            statusStrip.Location = new Point(0, 728);
            statusStrip.Name = "statusStrip";
            statusStrip.Size = new Size(1100, 22);
            statusStrip.TabIndex = 3;
            //
            // viewMenu
            //
            viewMenu.DropDownItems.AddRange(new ToolStripItem[] { undoViewMenuItem, undoViewSeparator, originViewMenuItem, centerViewMenuItem, resetViewMenuItem, centerSeparator, topViewMenuItem, sideViewMenuItem, viewSeparator, show3DMenuItem, showGrid2DMenuItem, showGridMenuItem, showDistanceMenuItem, showInsideMenuItem, showOutsideMenuItem, showAngleMenuItem, showSurfaceMenuItem, showVolumeInsideMenuItem, showVolumeOutsideMenuItem, showDirectionMenuItem });
            viewMenu.Name = "viewMenu";
            viewMenu.Text = "Vie&w";
            //
            // testMenu
            //
            testMenu.DropDownItems.AddRange(new ToolStripItem[] { testIterateMenuItem, testStepMenuItem, testResetViewMenuItem });
            testMenu.Name = "testMenu";
            testMenu.Text = "&Test";
            //
            // helpMenu
            //
            helpMenu.DropDownItems.AddRange(new ToolStripItem[] { shortcutsMenuItem });
            helpMenu.Name = "helpMenu";
            helpMenu.Text = "&Help";
            //
            // shortcutsMenuItem
            //
            shortcutsMenuItem.Name = "shortcutsMenuItem";
            shortcutsMenuItem.ShortcutKeys = Keys.F1;
            shortcutsMenuItem.Text = "&Keys and Mouse";
            //
            // testStepMenuItem
            //
            testStepMenuItem.CheckOnClick = true;
            testStepMenuItem.Name = "testStepMenuItem";
            testStepMenuItem.ShortcutKeys = Keys.Insert;
            testStepMenuItem.Text = "S&tep";
            testStepMenuItem.ToolTipText = "Håller simuleringen i huvudfönstret stilla; Iterate tar då ett steg i taget";
            //
            // testIterateMenuItem
            //
            testIterateMenuItem.Name = "testIterateMenuItem";
            testIterateMenuItem.ShortcutKeys = Keys.F5;
            testIterateMenuItem.Text = "&Iterate";
            //
            // testResetViewMenuItem
            //
            testResetViewMenuItem.Name = "testResetViewMenuItem";
            testResetViewMenuItem.ShortcutKeys = Keys.F7;
            testResetViewMenuItem.Text = "Reset &View";
            //
            // undoViewMenuItem
            //
            undoViewMenuItem.Name = "undoViewMenuItem";
            undoViewMenuItem.Text = "&Undo";
            undoViewMenuItem.ToolTipText = "Ångrar den senaste ändringen av vyn, markeringen eller kryssvalen i menyn View. Verletarna ändras inte";
            //
            // originViewMenuItem
            //
            originViewMenuItem.Name = "originViewMenuItem";
            originViewMenuItem.Text = "&Origo";
            originViewMenuItem.ToolTipText = "Flyttar de markerade Verletarna, med allt inuti, så att deras mittpunkt hamnar i origo, mitt i vyn. För flera är det medelvärdet av deras mittpunkter";
            //
            // centerViewMenuItem
            //
            centerViewMenuItem.Name = "centerViewMenuItem";
            centerViewMenuItem.Text = "&Center";
            centerViewMenuItem.ToolTipText = "Ställer vyn som vid start: ingen rotation, zoom 1 och origo mitt i vyn";
            //
            // resetViewMenuItem
            //
            resetViewMenuItem.Name = "resetViewMenuItem";
            resetViewMenuItem.Text = "&Reset";
            resetViewMenuItem.ToolTipText = "Ställer vyn som från början: från sidan, ingen rotation, zoom 1, origo mitt på skärmen och rutnätet rakt. Verletarna ändras inte";
            //
            // centerSeparator
            //
            centerSeparator.Name = "centerSeparator";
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
            // undoViewSeparator
            // 
            undoViewSeparator.Name = "undoViewSeparator";
            undoViewSeparator.Size = new Size(180, 6);
            // 
            // viewSeparator
            //
            viewSeparator.Name = "viewSeparator";
            //
            // show3DMenuItem
            // 
            show3DMenuItem.CheckOnClick = true;
            show3DMenuItem.Name = "show3DMenuItem";
            show3DMenuItem.Text = "Show &3D";
            // 
            // showGrid2DMenuItem
            // 
            showGrid2DMenuItem.CheckOnClick = true;
            showGrid2DMenuItem.Name = "showGrid2DMenuItem";
            showGrid2DMenuItem.Text = "Show Grid &2D";
            // 
            // showGridMenuItem
            // 
            showGridMenuItem.CheckOnClick = true;
            showGridMenuItem.Name = "showGridMenuItem";
            showGridMenuItem.Text = "Show &Grid 3D";
            // 
            // showDistanceMenuItem
            //
            showDistanceMenuItem.Checked = true;
            showDistanceMenuItem.CheckOnClick = true;
            showDistanceMenuItem.CheckState = CheckState.Checked;
            showDistanceMenuItem.Name = "showDistanceMenuItem";
            showDistanceMenuItem.Text = "Show &Fixed";
            //
            // showInsideMenuItem
            //
            showInsideMenuItem.CheckOnClick = true;
            showInsideMenuItem.Name = "showInsideMenuItem";
            showInsideMenuItem.Text = "Show &Inside";
            //
            // showOutsideMenuItem
            //
            showOutsideMenuItem.CheckOnClick = true;
            showOutsideMenuItem.Name = "showOutsideMenuItem";
            showOutsideMenuItem.Text = "Show &Outside";
            //
            // showDirectionMenuItem
            //
            showDirectionMenuItem.CheckOnClick = true;
            showDirectionMenuItem.Name = "showDirectionMenuItem";
            showDirectionMenuItem.Text = "Show &Direction";
            //
            // showAngleMenuItem
            //
            showAngleMenuItem.CheckOnClick = true;
            showAngleMenuItem.Name = "showAngleMenuItem";
            showAngleMenuItem.Text = "Show &Angle";
            //
            // mainSplit
            //
            mainSplit.Dock = DockStyle.Fill;
            mainSplit.FixedPanel = FixedPanel.Panel2;
            mainSplit.Location = new Point(0, 24);
            mainSplit.Name = "mainSplit";
            mainSplit.Panel1.Controls.Add(viewPanel);
            mainSplit.Panel1MinSize = 100;
            mainSplit.Panel2.Controls.Add(rightSplit);
            mainSplit.Panel2MinSize = 150;
            mainSplit.Size = new Size(1400, 704);
            mainSplit.SplitterDistance = 1096;
            mainSplit.TabIndex = 1;
            //
            // viewPanel
            //
            viewPanel.Controls.Add(sceneView);
            viewPanel.Controls.Add(vScrollBar);
            viewPanel.Controls.Add(hScrollBar);
            viewPanel.Dock = DockStyle.Fill;
            viewPanel.Location = new Point(0, 0);
            viewPanel.Name = "viewPanel";
            viewPanel.Size = new Size(1096, 704);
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
            vScrollBar.Dock = DockStyle.Left;
            vScrollBar.Name = "vScrollBar";
            vScrollBar.TabIndex = 2;
            //
            // sceneView
            //
            sceneView.Dock = DockStyle.Fill;
            sceneView.Name = "sceneView";
            sceneView.TabIndex = 0;
            //
            // propertyGrid
            //
            propertyGrid.Dock = DockStyle.Fill;
            propertyGrid.Location = new Point(0, 0);
            propertyGrid.Name = "propertyGrid";
            propertyGrid.PropertySort = PropertySort.Categorized;
            propertyGrid.Size = new Size(300, 420);
            propertyGrid.TabIndex = 0;
            propertyGrid.ToolbarVisible = false;
            //
            // propertyHeading
            //
            propertyHeading.AutoSize = true;
            propertyHeading.Dock = DockStyle.Top;
            propertyHeading.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            propertyHeading.Location = new Point(0, 0);
            propertyHeading.Name = "propertyHeading";
            propertyHeading.Padding = new Padding(4, 4, 4, 4);
            propertyHeading.Size = new Size(8, 28);
            propertyHeading.TabIndex = 1;
            propertyHeading.Visible = false;
            //
            // verletTree
            //
            verletTree.Dock = DockStyle.Fill;
            verletTree.HideSelection = false;
            verletTree.Location = new Point(0, 0);
            verletTree.Name = "verletTree";
            verletTree.Size = new Size(300, 280);
            verletTree.TabIndex = 0;
            //
            // rightSplit
            //
            rightSplit.Dock = DockStyle.Fill;
            rightSplit.Location = new Point(0, 0);
            rightSplit.Name = "rightSplit";
            rightSplit.Orientation = Orientation.Horizontal;
            rightSplit.Panel1.Controls.Add(propertyGrid);
            rightSplit.Panel1.Controls.Add(propertyHeading);
            rightSplit.Panel2.Controls.Add(verletTree);
            rightSplit.Size = new Size(300, 704);
            rightSplit.SplitterDistance = 420;
            rightSplit.TabIndex = 4;
            //
            // EditorForm
            //
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1400, 750);
            Controls.Add(mainSplit);
            Controls.Add(statusStrip);
            Controls.Add(menuStrip);
            MainMenuStrip = menuStrip;
            Name = "EditorForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Verlet Editor";
            WindowState = FormWindowState.Maximized;
            menuStrip.ResumeLayout(false);
            menuStrip.PerformLayout();
            statusStrip.ResumeLayout(false);
            statusStrip.PerformLayout();
            viewPanel.ResumeLayout(false);
            mainSplit.Panel1.ResumeLayout(false);
            mainSplit.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)mainSplit).EndInit();
            mainSplit.ResumeLayout(false);
            rightSplit.Panel1.ResumeLayout(false);
            rightSplit.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)rightSplit).EndInit();
            rightSplit.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private MenuStrip menuStrip;
        private ToolStripMenuItem fileMenu;
        private ToolStripMenuItem newMenuItem;
        private ToolStripMenuItem openMenuItem;
        private ToolStripMenuItem reopenMenuItem;
        private ToolStripMenuItem saveMenuItem;
        private ToolStripMenuItem saveAsMenuItem;
        private ToolStripMenuItem importMotionMenuItem;
        private ToolStripMenuItem retargetingMenuItem;
        private ToolStripSeparator fileSeparator;
        private ToolStripSeparator importSeparator;
        private ToolStripMenuItem restPoseMenuItem;
        private ToolStripMenuItem exitMenuItem;
        private ToolStripMenuItem verletMenu;
        private ToolStripMenuItem addVerletMenuItem;
        private ToolStripMenuItem addFromFileMenuItem;
        private ToolStripMenuItem removeVerletMenuItem;
        private ToolStripMenuItem duplicateVerletMenuItem;
        private ToolStripMenuItem resizeVerletMenuItem;
        private ToolStripSeparator verletCutSeparator;
        private ToolStripSeparator verletSelectSeparator;
        private ToolStripMenuItem cutVerletMenuItem;
        private ToolStripMenuItem copyVerletMenuItem;
        private ToolStripMenuItem pasteVerletMenuItem;
        private ToolStripMenuItem selectAllVerletsMenuItem;
        private ToolStripMenuItem renumberVerletsMenuItem;
        private ToolStripMenuItem importVerletsMenuItem;
        private ToolStripSeparator verletImportSeparator;
        private ToolStripSeparator constraintIterateSeparator;
        private ToolStripMenuItem deselectAllVerletsMenuItem;
        private ToolStripMenuItem deselectAllConstraintsMenuItem;
        private ToolStripSeparator selectAllSeparator;
        private ToolStripMenuItem selectAllConstraintsMenuItem;
        private ToolStripMenuItem selectConstraintsMenuItem;
        private ToolStripMenuItem selectDistanceMenuItem;
        private ToolStripMenuItem selectInsideMenuItem;
        private ToolStripMenuItem selectOutsideMenuItem;
        private ToolStripMenuItem selectAngleMenuItem;
        private ToolStripMenuItem selectMotionMenuItem;
        private ToolStripMenuItem iterateConstraintsMenuItem;
        private ToolStripMenuItem renumberConstraintsMenuItem;
        private ToolStripMenuItem iterateSettingsMenuItem;
        private ToolStripMenuItem constraintMenu;
        private ToolStripMenuItem surfaceMenu;
        private ToolStripMenuItem volumeMenu;
        private ToolStripMenuItem addSurfaceConstraintMenuItem;
        private ToolStripMenuItem addVolumeInsideMenuItem;
        private ToolStripMenuItem addVolumeOutsideMenuItem;
        private ToolStripMenuItem selectSurfaceConstraintMenuItem;
        private ToolStripMenuItem selectVolumeInsideMenuItem;
        private ToolStripMenuItem selectVolumeOutsideMenuItem;
        private ToolStripMenuItem showSurfaceMenuItem;
        private ToolStripMenuItem showVolumeInsideMenuItem;
        private ToolStripMenuItem showVolumeOutsideMenuItem;
        private ToolStripMenuItem addSurfaceMenuItem;
        private ToolStripMenuItem addVolumeMenuItem;
        private ToolStripMenuItem removeSurfaceMenuItem;
        private ToolStripMenuItem removeVolumeMenuItem;
        private ToolStripMenuItem selectAllSurfacesMenuItem;
        private ToolStripMenuItem selectAllVolumesMenuItem;
        private ToolStripMenuItem deselectAllSurfacesMenuItem;
        private ToolStripMenuItem deselectAllVolumesMenuItem;
        private ToolStripMenuItem addConstraintMenuItem;
        private ToolStripMenuItem addDistanceMenuItem;
        private ToolStripMenuItem addInsideMenuItem;
        private ToolStripMenuItem addOutsideMenuItem;
        private ToolStripMenuItem addAngleMenuItem;
        private ToolStripMenuItem removeConstraintMenuItem;
        private StatusStrip statusStrip;
        private ToolStripMenuItem viewMenu;
        private ToolStripMenuItem testMenu;
        private ToolStripMenuItem helpMenu;
        private ToolStripMenuItem shortcutsMenuItem;
        private ToolStripMenuItem testStepMenuItem;
        private ToolStripMenuItem testIterateMenuItem;
        private ToolStripMenuItem testResetViewMenuItem;
        private ToolStripMenuItem undoViewMenuItem;
        private ToolStripMenuItem originViewMenuItem;
        private ToolStripMenuItem centerViewMenuItem;
        private ToolStripMenuItem resetViewMenuItem;
        private ToolStripSeparator centerSeparator;
        private ToolStripMenuItem topViewMenuItem;
        private ToolStripMenuItem sideViewMenuItem;
        private ToolStripSeparator undoViewSeparator;
        private ToolStripSeparator viewSeparator;
        private ToolStripMenuItem show3DMenuItem;
        private ToolStripMenuItem showGrid2DMenuItem;
        private ToolStripMenuItem showGridMenuItem;
        private ToolStripMenuItem showDistanceMenuItem;
        private ToolStripMenuItem showInsideMenuItem;
        private ToolStripMenuItem showOutsideMenuItem;
        private ToolStripMenuItem showAngleMenuItem;
        private ToolStripMenuItem showDirectionMenuItem;
        private LiveSplitContainer mainSplit;
        private Panel viewPanel;
        private HScrollBar hScrollBar;
        private VScrollBar vScrollBar;
        private SceneView sceneView;
        private PropertyGrid propertyGrid;
        private Label propertyHeading;
        private SplitContainer rightSplit;
        private TreeView verletTree;
    }
}

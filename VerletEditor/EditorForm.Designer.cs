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
            saveMenuItem = new ToolStripMenuItem();
            saveAsMenuItem = new ToolStripMenuItem();
            fileSeparator = new ToolStripSeparator();
            exitMenuItem = new ToolStripMenuItem();
            verletMenu = new ToolStripMenuItem();
            addVerletMenuItem = new ToolStripMenuItem();
            removeVerletMenuItem = new ToolStripMenuItem();
            duplicateVerletMenuItem = new ToolStripMenuItem();
            selectAllVerletsMenuItem = new ToolStripMenuItem();
            importVerletsMenuItem = new ToolStripMenuItem();
            selectAllConstraintsMenuItem = new ToolStripMenuItem();
            iterateConstraintsMenuItem = new ToolStripMenuItem();
            constraintMenu = new ToolStripMenuItem();
            addConstraintMenuItem = new ToolStripMenuItem();
            addDistanceMenuItem = new ToolStripMenuItem();
            addInsideMenuItem = new ToolStripMenuItem();
            addOutsideMenuItem = new ToolStripMenuItem();
            removeConstraintMenuItem = new ToolStripMenuItem();
            statusStrip = new StatusStrip();
            statusLabel = new ToolStripStatusLabel();
            propertiesLayout = new FlowLayoutPanel();
            viewHeader = new Label();
            viewGroup = new FlowLayoutPanel();
            topViewRadio = new RadioButton();
            sideViewRadio = new RadioButton();
            showHeader = new Label();
            showGroup = new FlowLayoutPanel();
            showDistanceCheck = new CheckBox();
            showInsideCheck = new CheckBox();
            showOutsideCheck = new CheckBox();
            propertiesHeader = new Label();
            radiusLabel = new Label();
            radiusInput = new NumericUpDown();
            massLabel = new Label();
            massInput = new NumericUpDown();
            colorLabel = new Label();
            colorButton = new Button();
            fixedCheck = new CheckBox();
            positionLabel = new Label();
            xLabel = new Label();
            xInput = new NumericUpDown();
            yLabel = new Label();
            yInput = new NumericUpDown();
            zLabel = new Label();
            zInput = new NumericUpDown();
            typeLabel = new Label();
            typeCombo = new ComboBox();
            distanceLabel = new Label();
            distanceInput = new NumericUpDown();
            endpointsLabel = new Label();
            deleteButton = new Button();
            helpLabel = new Label();
            sceneView = new SceneView();
            propertyGrid = new PropertyGrid();
            colorDialog = new ColorDialog();
            menuStrip.SuspendLayout();
            statusStrip.SuspendLayout();
            propertiesLayout.SuspendLayout();
            viewGroup.SuspendLayout();
            showGroup.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)radiusInput).BeginInit();
            ((System.ComponentModel.ISupportInitialize)massInput).BeginInit();
            ((System.ComponentModel.ISupportInitialize)xInput).BeginInit();
            ((System.ComponentModel.ISupportInitialize)yInput).BeginInit();
            ((System.ComponentModel.ISupportInitialize)zInput).BeginInit();
            ((System.ComponentModel.ISupportInitialize)distanceInput).BeginInit();
            SuspendLayout();
            //
            // menuStrip
            //
            menuStrip.Items.AddRange(new ToolStripItem[] { fileMenu, verletMenu, constraintMenu });
            menuStrip.Location = new Point(0, 0);
            menuStrip.Name = "menuStrip";
            menuStrip.Size = new Size(1100, 24);
            menuStrip.TabIndex = 0;
            //
            // fileMenu
            //
            fileMenu.DropDownItems.AddRange(new ToolStripItem[] { newMenuItem, openMenuItem, saveMenuItem, saveAsMenuItem, fileSeparator, exitMenuItem });
            fileMenu.Name = "fileMenu";
            fileMenu.Text = "&File";
            //
            // newMenuItem
            //
            newMenuItem.Name = "newMenuItem";
            newMenuItem.ShortcutKeys = Keys.Control | Keys.N;
            newMenuItem.Text = "&New Empty Scene";
            //
            // openMenuItem
            //
            openMenuItem.Name = "openMenuItem";
            openMenuItem.ShortcutKeys = Keys.Control | Keys.O;
            openMenuItem.Text = "&Open…";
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
            saveAsMenuItem.ShortcutKeys = Keys.Control | Keys.Shift | Keys.S;
            saveAsMenuItem.Text = "Save &As…";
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
            verletMenu.DropDownItems.AddRange(new ToolStripItem[] { addVerletMenuItem, removeVerletMenuItem, duplicateVerletMenuItem, selectAllVerletsMenuItem, importVerletsMenuItem });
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
            // importVerletsMenuItem
            //
            importVerletsMenuItem.Name = "importVerletsMenuItem";
            importVerletsMenuItem.ShortcutKeys = Keys.Control | Keys.Shift | Keys.I;
            importVerletsMenuItem.Text = "&Import...";
            //
            // constraintMenu
            //
            constraintMenu.DropDownItems.AddRange(new ToolStripItem[] { addConstraintMenuItem, removeConstraintMenuItem, selectAllConstraintsMenuItem, iterateConstraintsMenuItem });
            constraintMenu.Name = "constraintMenu";
            constraintMenu.Text = "&Constraint";
            //
            // addConstraintMenuItem
            //
            addConstraintMenuItem.DropDownItems.AddRange(new ToolStripItem[] { addDistanceMenuItem, addInsideMenuItem, addOutsideMenuItem });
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
            // iterateConstraintsMenuItem
            //
            iterateConstraintsMenuItem.Name = "iterateConstraintsMenuItem";
            iterateConstraintsMenuItem.ShortcutKeys = Keys.Control | Keys.I;
            iterateConstraintsMenuItem.Text = "&Iterate";
            //
            // statusStrip
            //
            statusStrip.Items.AddRange(new ToolStripItem[] { statusLabel });
            statusStrip.Location = new Point(0, 728);
            statusStrip.Name = "statusStrip";
            statusStrip.Size = new Size(1100, 22);
            statusStrip.TabIndex = 3;
            //
            // statusLabel
            //
            statusLabel.Name = "statusLabel";
            statusLabel.Text = "";
            //
            // propertiesLayout
            //
            propertiesLayout.AutoScroll = true;
            propertiesLayout.Controls.Add(viewHeader);
            propertiesLayout.Controls.Add(viewGroup);
            propertiesLayout.Controls.Add(showHeader);
            propertiesLayout.Controls.Add(showGroup);
            propertiesLayout.Controls.Add(propertiesHeader);
            propertiesLayout.Controls.Add(radiusLabel);
            propertiesLayout.Controls.Add(radiusInput);
            propertiesLayout.Controls.Add(massLabel);
            propertiesLayout.Controls.Add(massInput);
            propertiesLayout.Controls.Add(colorLabel);
            propertiesLayout.Controls.Add(colorButton);
            propertiesLayout.Controls.Add(fixedCheck);
            propertiesLayout.Controls.Add(positionLabel);
            propertiesLayout.Controls.Add(xLabel);
            propertiesLayout.Controls.Add(xInput);
            propertiesLayout.Controls.Add(yLabel);
            propertiesLayout.Controls.Add(yInput);
            propertiesLayout.Controls.Add(zLabel);
            propertiesLayout.Controls.Add(zInput);
            propertiesLayout.Controls.Add(typeLabel);
            propertiesLayout.Controls.Add(typeCombo);
            propertiesLayout.Controls.Add(distanceLabel);
            propertiesLayout.Controls.Add(distanceInput);
            propertiesLayout.Controls.Add(endpointsLabel);
            propertiesLayout.Controls.Add(deleteButton);
            propertiesLayout.Controls.Add(helpLabel);
            propertiesLayout.Dock = DockStyle.Right;
            propertiesLayout.FlowDirection = FlowDirection.TopDown;
            propertiesLayout.Location = new Point(820, 24);
            propertiesLayout.Name = "propertiesLayout";
            propertiesLayout.Padding = new Padding(10);
            propertiesLayout.Size = new Size(280, 704);
            propertiesLayout.TabIndex = 2;
            propertiesLayout.WrapContents = false;
            //
            // viewHeader
            //
            viewHeader.AutoSize = true;
            viewHeader.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            viewHeader.Margin = new Padding(3, 0, 3, 3);
            viewHeader.Name = "viewHeader";
            viewHeader.TabIndex = 0;
            viewHeader.Text = "Vy";
            //
            // viewGroup
            //
            viewGroup.AutoSize = true;
            viewGroup.Controls.Add(topViewRadio);
            viewGroup.Controls.Add(sideViewRadio);
            viewGroup.FlowDirection = FlowDirection.TopDown;
            viewGroup.Margin = new Padding(3, 0, 3, 12);
            viewGroup.Name = "viewGroup";
            viewGroup.TabIndex = 1;
            viewGroup.WrapContents = false;
            //
            // topViewRadio
            //
            topViewRadio.AutoSize = true;
            topViewRadio.Checked = true;
            topViewRadio.Name = "topViewRadio";
            topViewRadio.TabIndex = 0;
            topViewRadio.TabStop = true;
            topViewRadio.Text = "Ovanifrån (x–z)";
            //
            // sideViewRadio
            //
            sideViewRadio.AutoSize = true;
            sideViewRadio.Name = "sideViewRadio";
            sideViewRadio.TabIndex = 1;
            sideViewRadio.Text = "Från sidan (x–y)";
            //
            // showHeader
            //
            showHeader.AutoSize = true;
            showHeader.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            showHeader.Margin = new Padding(3, 0, 3, 3);
            showHeader.Name = "showHeader";
            showHeader.TabIndex = 2;
            showHeader.Text = "Visa constraints";
            //
            // showGroup
            //
            showGroup.AutoSize = true;
            showGroup.Controls.Add(showDistanceCheck);
            showGroup.Controls.Add(showInsideCheck);
            showGroup.Controls.Add(showOutsideCheck);
            showGroup.FlowDirection = FlowDirection.TopDown;
            showGroup.Margin = new Padding(3, 0, 3, 12);
            showGroup.Name = "showGroup";
            showGroup.TabIndex = 3;
            showGroup.WrapContents = false;
            //
            // showDistanceCheck
            //
            showDistanceCheck.AutoSize = true;
            showDistanceCheck.Checked = true;
            showDistanceCheck.CheckState = CheckState.Checked;
            showDistanceCheck.Name = "showDistanceCheck";
            showDistanceCheck.TabIndex = 0;
            showDistanceCheck.Text = "Fast avstånd";
            //
            // showInsideCheck
            //
            showInsideCheck.AutoSize = true;
            showInsideCheck.Checked = true;
            showInsideCheck.CheckState = CheckState.Checked;
            showInsideCheck.Name = "showInsideCheck";
            showInsideCheck.TabIndex = 1;
            showInsideCheck.Text = "Inuti";
            //
            // showOutsideCheck
            //
            showOutsideCheck.AutoSize = true;
            showOutsideCheck.Checked = true;
            showOutsideCheck.CheckState = CheckState.Checked;
            showOutsideCheck.Name = "showOutsideCheck";
            showOutsideCheck.TabIndex = 2;
            showOutsideCheck.Text = "Utanför";
            //
            // propertiesHeader
            //
            propertiesHeader.AutoSize = true;
            propertiesHeader.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            propertiesHeader.Margin = new Padding(3, 0, 3, 6);
            propertiesHeader.Name = "propertiesHeader";
            propertiesHeader.TabIndex = 4;
            propertiesHeader.Text = "Ny Verlet";
            //
            // radiusLabel
            //
            radiusLabel.AutoSize = true;
            radiusLabel.Name = "radiusLabel";
            radiusLabel.TabIndex = 0;
            radiusLabel.Text = "Radie (m)";
            //
            // radiusInput
            //
            radiusInput.DecimalPlaces = 2;
            radiusInput.Increment = new decimal(new int[] { 5, 0, 0, 131072 });
            radiusInput.Margin = new Padding(3, 3, 3, 8);
            radiusInput.Maximum = new decimal(new int[] { 1000, 0, 0, 0 });
            radiusInput.Minimum = new decimal(new int[] { 1, 0, 0, 131072 });
            radiusInput.Name = "radiusInput";
            radiusInput.Size = new Size(120, 23);
            radiusInput.TabIndex = 1;
            radiusInput.Value = new decimal(new int[] { 40, 0, 0, 131072 });
            //
            // massLabel
            //
            massLabel.AutoSize = true;
            massLabel.Name = "massLabel";
            massLabel.TabIndex = 2;
            massLabel.Text = "Massa (kg)";
            //
            // massInput
            //
            massInput.DecimalPlaces = 2;
            massInput.Increment = new decimal(new int[] { 5, 0, 0, 65536 });
            massInput.Margin = new Padding(3, 3, 3, 8);
            massInput.Maximum = new decimal(new int[] { 1000, 0, 0, 0 });
            massInput.Minimum = new decimal(new int[] { 1, 0, 0, 131072 });
            massInput.Name = "massInput";
            massInput.Size = new Size(120, 23);
            massInput.TabIndex = 3;
            massInput.Value = new decimal(new int[] { 3, 0, 0, 0 });
            //
            // colorLabel
            //
            colorLabel.AutoSize = true;
            colorLabel.Name = "colorLabel";
            colorLabel.TabIndex = 4;
            colorLabel.Text = "Färg";
            //
            // colorButton
            //
            colorButton.BackColor = Color.FromArgb(70, 150, 230);
            colorButton.FlatStyle = FlatStyle.Flat;
            colorButton.Margin = new Padding(3, 3, 3, 8);
            colorButton.Name = "colorButton";
            colorButton.Size = new Size(120, 28);
            colorButton.TabIndex = 5;
            colorButton.UseVisualStyleBackColor = false;
            //
            // fixedCheck
            //
            fixedCheck.AutoSize = true;
            fixedCheck.Margin = new Padding(3, 3, 3, 8);
            fixedCheck.Name = "fixedCheck";
            fixedCheck.TabIndex = 6;
            fixedCheck.Text = "Fast (rör sig inte)";
            //
            // positionLabel
            //
            positionLabel.AutoSize = true;
            positionLabel.Name = "positionLabel";
            positionLabel.TabIndex = 7;
            positionLabel.Text = "Position (m)";
            //
            // xLabel
            //
            xLabel.AutoSize = true;
            xLabel.Name = "xLabel";
            xLabel.TabIndex = 0;
            xLabel.Text = "x (m)";
            //
            // xInput
            //
            xInput.DecimalPlaces = 2;
            xInput.Increment = new decimal(new int[] { 1, 0, 0, 65536 });
            xInput.Maximum = new decimal(new int[] { 10000, 0, 0, 0 });
            xInput.Minimum = new decimal(new int[] { 10000, 0, 0, int.MinValue });
            xInput.Margin = new Padding(3, 3, 3, 8);
            xInput.Name = "xInput";
            xInput.Size = new Size(100, 23);
            xInput.TabIndex = 1;
            //
            // yLabel
            //
            yLabel.AutoSize = true;
            yLabel.Name = "yLabel";
            yLabel.TabIndex = 2;
            yLabel.Text = "y (m)";
            //
            // yInput
            //
            yInput.DecimalPlaces = 2;
            yInput.Increment = new decimal(new int[] { 1, 0, 0, 65536 });
            yInput.Maximum = new decimal(new int[] { 10000, 0, 0, 0 });
            yInput.Minimum = new decimal(new int[] { 10000, 0, 0, int.MinValue });
            yInput.Margin = new Padding(3, 3, 3, 8);
            yInput.Name = "yInput";
            yInput.Size = new Size(100, 23);
            yInput.TabIndex = 3;
            //
            // zLabel
            //
            zLabel.AutoSize = true;
            zLabel.Name = "zLabel";
            zLabel.TabIndex = 4;
            zLabel.Text = "z (m)";
            //
            // zInput
            //
            zInput.DecimalPlaces = 2;
            zInput.Increment = new decimal(new int[] { 1, 0, 0, 65536 });
            zInput.Maximum = new decimal(new int[] { 10000, 0, 0, 0 });
            zInput.Minimum = new decimal(new int[] { 10000, 0, 0, int.MinValue });
            zInput.Margin = new Padding(3, 3, 3, 8);
            zInput.Name = "zInput";
            zInput.Size = new Size(100, 23);
            zInput.TabIndex = 5;
            //
            // typeLabel
            //
            typeLabel.AutoSize = true;
            typeLabel.Name = "typeLabel";
            typeLabel.TabIndex = 0;
            typeLabel.Text = "Typ";
            //
            // typeCombo
            //
            typeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            typeCombo.Margin = new Padding(3, 3, 3, 8);
            typeCombo.Name = "typeCombo";
            typeCombo.Size = new Size(140, 23);
            typeCombo.TabIndex = 1;
            //
            // distanceLabel
            //
            distanceLabel.AutoSize = true;
            distanceLabel.Name = "distanceLabel";
            distanceLabel.TabIndex = 2;
            distanceLabel.Text = "Avstånd (m)";
            //
            // distanceInput
            //
            distanceInput.DecimalPlaces = 2;
            distanceInput.Increment = new decimal(new int[] { 5, 0, 0, 131072 });
            distanceInput.Margin = new Padding(3, 3, 3, 8);
            distanceInput.Maximum = new decimal(new int[] { 10000, 0, 0, 0 });
            distanceInput.Minimum = new decimal(new int[] { 1, 0, 0, 131072 });
            distanceInput.Name = "distanceInput";
            distanceInput.Size = new Size(120, 23);
            distanceInput.TabIndex = 3;
            distanceInput.Value = new decimal(new int[] { 1, 0, 0, 0 });
            //
            // endpointsLabel
            //
            endpointsLabel.AutoSize = true;
            endpointsLabel.Margin = new Padding(3, 0, 3, 12);
            endpointsLabel.MaximumSize = new Size(240, 0);
            endpointsLabel.Name = "endpointsLabel";
            endpointsLabel.TabIndex = 4;
            endpointsLabel.Text = "";
            //
            // deleteButton
            //
            deleteButton.AutoSize = true;
            deleteButton.Margin = new Padding(3, 3, 3, 16);
            deleteButton.Name = "deleteButton";
            deleteButton.TabIndex = 7;
            deleteButton.Text = "Ta bort markerad (Delete)";
            deleteButton.UseVisualStyleBackColor = true;
            //
            // helpLabel
            //
            helpLabel.AutoSize = true;
            helpLabel.ForeColor = SystemColors.GrayText;
            helpLabel.MaximumSize = new Size(250, 0);
            helpLabel.Name = "helpLabel";
            helpLabel.TabIndex = 8;
            helpLabel.Text = "Allt i scenen är Verlets. Verlet > Add och ett klick placerar en ny; klickar du inuti en annan Verlet får den nya dess dolda koordinat. Constraint > Add: för fast avstånd klickar du på de två Verlets. För inuti och utanför klickar du först på den yttre, t.ex. skålen, och sedan på varje Verlet som ska ha en constraint mot den; Esc eller Enter avslutar. Klicka på en Verlet eller en constraint-linje för att markera, och dra Verlets för att flytta dem. En Verlet som andra ska vara inuti ritas genomskinlig och markeras på kanten eller i mitten. Ett kryss betyder att Verleten är fast. Utan markering gäller panelen nästa nya Verlet.";
            //
            // sceneView
            //
            sceneView.BackColor = Color.FromArgb(20, 20, 28);
            sceneView.Dock = DockStyle.Fill;
            sceneView.Location = new Point(0, 24);
            sceneView.Name = "sceneView";
            sceneView.Size = new Size(820, 704);
            sceneView.TabIndex = 1;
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
            // colorDialog
            //
            colorDialog.FullOpen = true;
            //
            // EditorForm
            //
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1400, 750);
            Controls.Add(sceneView);
            Controls.Add(propertiesLayout);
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
            viewGroup.ResumeLayout(false);
            viewGroup.PerformLayout();
            showGroup.ResumeLayout(false);
            showGroup.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)radiusInput).EndInit();
            ((System.ComponentModel.ISupportInitialize)massInput).EndInit();
            ((System.ComponentModel.ISupportInitialize)xInput).EndInit();
            ((System.ComponentModel.ISupportInitialize)yInput).EndInit();
            ((System.ComponentModel.ISupportInitialize)zInput).EndInit();
            ((System.ComponentModel.ISupportInitialize)distanceInput).EndInit();
            propertiesLayout.ResumeLayout(false);
            propertiesLayout.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private MenuStrip menuStrip;
        private ToolStripMenuItem fileMenu;
        private ToolStripMenuItem newMenuItem;
        private ToolStripMenuItem openMenuItem;
        private ToolStripMenuItem saveMenuItem;
        private ToolStripMenuItem saveAsMenuItem;
        private ToolStripSeparator fileSeparator;
        private ToolStripMenuItem exitMenuItem;
        private ToolStripMenuItem verletMenu;
        private ToolStripMenuItem addVerletMenuItem;
        private ToolStripMenuItem removeVerletMenuItem;
        private ToolStripMenuItem duplicateVerletMenuItem;
        private ToolStripMenuItem selectAllVerletsMenuItem;
        private ToolStripMenuItem importVerletsMenuItem;
        private ToolStripMenuItem selectAllConstraintsMenuItem;
        private ToolStripMenuItem iterateConstraintsMenuItem;
        private ToolStripMenuItem constraintMenu;
        private ToolStripMenuItem addConstraintMenuItem;
        private ToolStripMenuItem addDistanceMenuItem;
        private ToolStripMenuItem addInsideMenuItem;
        private ToolStripMenuItem addOutsideMenuItem;
        private ToolStripMenuItem removeConstraintMenuItem;
        private StatusStrip statusStrip;
        private ToolStripStatusLabel statusLabel;
        private FlowLayoutPanel propertiesLayout;
        private Label viewHeader;
        private FlowLayoutPanel viewGroup;
        private RadioButton topViewRadio;
        private RadioButton sideViewRadio;
        private Label showHeader;
        private FlowLayoutPanel showGroup;
        private CheckBox showDistanceCheck;
        private CheckBox showInsideCheck;
        private CheckBox showOutsideCheck;
        private Label propertiesHeader;
        private Label radiusLabel;
        private NumericUpDown radiusInput;
        private Label massLabel;
        private NumericUpDown massInput;
        private Label colorLabel;
        private Button colorButton;
        private CheckBox fixedCheck;
        private Label positionLabel;
        private Label xLabel;
        private NumericUpDown xInput;
        private Label yLabel;
        private NumericUpDown yInput;
        private Label zLabel;
        private NumericUpDown zInput;
        private Label typeLabel;
        private ComboBox typeCombo;
        private Label distanceLabel;
        private NumericUpDown distanceInput;
        private Label endpointsLabel;
        private Button deleteButton;
        private Label helpLabel;
        private SceneView sceneView;
        private PropertyGrid propertyGrid;
        private ColorDialog colorDialog;
    }
}

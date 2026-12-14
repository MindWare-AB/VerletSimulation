namespace VerletSimulation
{
    partial class FormVerletSimulation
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
            statusPanel = new Panel();
            statusLabel = new BufferedLabel();
            launchStrengthLayout = new TableLayoutPanel();
            openSceneButton = new Button();
            defaultSceneButton = new Button();
            launchStrengthLabel = new Label();
            launchStrengthInput = new NumericUpDown();
            statusPanel.SuspendLayout();
            launchStrengthLayout.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)launchStrengthInput).BeginInit();
            SuspendLayout();
            // 
            // simulationView
            // 
            simulationView.BackColor = Color.FromArgb(20, 20, 28);
            simulationView.Dock = DockStyle.Fill;
            simulationView.Location = new Point(0, 56);
            simulationView.Name = "simulationView";
            simulationView.Size = new Size(800, 800);
            simulationView.TabIndex = 0;
            // 
            // statusPanel
            // 
            statusPanel.BackColor = Color.FromArgb(35, 35, 45);
            statusPanel.Controls.Add(statusLabel);
            statusPanel.Controls.Add(launchStrengthLayout);
            statusPanel.Dock = DockStyle.Top;
            statusPanel.Location = new Point(0, 0);
            statusPanel.Name = "statusPanel";
            statusPanel.Size = new Size(800, 56);
            statusPanel.TabIndex = 1;
            // 
            // statusLabel
            // 
            statusLabel.AutoSize = true;
            statusLabel.Dock = DockStyle.Left;
            statusLabel.ForeColor = Color.Gainsboro;
            statusLabel.Location = new Point(0, 0);
            statusLabel.Name = "statusLabel";
            statusLabel.Padding = new Padding(8, 0, 0, 0);
            statusLabel.Size = new Size(208, 48);
            statusLabel.TabIndex = 0;
            statusLabel.Text = "Fysiksteg: –";
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // launchStrengthLayout
            // 
            launchStrengthLayout.AutoSize = true;
            launchStrengthLayout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            launchStrengthLayout.ColumnCount = 4;
            launchStrengthLayout.ColumnStyles.Add(new ColumnStyle());
            launchStrengthLayout.ColumnStyles.Add(new ColumnStyle());
            launchStrengthLayout.ColumnStyles.Add(new ColumnStyle());
            launchStrengthLayout.ColumnStyles.Add(new ColumnStyle());
            launchStrengthLayout.Controls.Add(openSceneButton, 0, 0);
            launchStrengthLayout.Controls.Add(defaultSceneButton, 1, 0);
            launchStrengthLayout.Controls.Add(launchStrengthLabel, 2, 0);
            launchStrengthLayout.Controls.Add(launchStrengthInput, 3, 0);
            launchStrengthLayout.Dock = DockStyle.Right;
            launchStrengthLayout.Location = new Point(300, 0);
            launchStrengthLayout.Name = "launchStrengthLayout";
            launchStrengthLayout.RowCount = 1;
            launchStrengthLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            launchStrengthLayout.Size = new Size(500, 56);
            launchStrengthLayout.TabIndex = 1;
            // 
            // openSceneButton
            //
            openSceneButton.Anchor = AnchorStyles.Left;
            openSceneButton.AutoSize = true;
            openSceneButton.BackColor = Color.FromArgb(55, 55, 70);
            openSceneButton.FlatStyle = FlatStyle.Flat;
            openSceneButton.ForeColor = Color.Gainsboro;
            openSceneButton.Margin = new Padding(3, 3, 6, 3);
            openSceneButton.Name = "openSceneButton";
            openSceneButton.TabIndex = 0;
            openSceneButton.Text = "Öppna scen…";
            openSceneButton.UseVisualStyleBackColor = false;
            //
            // defaultSceneButton
            //
            defaultSceneButton.Anchor = AnchorStyles.Left;
            defaultSceneButton.AutoSize = true;
            defaultSceneButton.BackColor = Color.FromArgb(55, 55, 70);
            defaultSceneButton.FlatStyle = FlatStyle.Flat;
            defaultSceneButton.ForeColor = Color.Gainsboro;
            defaultSceneButton.Margin = new Padding(3, 3, 24, 3);
            defaultSceneButton.Name = "defaultSceneButton";
            defaultSceneButton.TabIndex = 1;
            defaultSceneButton.Text = "Standardscen";
            defaultSceneButton.UseVisualStyleBackColor = false;
            //
            // launchStrengthLabel
            //
            launchStrengthLabel.Anchor = AnchorStyles.Left;
            launchStrengthLabel.AutoSize = true;
            launchStrengthLabel.ForeColor = Color.Gainsboro;
            launchStrengthLabel.Location = new Point(3, 4);
            launchStrengthLabel.Name = "launchStrengthLabel";
            launchStrengthLabel.Size = new Size(389, 48);
            launchStrengthLabel.TabIndex = 2;
            launchStrengthLabel.Text = "Klickstyrka uppåt (m/s):";
            // 
            // launchStrengthInput
            // 
            launchStrengthInput.Anchor = AnchorStyles.Left;
            launchStrengthInput.DecimalPlaces = 1;
            launchStrengthInput.Increment = new decimal(new int[] { 5, 0, 0, 0 });
            launchStrengthInput.Location = new Point(398, 3);
            launchStrengthInput.Margin = new Padding(3, 3, 12, 3);
            launchStrengthInput.Maximum = new decimal(new int[] { 500, 0, 0, 0 });
            launchStrengthInput.Name = "launchStrengthInput";
            launchStrengthInput.Size = new Size(90, 55);
            launchStrengthInput.TabIndex = 3;
            launchStrengthInput.Value = new decimal(new int[] { 80, 0, 0, 0 });
            // 
            // FormVerletSimulation
            // 
            AutoScaleDimensions = new SizeF(20F, 48F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 856);
            Controls.Add(simulationView);
            Controls.Add(statusPanel);
            Name = "FormVerletSimulation";
            Text = "Verlet-simulering";
            WindowState = FormWindowState.Maximized;
            statusPanel.ResumeLayout(false);
            statusPanel.PerformLayout();
            launchStrengthLayout.ResumeLayout(false);
            launchStrengthLayout.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)launchStrengthInput).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private SimulationView simulationView;
        private Panel statusPanel;
        private BufferedLabel statusLabel;
        private TableLayoutPanel launchStrengthLayout;
        private Button openSceneButton;
        private Button defaultSceneButton;
        private Label launchStrengthLabel;
        private NumericUpDown launchStrengthInput;
    }
}

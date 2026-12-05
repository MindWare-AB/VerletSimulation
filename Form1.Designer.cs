namespace VerletSimulation
{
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
            statusPanel = new Panel();
            statusLabel = new Label();
            launchStrengthPanel = new FlowLayoutPanel();
            launchStrengthLabel = new Label();
            launchStrengthInput = new NumericUpDown();
            statusPanel.SuspendLayout();
            launchStrengthPanel.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)launchStrengthInput).BeginInit();
            SuspendLayout();
            //
            // simulationView
            //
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
            statusPanel.Controls.Add(launchStrengthPanel);
            statusPanel.Dock = DockStyle.Top;
            statusPanel.Location = new Point(0, 0);
            statusPanel.Name = "statusPanel";
            statusPanel.Size = new Size(800, 56);
            statusPanel.TabIndex = 1;
            //
            // statusLabel
            //
            statusLabel.Dock = DockStyle.Fill;
            statusLabel.ForeColor = Color.Gainsboro;
            statusLabel.Location = new Point(0, 0);
            statusLabel.Name = "statusLabel";
            statusLabel.Padding = new Padding(8, 0, 0, 0);
            statusLabel.Size = new Size(800, 56);
            statusLabel.TabIndex = 0;
            statusLabel.Text = "Fysiksteg: –";
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            //
            // launchStrengthPanel
            //
            launchStrengthPanel.AutoSize = true;
            launchStrengthPanel.Controls.Add(launchStrengthLabel);
            launchStrengthPanel.Controls.Add(launchStrengthInput);
            launchStrengthPanel.Dock = DockStyle.Right;
            launchStrengthPanel.Location = new Point(560, 0);
            launchStrengthPanel.Name = "launchStrengthPanel";
            launchStrengthPanel.Padding = new Padding(0, 16, 8, 0);
            launchStrengthPanel.Size = new Size(240, 56);
            launchStrengthPanel.TabIndex = 1;
            launchStrengthPanel.WrapContents = false;
            //
            // launchStrengthLabel
            //
            launchStrengthLabel.AutoSize = true;
            launchStrengthLabel.ForeColor = Color.Gainsboro;
            launchStrengthLabel.Margin = new Padding(3, 4, 3, 0);
            launchStrengthLabel.Name = "launchStrengthLabel";
            launchStrengthLabel.TabIndex = 0;
            launchStrengthLabel.Text = "Klickstyrka uppåt (m/s):";
            //
            // launchStrengthInput
            //
            launchStrengthInput.DecimalPlaces = 1;
            launchStrengthInput.Increment = 5m;
            launchStrengthInput.Maximum = 500m;
            launchStrengthInput.Minimum = 0m;
            launchStrengthInput.Name = "launchStrengthInput";
            launchStrengthInput.Size = new Size(70, 23);
            launchStrengthInput.TabIndex = 1;
            launchStrengthInput.Value = 80m;
            //
            // Form1
            //
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 856);
            Controls.Add(simulationView);
            Controls.Add(statusPanel);
            Name = "Form1";
            Text = "Verlet-simulering";
            WindowState = FormWindowState.Maximized;
            ((System.ComponentModel.ISupportInitialize)launchStrengthInput).EndInit();
            launchStrengthPanel.ResumeLayout(false);
            launchStrengthPanel.PerformLayout();
            statusPanel.ResumeLayout(false);
            statusPanel.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private SimulationView simulationView;
        private Panel statusPanel;
        private Label statusLabel;
        private FlowLayoutPanel launchStrengthPanel;
        private Label launchStrengthLabel;
        private NumericUpDown launchStrengthInput;
    }
}

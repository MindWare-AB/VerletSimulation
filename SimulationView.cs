using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace VerletSimulation
{
    /// <summary>
    /// Dubbelbuffrad kontroll som ritar en Simulation: skålen, bollarna och deras constraints.
    /// Den ritar bara; fysiken ligger i Simulation.
    /// </summary>
    public class SimulationView : UserControl
    {
        /// <summary>Simuleringen som ritas. Kan vara null, t.ex. i designern.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Simulation? Simulation { get; set; }

        public SimulationView()
        {
            // Dubbelbuffring och egen målning ger flimmerfri ritning.
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = Color.FromArgb(20, 20, 28);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Simulation == null) return;

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Verlets ritas bara som blå kantlinjer, utan fyllning.
            using var verletPen = new Pen(Color.DodgerBlue, 2f);
            foreach (var verlet in Simulation.Verlets.SelectMany(v => v.SelfAndDescendants()))
            {
                var rect = new RectangleF(verlet.X - verlet.Radius, verlet.Y - verlet.Radius, 2 * verlet.Radius, 2 * verlet.Radius);
                g.DrawEllipse(verletPen, rect);
            }

            // Constraints för fast avstånd ritas som röda linjer mellan mittpunkterna.
            using var constraintPen = new Pen(Color.Red, 2f);
            foreach (var constraint in Simulation.Constraints.OfType<DistanceConstraint>())
                g.DrawLine(constraintPen, constraint.A.X, constraint.A.Y, constraint.B.X, constraint.B.Y);
        }
    }
}

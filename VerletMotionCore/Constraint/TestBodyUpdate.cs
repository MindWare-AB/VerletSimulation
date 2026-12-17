using VerletCore;

namespace VerletMotionCore
{
    /// <summary>
    /// Räknar om en <see cref="TestBody"/> en gång i varje delsteg av simuleringen, så att den följer den Body som
    /// editeras medan testet går. Den ligger först bland simuleringens constraints, som en constraint, eftersom
    /// simuleringen inte har något annat sätt att göra något i varje delsteg: Solve anropas i varje varv, men bara det
    /// första varvet i ett delsteg räknar om, när tiden har gått fram. Den flyttar inget annat.
    /// </summary>
    public sealed class TestBodyUpdate(TestBody body, VerletSimulation.Simulation simulation) : Constraint(body, body)
    {
        private double _time = double.NaN;

        public override void Solve()
        {
            if (simulation.Time == _time) return;
            _time = simulation.Time;
            body.Update();
        }
    }
}

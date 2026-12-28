namespace VerletSimulation;

static class Program
{
    /// <summary>En scenfil kan ges som första argument; då öppnas den från start.</summary>
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new SimulationForm(args.FirstOrDefault()));
    }
}

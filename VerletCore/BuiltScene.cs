using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>Simuleringens Verlets och constraints för en scen.</summary>
    /// <param name="Verlets">Alla Verlets, i samma ordning som i scenen.</param>
    /// <param name="Constraints">Alla constraints, i samma ordning som i scenen.</param>
    /// <param name="Containers">Verlets som någon annan Verlet ska vara inuti; de ritas som genomskinliga behållare.</param>
    public record BuiltScene(List<Verlet> Verlets, List<Constraint> Constraints, HashSet<Verlet> Containers);
}

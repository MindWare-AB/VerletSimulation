using System.ComponentModel;

namespace VerletEditor
{
    /// <summary>
    /// Root i egenskapsfönstret: scenens översta nivå, som den sparas i filen (<see cref="SceneRoot.Of"/>). Inget går att ändra, eftersom
    /// allt räknas ut från det som ligger i den.
    /// </summary>
    public class RootProperties(Scene scene)
    {
        private SceneVerlet Root => SceneRoot.Of(scene);

        internal bool IsFor(Scene other) => ReferenceEquals(scene, other);

        [Category("Egenskaper"), DisplayName("Radie (m)")]
        [Description("Så stor att alla Verlets på översta nivån precis ryms. Räknas ut och går inte att ändra.")]
        public float Radius => Root.Radius;

        [Category("Egenskaper"), DisplayName("Massa (kg)")]
        [Description("Massan för alla Verlets på översta nivån tillsammans. Räknas ut och går inte att ändra.")]
        public float Mass => Root.Mass;

        [Category("Position"), DisplayName("x (m)")]
        [Description("Mittpunkten i meter. Räknas ut från innehållet och går inte att ändra.")]
        public float X => Root.X;

        [Category("Position"), DisplayName("y (m)")]
        [Description("Höjd i meter. Räknas ut från innehållet och går inte att ändra.")]
        public float Y => Root.Y;

        [Category("Position"), DisplayName("z (m)")]
        [Description("Djup i meter. Räknas ut från innehållet och går inte att ändra.")]
        public float Z => Root.Z;

        public override string ToString() => "Root";
    }
}

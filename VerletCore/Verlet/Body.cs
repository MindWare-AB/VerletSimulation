using System.Drawing;

namespace VerletCore
{
    /// <summary>
    /// En kropp: en Verlet som är en sammanhållen kropp i simuleringen, i stället för en enskild partikel.
    /// Basklass för kroppar, som <see cref="InnerBody"/> och <see cref="OuterBody"/>, som består av inre Verlets.
    ///
    /// En Body får aldrig ligga i en annan Body, direkt eller längre ner, med ett undantag: en InnerBody får ligga i
    /// en annan InnerBody. En OuterBody får alltså aldrig ligga i någon Body, och ingen Body får ligga i en OuterBody.
    /// En Verlet får däremot ligga i en annan Verlet och i en Body. Se <see cref="NestingError"/>.
    /// </summary>
    public class Body : Verlet
    {
        public Body(float x, float y, float z, float radius, float mass, Color color)
            : base(x, y, z, radius, mass, color)
        {
        }

        /// <summary>Regeln för kroppar i kroppar, som text att visa i ett felmeddelande.</summary>
        public const string NestingRule =
            "En Body får inte ligga i en annan Body, med ett undantag: en InnerBody får ligga i en annan InnerBody. " +
            "En OuterBody får aldrig ligga i någon Body, och ingen Body får ligga i en OuterBody. " +
            "En Verlet får ligga i en annan Verlet och i en Body.";

        /// <summary>
        /// Felmeddelandet om <paramref name="verlets"/> inte får ligga i en Body av typen <paramref name="container"/>,
        /// annars null. I en OuterBody får ingen Body ligga, på någon nivå, och i en InnerBody ingen OuterBody.
        /// </summary>
        public static string? NestingError(IEnumerable<Verlet> verlets, Type container)
        {
            var inside = verlets.SelectMany(v => v.SelfAndDescendants()).OfType<Body>();
            var bad = typeof(OuterBody).IsAssignableFrom(container) ? inside.FirstOrDefault() : inside.OfType<OuterBody>().FirstOrDefault();
            return bad == null ? null : $"En {bad.GetType().Name} kan inte ligga i en {container.Name}. {NestingRule}";
        }

        /// <summary>Kastar <see cref="ArgumentException"/> om <paramref name="verlets"/> inte får ligga i den här sortens Body.</summary>
        protected void EnsureAllowedInside(IEnumerable<Verlet> verlets, string paramName)
        {
            if (NestingError(verlets, GetType()) is { } error) throw new ArgumentException(error, paramName);
        }

        /// <summary>Kastar <see cref="InvalidOperationException"/> om något i kroppen inte får ligga i den, t.ex. om det har lagts till efteråt.</summary>
        protected void EnsureAllowedInside()
        {
            if (NestingError(Inner, GetType()) is { } error) throw new InvalidOperationException(error);
        }
    }
}

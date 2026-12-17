using System.Drawing;
using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// En kropp som består av inre Verlets, i <see cref="Verlet.Inner"/>. Kroppens läge följer de inre, se <see cref="Update"/>:
    /// <list type="bullet">
    /// <item>Radien är den minsta som omsluter alla inre Verlets, med deras radier medräknade.</item>
    /// <item>Positionen är medelpunkten i den minsta omslutande cirkeln, eller sfären om de inre inte ligger i samma plan.</item>
    /// <item>Hastigheten är medelvärdet av alla inre Verlets hastigheter.</item>
    /// </list>
    /// En inre Verlet får själv vara en InnerBody, som då räknas genom sina inre, rekursivt. En annan inre Verlet,
    /// även en med egna inre som en <see cref="Ball"/>, räknas som ett klot. En OuterBody får däremot inte ligga i
    /// kroppen, på någon nivå: se <see cref="Body"/> för vilka kroppar som får ligga i vilka.
    /// En InnerBody ritas alltid transparent, med blå färg: <see cref="Color"/> och <see cref="IsTransparent"/> går inte att ändra.
    /// </summary>
    public class InnerBody : Body
    {
        /// <summary>Färgen som en InnerBody alltid ritas med.</summary>
        public static readonly Color InnerBodyColor = Color.DodgerBlue;

        /// <summary>
        /// Skapar kroppen runt <paramref name="inner"/>. Massan blir de inre Verlets sammanlagda massa, och läget
        /// räknas direkt med <see cref="Update"/>.
        /// </summary>
        /// <exception cref="ArgumentException">Om någon inre Verlet är en OuterBody eller innehåller en.</exception>
        public InnerBody(IEnumerable<Verlet> inner) : base(0f, 0f, 0f, 0f, 0f, InnerBodyColor)
        {
            var list = inner.ToList();
            EnsureAllowedInside(list, nameof(inner));
            Inner.AddRange(list);
            Mass = InnerVerlets().Sum(v => v.Mass);
            Update();
        }

        /// <summary>Alltid blå: att sätta färgen gör ingenting.</summary>
        public override Color Color
        {
            get => InnerBodyColor;
            set { }
        }

        /// <summary>Alltid transparent: att sätta värdet gör ingenting.</summary>
        public override bool IsTransparent
        {
            get => true;
            set { }
        }

        /// <summary>
        /// De inre Verlets som kroppens läge räknas ur, var och en som ett klot: de i <see cref="Verlet.Inner"/> som inte
        /// själva är en InnerBody, och de i en inre InnerBody, rekursivt.
        /// </summary>
        public IEnumerable<Verlet> InnerVerlets()
        {
            foreach (var verlet in Inner)
            {
                if (verlet is InnerBody body)
                {
                    foreach (var inner in body.InnerVerlets()) yield return inner;
                }
                else
                {
                    yield return verlet;
                }
            }
        }

        /// <summary>
        /// Räknar om kroppens radie, position och hastighet ur de inre Verlets, och först de inre kroppar som är
        /// InnerBody, så att hela strukturen stämmer. Radien och positionen är den minsta
        /// sfär som omsluter dem med deras radier, se <see cref="EnclosingSphere"/>; ligger de i samma plan är det den
        /// minsta omslutande cirkeln. Hastigheten är medelvärdet av deras hastigheter. Förra positionen sätts till
        /// positionen, så att kroppen inte får en egen fart utöver de inres.
        ///
        /// Simuleringen räknar inte om kroppen av sig själv: anropa Update när de inre har flyttats, till exempel
        /// efter varje steg. Utan inre Verlets får kroppen radien 0 och hastigheten 0, och står kvar där den är.
        /// En subklass får räkna läget på ett annat sätt, se <see cref="TestBody"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">Om en OuterBody har lagts inuti kroppen.</exception>
        public virtual void Update()
        {
            EnsureAllowedInside();
            foreach (var verlet in Inner)
                if (verlet is InnerBody body) body.Update();

            var inner = InnerVerlets().ToList();
            if (inner.Count == 0)
            {
                Radius = 0f;
                Velocity = Vector3.Zero;
                return;
            }

            var (center, radius) = EnclosingSphere.Of(inner.Select(v => (v.Position, v.Radius)));
            Position = center;
            PreviousPosition = center;
            Radius = radius;
            Velocity = inner.Aggregate(Vector3.Zero, (sum, v) => sum + v.Velocity) / inner.Count;
        }
    }
}

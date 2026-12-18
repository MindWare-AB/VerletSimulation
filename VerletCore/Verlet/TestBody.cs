using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Den tillfälliga InnerBody som VerletEditors testfönster ställer kroppen i, i stället för en skål: en behållare runt
    /// den Body som editeras, <see cref="Edited"/>. Den ärver InnerBody men hoppar över dess uträkning, den minsta
    /// sfären runt de inre: <see cref="Update"/> sätter i stället alltid mittpunkten till den editerade Bodyns och
    /// radien till <see cref="Scale"/> gånger dess radie. Den har inga inre Verlets: den editerade Bodyns Verlets hålls
    /// inuti den med constraints, inte genom att ligga i den, så att den inte räknas om efter dem och inte bryter mot
    /// reglerna för kroppar i kroppar, även när den editerade Bodyn är en OuterBody. Den är tung, så att varken
    /// gravitationen eller constraints flyttar den; bara Update gör det. VerletEditor räknar den bara när den skapas,
    /// så den ligger still medan kroppen faller ner i den. Den sparas aldrig med scenen.
    /// </summary>
    public sealed class TestBody : InnerBody
    {
        /// <summary>
        /// Skapar en TestBody runt <paramref name="edited"/>, med <paramref name="scale"/> gånger dess radie, och räknar
        /// läget direkt med <see cref="Update"/>.
        /// </summary>
        public TestBody(Body edited, float scale) : base([])
        {
            Edited = edited;
            Scale = scale;
            Mass = edited.Mass;
            IsHeavy = true;
            Update();
        }

        /// <summary>
        /// Den Body som editeras, en InnerBody eller OuterBody runt Verletarna på översta nivån i editorns scen, som de
        /// ligger i testfönstrets simulering. Den ingår inte själv i simuleringen.
        /// </summary>
        public Body Edited { get; }

        /// <summary>Hur många gånger större radie TestBody har än <see cref="Edited"/>.</summary>
        public float Scale { get; }

        /// <summary>
        /// Räknar om den editerade Bodyn ur dess Verlets, och sätter sedan TestBodys mittpunkt till dess mittpunkt och
        /// radien till <see cref="Scale"/> gånger dess radie. InnerBodys uträkning, den minsta sfären runt de inre, görs
        /// inte. Förra positionen sätts till positionen och hastigheten till 0, så att TestBody inte får någon egen fart.
        /// </summary>
        public override void Update()
        {
            // Basklassens konstruktor anropar Update innan Edited har satts.
            if (Edited == null) return;
            switch (Edited)
            {
                case InnerBody inner: inner.Update(); break;
                case OuterBody outer: outer.Update(); break;
            }
            Position = Edited.Position;
            PreviousPosition = Position;
            Radius = Scale * Edited.Radius;
            Velocity = Vector3.Zero;
        }
    }
}

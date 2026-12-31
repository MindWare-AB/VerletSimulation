using System.Runtime.InteropServices;

namespace VerletCore
{
    /// <summary>
    /// Drag utan musknapp i en vy: medan Shift, Ctrl, Alt eller flera av dem hålls nere räcker det att flytta musen. Vyn avgör vad
    /// rörelsen gör.
    ///
    /// Tangenterna ska tryckas när muspekaren är i vyn. Hölls de redan nere när den kom dit, till exempel efter Ctrl-klick i trädet,
    /// eller har ett klick gjorts med dem, händer inget förrän de har släppts och tryckts igen. Skrivs text i ett fält händer inget.
    /// </summary>
    /// <param name="view">Vyn.</param>
    /// <param name="begin">Tangenterna och var musen är när de har tryckts: false om en rörelse inte ska göra något.</param>
    /// <param name="move">Musen har flyttats dit.</param>
    /// <param name="end">Rörelsen är slut. Kommer bara efter minst en <paramref name="move"/>.</param>
    /// <param name="keepMenuClosed">Alt har använts: menyraden ska inte aktiveras när den släpps.</param>
    public sealed class ModifierMove(Control view, Func<Keys, Point, bool> begin, Action<Point> move, Action end, Action keepMenuClosed)
    {
        private Keys _keys;          // tangenterna vid den senaste rörelsen
        private bool _spent = true;  // inget händer förrän andra tangenter trycks
        private bool _moving;
        private Point _start;

        private static Keys Held => Control.ModifierKeys & (Keys.Shift | Keys.Control | Keys.Alt);

        /// <summary>Musen har flyttats i vyn. True om rörelsen användes, så att vyn inte ska göra något mer med den.</summary>
        public bool MouseMove(MouseEventArgs e)
        {
            var keys = Held;
            if (e.Button != MouseButtons.None)
            {
                Stop();
                return false;
            }
            if (keys != _keys)
            {
                bool released = (_keys & ~keys) != 0; // resten av en kombination som håller på att släppas
                Stop();
                _keys = keys;
                _spent = keys == Keys.None || released || !MayStart() || !begin(keys, e.Location);
                _start = e.Location;
            }
            if (_spent) return false;

            if (!_moving)
            {
                int threshold = 4 * view.DeviceDpi / 96; // som för ett drag, så att en liten darrning inte räknas
                if (Math.Abs(e.X - _start.X) <= threshold && Math.Abs(e.Y - _start.Y) <= threshold) return false;
                _moving = true;
                view.Focus(); // så att det märks när tangenterna släpps
                if ((keys & Keys.Alt) != 0) keepMenuClosed();
            }
            move(e.Location);
            return true;
        }

        /// <summary>
        /// Avslutar en pågående rörelse, och ingen ny börjar med de tangenter som hålls nere nu: när en musknapp eller en annan
        /// tangent trycks, och när muspekaren kommer till vyn eller lämnar den.
        /// </summary>
        public void Stop()
        {
            _spent = true;
            _keys = Held;
            if (!_moving) return;
            _moving = false;
            end();
        }

        /// <summary>
        /// Avbryter en pågående rörelse, som <see cref="Stop"/> men utan att den räknas som klar. True om en pågick; då ställer vyn tillbaka
        /// det som den har ändrat.
        /// </summary>
        public bool Cancel()
        {
            bool moving = _moving;
            _moving = false;
            Stop();
            return moving;
        }

        /// <summary>En tangent har släppts i vyn.</summary>
        public void KeyUp()
        {
            if ((_keys & ~Held) != 0) Stop();
        }

        /// <summary>Om fönstret är aktivt och ingen text skrivs, där till exempel Shift ger stora bokstäver.</summary>
        private bool MayStart() =>
            view.FindForm() is { ContainsFocus: true } && Control.FromChildHandle(GetFocus()) is not (TextBoxBase or ComboBox);

        [DllImport("user32.dll")]
        private static extern IntPtr GetFocus();
    }
}

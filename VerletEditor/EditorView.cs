using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Från vilket håll scenen visas.</summary>
    public enum EditorView
    {
        /// <summary>Ovanifrån: x åt höger och z nedåt på skärmen.</summary>
        Top,
        /// <summary>Från sidan: x åt höger och y uppåt på skärmen.</summary>
        Side
    }
}

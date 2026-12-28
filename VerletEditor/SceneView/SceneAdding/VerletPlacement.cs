using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>En ny Verlet som placeras med nästa klick i SceneView.</summary>
    internal sealed class VerletPlacement
    {
        private readonly SceneView _owner;

        internal VerletPlacement(SceneView owner) => _owner = owner;

        // Pågående tillägg: en Verlet som placeras vid nästa klick, eller en constraint vars två Verlets klickas.
        internal bool _placingVerlet;

        // ---- Lägga till och ta bort ----

        /// <summary>Börjar lägga till en Verlet: nästa klick placerar den, och ett drag från punkten ger den dess storlek. Esc avbryter.</summary>
        public void BeginAddVerlet()
        {
            if (_owner.Scene == null) return;
            _owner.Adding.CancelPending();
            _placingVerlet = true;
            _owner.SetStatusMessage("Add Verlet: klicka där mitten ska ligga, och dra för att välja storlek. Esc avbryter.");
            _owner.Focus();
            _owner.Cursor = Cursors.Cross;
        }

        /// <summary>Placerar en ny Verlet med mitten vid klicket, markerar den och returnerar den.</summary>
        internal SceneVerlet? PlaceVerlet(Point screen)
        {
            if (_owner.Scene == null) return null;
            // Den dolda koordinaten tas från Verleten man klickar på eller inuti, t.ex. skålen,
            // annars från den markerade Verleten, annars 0.
            var reference = _owner.HitTester.VerletAt(screen) ?? _owner.Selection._selected as SceneVerlet;
            var hidden = reference?.Position ?? Vector3.Zero;

            var verlet = _owner.NewVerletFactory?.Invoke() ?? new SceneVerlet();
            verlet.Id = _owner.Scene.NextId();
            verlet.Position = _owner.Viewport.WithPlane(hidden, _owner.Viewport.ToPlane(screen));
            _owner.Scene.Verlets.Add(verlet);

            _placingVerlet = false;
            _owner.SetStatusMessage($"Verlet {verlet.Id} tillagd. Lägg till constraints med Constraint > Add.");
            _owner.Selection.Selected = verlet;
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
            return verlet;
        }
    }
}

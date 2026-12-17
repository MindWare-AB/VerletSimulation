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

        /// <summary>Börjar lägga till en Verlet: nästa klick placerar den. Esc avbryter.</summary>
        public void BeginAddVerlet()
        {
            if (_owner.Scene == null) return;
            // En ny Verlet läggs alltid i en Body; saknar scenen en behövs File > New Body > Inner eller Outer först.
            if (!_owner.RequireRootBody("Add Verlet")) return;
            _owner.Adding.CancelPending();
            _placingVerlet = true;
            _owner.SetStatusMessage("Add Verlet: klicka där den nya Verleten ska ligga. Esc avbryter.");
            _owner.Focus();
            _owner.Cursor = Cursors.Cross;
        }

        /// <summary>Placerar en ny Verlet vid klicket och markerar den.</summary>
        internal void PlaceVerlet(Point screen)
        {
            if (_owner.Scene == null) return;
            if (!_owner.RequireRootBody("Add Verlet"))
            {
                _placingVerlet = false;
                _owner.Cursor = Cursors.Default;
                return;
            }
            // Den dolda koordinaten tas från Verleten man klickar på eller inuti, t.ex. skålen,
            // annars från den markerade Verleten, annars 0.
            var reference = _owner.HitTester.VerletAt(screen) ?? _owner.Selection._selected as SceneVerlet;
            var hidden = reference?.Position ?? Vector3.Zero;

            var verlet = _owner.NewVerletFactory?.Invoke() ?? new SceneVerlet();
            verlet.Id = _owner.Scene.NextId();
            verlet.Position = _owner.Viewport.WithPlane(hidden, _owner.Viewport.ToPlane(screen));

            // En Verlet står aldrig fristående: den ingår i den markerade sammansatta Verleten eller Bodyn, annars i
            // scenens yttersta Body, som Verlets utan Parent ingår i. I en sammansatt Verlet eller en InnerBody hålls den
            // inuti med en constraint, som de importerade; en OuterBody har sina Verlets utanför sin cirkel. Är den nya
            // Verleten själv en Body och inte får ligga där, läggs den inte till, och ett felmeddelande visas.
            int verletsBefore = _owner.Scene.Verlets.Count, constraintsBefore = _owner.Scene.Constraints.Count;
            var composite = _owner.Selection._selected is SceneVerlet selected && _owner.Composites.CompositeIds().Contains(selected.Id) ? selected : null;
            verlet.Parent = composite?.Id;
            _owner.Scene.Verlets.Add(verlet);
            if (composite != null && SceneBodies.KindOf(_owner.Scene, composite) != SceneBodyKind.Outer)
                _owner.Scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Inside, A = verlet.Id, B = composite.Id });
            _placingVerlet = false;
            if (!_owner.KeepIfNestingAllowed(verletsBefore, constraintsBefore, "Add Verlet"))
            {
                _owner.Cursor = Cursors.Default;
                return;
            }

            _owner.SetStatusMessage(composite != null
                ? $"Verlet {verlet.Id} tillagd i Verlet {composite.Id}."
                : $"Verlet {verlet.Id} tillagd i scenens yttersta Body. Lägg till constraints med Constraint > Add.");
            // Den nya Verleten blir markerad, utom i en sammansatt Verlet, där den inte kan markeras; där förblir den sammansatta markerad.
            if (composite == null) _owner.Selection.Selected = verlet;
            _owner.Composites.ResetCompositePositions();
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }
    }
}

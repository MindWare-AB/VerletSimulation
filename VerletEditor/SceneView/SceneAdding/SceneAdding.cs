using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Pågående tillägg i SceneView: en ny Verlet som placeras med ett klick, eller en constraint vars Verlets klickas.</summary>
    internal sealed class SceneAdding
    {
        private readonly SceneView _owner;

        internal SceneAdding(SceneView owner) => _owner = owner;

        // ---- Delarna ----

        internal VerletPlacement Placement => _placement ??= new(_owner);
        private VerletPlacement? _placement;
        internal ConstraintPicking Picking => _picking ??= new(_owner);
        private ConstraintPicking? _picking;
        internal ConstraintRules Rules => _rules ??= new(_owner);
        private ConstraintRules? _rules;

        internal SideAdding Sides => _sides ??= new(_owner);
        private SideAdding? _sides;

        // ---- Vidare till delarna ----

        /// <inheritdoc cref="VerletPlacement.BeginAddVerlet"/>
        public void BeginAddVerlet() => Placement.BeginAddVerlet();

        /// <inheritdoc cref="VerletPlacement.PlaceVerlet"/>
        internal SceneVerlet? PlaceVerlet(Point screen) => Placement.PlaceVerlet(screen);

        /// <inheritdoc cref="ConstraintPicking.BeginAddConstraint"/>
        public void BeginAddConstraint(SceneConstraintType type) => Picking.BeginAddConstraint(type);

        /// <inheritdoc cref="ConstraintPicking.PickForConstraint"/>
        internal void PickForConstraint(SceneVerlet verlet, SceneConstraintType type) => Picking.PickForConstraint(verlet, type);

        /// <inheritdoc cref="ConstraintRules.DefaultAngleRange"/>
        public const float DefaultAngleRange = ConstraintRules.DefaultAngleRange;

        /// <summary>
        /// Avslutar ett pågående tillägg av en Verlet eller en constraint. För inuti och utanför
        /// behålls de constraints som redan lagts till, och statusraden säger hur många det blev.
        /// </summary>
        public void CancelPending()
        {
            if (!Placement._placingVerlet && Picking._pendingConstraint == null) return;
            string summary = Picking._pendingConstraint is { } type && Picking._pendingFirst != null && Picking._pendingAdded > 0
                ? $"{Picking._pendingAdded} constraints {SceneView.NameOf(type)} lades till mot Verlet {Picking._pendingFirst.Id}."
                : "";
            Placement._placingVerlet = false;
            Picking._pendingConstraint = null;
            Picking._pendingFirst = null;
            Picking._pendingAdded = 0;
            _owner.SetStatusMessage(summary);
            _owner.Invalidate();
        }
    }
}

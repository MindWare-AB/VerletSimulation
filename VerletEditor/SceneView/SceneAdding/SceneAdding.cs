using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Tillägg i SceneView: en ny Verlet som placeras med ett klick, constraints, ytor och volymer.</summary>
    internal sealed class SceneAdding
    {
        private readonly SceneView _owner;

        internal SceneAdding(SceneView owner) => _owner = owner;

        // ---- Delarna ----

        internal VerletPlacement Placement => _placement ??= new(_owner);
        private VerletPlacement? _placement;
        internal ConstraintAdding Constraints => _constraints ??= new(_owner);
        private ConstraintAdding? _constraints;
        internal ConstraintRules Rules => _rules ??= new(_owner);
        private ConstraintRules? _rules;

        internal FigureAdding Figures => _figures ??= new(_owner);
        private FigureAdding? _figures;

        // ---- Vidare till delarna ----

        /// <inheritdoc cref="VerletPlacement.BeginAddVerlet"/>
        public void BeginAddVerlet() => Placement.BeginAddVerlet();

        /// <inheritdoc cref="VerletPlacement.PlaceVerlet"/>
        internal SceneVerlet? PlaceVerlet(Point screen) => Placement.PlaceVerlet(screen);

        /// <inheritdoc cref="ConstraintAdding.AddConstraint"/>
        public void AddConstraint(SceneConstraintType type) => Constraints.AddConstraint(type);

        /// <inheritdoc cref="ConstraintRules.DefaultAngleRange"/>
        public const float DefaultAngleRange = ConstraintRules.DefaultAngleRange;

        /// <summary>Avbryter ett pågående tillägg av en Verlet.</summary>
        public void CancelPending()
        {
            if (!Placement._placingVerlet) return;
            Placement._placingVerlet = false;
            _owner.SetStatusMessage("");
            _owner.Invalidate();
        }
    }
}

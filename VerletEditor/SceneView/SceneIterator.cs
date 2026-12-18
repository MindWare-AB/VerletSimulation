using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Constraint > Iterate i SceneView: flyttar Verlets tills alla constraints är uppfyllda.</summary>
    internal sealed class SceneIterator
    {
        private readonly SceneView _owner;

        internal SceneIterator(SceneView owner) => _owner = owner;

        /// <summary>Standardvärdet för största antal varv i Iterate.</summary>
        public const int DefaultMaxIterations = 1000;

        /// <summary>Standardvärdet för toleransen i Iterate: 0,1 mm.</summary>
        public const float DefaultIterateTolerance = 0.0001f;

        /// <summary>Största antal varv för Iterate. Ändras under Constraint > Iterate Settings.</summary>
        public int MaxIterations { get; set; } = DefaultMaxIterations;

        /// <summary>
        /// Hur nära, i meter, varje constraint måste vara uppfylld för att Iterate ska räkna den som
        /// uppfylld. Ändras under Constraint > Iterate Settings.
        /// </summary>
        public float IterateTolerance { get; set; } = DefaultIterateTolerance;

        /// <summary>
        /// Constraint > Iterate: räknar ut radie och position för scenens kroppar, se <see cref="SceneBodies.Update"/>,
        /// och flyttar sedan Verlets upprepade gånger tills alla constraints är uppfyllda inom
        /// <see cref="IterateTolerance"/>. Varje varv löser alla constraints en gång, med samma constraint-klasser
        /// som simuleringen, men utan gravitation och utan rörelse mellan varven. Tunga Verlets flyttas inte,
        /// eftersom deras inversa massa är 0. Lyckas det skrivs de nya positionerna tillbaka till scenen, kropparna
        /// räknas ut igen ur de nya positionerna, och vyn ritas om. Är inte alla constraints uppfyllda när
        /// <see cref="MaxIterations"/> varv är nådda avbryts iterationen: scenen lämnas som den var, och ett
        /// felmeddelande med det största felet visas. Innehåller en OuterBody färre än tre Verlets visas ett
        /// felmeddelande, och inget räknas eller flyttas.
        /// </summary>
        public void IterateConstraints()
        {
            if (_owner.Scene == null) return;
            _owner.Adding.CancelPending();
            if (!UpdateBodies()) return;
            if (_owner.Scene.Constraints.Count == 0)
            {
                _owner.SetStatusMessage("Iterate: kropparnas radie och position är uträknade. Det finns inga constraints.");
                _owner.RaiseSceneChanged(EventArgs.Empty);
                _owner.RaiseSelectionChanged(EventArgs.Empty);
                _owner.Invalidate();
                return;
            }

            // Scenens yttersta Body finns inte bland scenens Verlets. Pekar någon constraint på den byggs den sist, som en
            // vanlig Verlet, så att den följer samma regler som en Body bland scenens Verlets: den flyttas av sina
            // constraints medan varven går, och räknas sedan om ur sina Verlets. Scenens Verlets har samma plats som förut.
            var source = _owner.Scene.RootBody is { } root && _owner.Scene.Constraints.Any(c => c.Involves(root.Id))
                ? new Scene { Verlets = [.. _owner.Scene.Verlets, root], Constraints = _owner.Scene.Constraints }
                : _owner.Scene;
            var built = SceneBuilder.Build(source);
            int rounds = 0;
            float worst = WorstError(built.Constraints, out _);
            while (worst > IterateTolerance && rounds < MaxIterations)
            {
                foreach (var c in built.Constraints) c.Solve();
                rounds++;
                worst = WorstError(built.Constraints, out _);
            }

            if (worst > IterateTolerance)
            {
                // Scenen lämnas som den var, även kropparna.
                foreach (var (body, position, radius) in _bodiesBefore) (body.Position, body.Radius) = (position, radius);
                _owner.Composites.ResetCompositePositions();

                WorstError(built.Constraints, out var worstConstraint);
                int index = worstConstraint != null ? built.Constraints.IndexOf(worstConstraint) : -1;
                var c = index >= 0 ? _owner.Scene.Constraints[index] : null;
                string which = c == null ? "" : c.Type == SceneConstraintType.Angle
                    ? $", i vinkeln vid Verlet {c.Joint} mellan Verlet {c.A} och {c.B}"
                    : $", i constraint {SceneView.NameOf(c.Type)} mellan Verlet {c.A} och {c.B}";
                _owner.SetStatusMessage($"Iterate avbröts: ingen lösning efter {MaxIterations} varv; största fel {FormatError(worst)}.");
                _owner.RaiseIterationFailed($"Ingen lösning hittades där alla constraints är uppfyllda.\n\n" +
                    $"Efter {MaxIterations:N0} varv är det största felet {FormatError(worst)}{which}. " +
                    $"Toleransen är {FormatError(IterateTolerance)}.\n\n" +
                    "Iterationen avbröts, och scenen har inte ändrats. Antalet varv och toleransen kan ändras under Constraint > Iterate Settings.");
                _owner.Invalidate();
                return;
            }

            // SceneBuilder bygger Verlets i samma ordning som scenen.
            int moved = 0;
            for (int i = 0; i < _owner.Scene.Verlets.Count; i++)
            {
                var target = _owner.Scene.Verlets[i];
                var position = built.Verlets[i].Position;
                if (target.Position == position) continue;
                target.Position = position;
                moved++;
            }

            SceneBodies.Update(_owner.Scene);

            _owner.SetStatusMessage(rounds == 0
                ? "Iterate: alla constraints var redan uppfyllda."
                : $"Iterate: alla constraints uppfyllda efter {rounds} varv. {moved} Verlets flyttades.");

            _owner.Composites.ResetCompositePositions(); // de inre har flyttats av sina constraints, inte med ringen
            _owner.Viewport.GrowToFit();
            _owner.RaiseSceneChanged(EventArgs.Empty); // kropparna kan ha ändrats även om inga Verlets flyttades
            _owner.RaiseSelectionChanged(EventArgs.Empty); // så att positionerna i egenskapsfönstret följer med
            _owner.Invalidate();
            _owner.Update(); // rita om direkt
        }

        /// <summary>
        /// Räknar ut radie och position för scenens kroppar, som <see cref="UpdateBodies"/>, men utan felmeddelande:
        /// går de inte att räkna ut, t.ex. för att en OuterBody har färre än tre Verlets, lämnas de som de var och
        /// felet returneras. Annars null. Används av File > Save Body, så att kropparna sparas där deras Verlets är.
        /// </summary>
        public string? UpdateBodiesIfValid()
        {
            if (_owner.Scene == null) return null;
            if (SceneBodies.Validate(_owner.Scene) is { } error) return error;
            SceneBodies.Update(_owner.Scene);
            _owner.Composites.ResetCompositePositions();
            _owner.Invalidate();
            return null;
        }

        // Kropparnas radie och position före senaste UpdateBodies, så att de kan återställas om Iterate misslyckas.
        private List<(SceneVerlet body, Vector3 position, float radius)> _bodiesBefore = [];

        /// <summary>
        /// Räknar ut radie och position för scenens kroppar, se <see cref="SceneBodies.Update"/>, som Iterate gör
        /// innan något annat. Innehåller en OuterBody färre än tre Verlets räknas inget ut: ett felmeddelande visas,
        /// och false returneras, så att Iterate inte körs.
        /// </summary>
        public bool UpdateBodies()
        {
            if (_owner.Scene == null) return false;
            if (SceneBodies.Validate(_owner.Scene) is { } error)
            {
                _owner.SetStatusMessage("Iterate kördes inte: en OuterBody har färre än tre Verlets.");
                _owner.RaiseIterationFailed(error + "\n\nIterate kördes inte. Lägg till Verlets i den, så att den har minst tre.");
                _owner.Invalidate();
                return false;
            }
            _bodiesBefore = SceneBodies.All(_owner.Scene).Select(b => (b, b.Position, b.Radius)).ToList();
            SceneBodies.Update(_owner.Scene);
            _owner.Composites.ResetCompositePositions(); // kropparna har flyttats till sina Verlets, inte tvärtom
            return true;
        }

        /// <summary>Ett fel i meter som text: i millimeter, eller i meter när det är stort.</summary>
        private static string FormatError(float meters) =>
            meters >= 1f ? $"{meters:0.###} m" : $"{meters * 1000f:0.###} mm";

        /// <summary>Det största felet i meter bland alla constraints, och vilken constraint det är.</summary>
        private static float WorstError(List<Constraint> constraints, out Constraint? worstConstraint)
        {
            float worst = 0f;
            worstConstraint = null;
            foreach (var c in constraints)
            {
                float d = Vector3.Distance(c.A.Position, c.B.Position);
                float error = c switch
                {
                    DistanceConstraint dc => MathF.Abs(d - dc.Distance),
                    // Vinkel: felet i grader som båglängd i meter vid den närmaste ändpunkten.
                    AngleConstraint ac => MathF.Max(ac.AngleError, MathF.Abs(ac.TwistError) * MathF.Sin(ac.Angle * MathF.PI / 180f)) * MathF.PI / 180f *
                        MathF.Min(Vector3.Distance(ac.A.Position, ac.Joint.Position), Vector3.Distance(ac.B.Position, ac.Joint.Position)),
                    InsideConstraint => MathF.Max(0f, d + c.A.Radius - c.B.Radius),
                    _ => MathF.Max(0f, c.A.Radius + c.B.Radius - d)
                };
                if (error > worst)
                {
                    worst = error;
                    worstConstraint = c;
                }
            }
            return worst;
        }
    }
}

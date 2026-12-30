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

        /// <summary>Om Iterate först ger alla fasta avstånd den längd som det är mellan deras Verlets, så att formen de har behålls. Ändras under Constraint > Iterate Settings.</summary>
        public bool ResetLengths { get; set; }

        /// <summary>Om Iterate först låser alla fasta avstånd, så att inget är olåst. Ändras under Constraint > Iterate Settings.</summary>
        public bool LockAll { get; set; }

        /// <summary>
        /// Constraint > Iterate: flyttar Verlets upprepade gånger tills alla constraints är uppfyllda inom
        /// <see cref="IterateTolerance"/>. Varje varv löser alla constraints en gång, med samma constraint-klasser
        /// som simuleringen, men utan gravitation och utan rörelse mellan varven. Tunga Verlets flyttas inte,
        /// eftersom deras inversa massa är 0. Lyckas det skrivs de nya positionerna tillbaka till scenen och vyn
        /// ritas om. Är inte alla constraints uppfyllda när <see cref="MaxIterations"/> varv är nådda avbryts
        /// iterationen: scenen lämnas som den var, och ett felmeddelande med det största felet visas.
        /// Flyttar en constraint en Verlet som har andra inuti sig följer de med, se <see cref="ContentsMovedBy"/>.
        /// Ett olåst fast avstånd (<see cref="SceneConstraint.Unlocked"/>) är inte med, utan får längden som det har när de andra är uppfyllda.
        /// </summary>
        public void IterateConstraints()
        {
            if (_owner.Scene == null || _owner.Scene.Constraints.Count == 0) return;
            _owner.Adding.CancelPending();

            // Kryssrutorna i Iterate Settings; hittas ingen lösning får avstånden tillbaka det de hade.
            var before = _owner.Scene.Constraints.Where(c => c.Type == SceneConstraintType.Distance).Select(c => (c, c.Distance, c.Unlocked)).ToList();
            int reset = 0, lockedNow = 0;
            foreach (var (c, distance, unlocked) in before)
            {
                if (LockAll && unlocked)
                {
                    c.Unlocked = false;
                    lockedNow++;
                }
                if (!ResetLengths || _owner.Scene.Find(c.A) is not { } a || _owner.Scene.Find(c.B) is not { } b) continue;
                float now = MathF.Max(0.01f, Vector3.Distance(a.Position, b.Position)); // samma minsta avstånd som Add > Fixed
                if (distance is { } old && MathF.Abs(old - now) < 1e-6f) continue;
                c.Distance = now;
                reset++;
            }

            var built = SceneBuilder.Build(_owner.Scene);
            var solved = built.Constraints.Where((_, i) => !IsUnlocked(_owner.Scene.Constraints[i])).ToList(); // samma ordning som scenen
            var contents = ContentsMovedBy(_owner.Scene, built);
            int rounds = 0;
            float worst = WorstError(solved, out _);
            while (worst > IterateTolerance && rounds < MaxIterations)
            {
                foreach (var c in solved)
                {
                    if (!contents.TryGetValue(c, out var carriers))
                    {
                        c.Solve();
                        continue;
                    }
                    var from = carriers.ConvertAll(p => p.Outer.Position);
                    c.Solve();
                    for (int i = 0; i < carriers.Count; i++)
                    {
                        var moved = carriers[i].Outer.Position - from[i];
                        if (moved == Vector3.Zero) continue;
                        foreach (var inner in carriers[i].Inner) inner.Position += moved;
                    }
                }
                rounds++;
                worst = WorstError(solved, out _);
            }

            if (worst > IterateTolerance)
            {
                foreach (var (constraint, distance, unlocked) in before) (constraint.Distance, constraint.Unlocked) = (distance, unlocked);
                WorstError(solved, out var worstConstraint);
                int index = worstConstraint != null ? built.Constraints.IndexOf(worstConstraint) : -1;
                var c = index >= 0 ? _owner.Scene.Constraints[index] : null;
                string which = c == null ? "" : c.Type == SceneConstraintType.Angle
                    ? $", i vinkeln vid Verlet {c.Joint} mellan Verlet {c.A} och {c.B}"
                    : c.Type == SceneConstraintType.Plane ? $", i avståndet mellan Verlet {c.A} och sidan med hörnen {string.Join(", ", c.Corners!)}"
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
            int movedCount = 0;
            for (int i = 0; i < _owner.Scene.Verlets.Count; i++)
            {
                var target = _owner.Scene.Verlets[i];
                var position = built.Verlets[i].Position;
                if (target.Position == position) continue;
                target.Position = position;
                movedCount++;
            }

            // De olåsta får längden som de har nu.
            int resized = 0;
            for (int i = 0; i < _owner.Scene.Constraints.Count; i++)
            {
                var c = _owner.Scene.Constraints[i];
                if (!IsUnlocked(c)) continue;
                float length = MathF.Max(0.001f, Vector3.Distance(built.Constraints[i].A.Position, built.Constraints[i].B.Position));
                if (c.Distance is float old && MathF.Abs(old - length) < 1e-6f) continue;
                c.Distance = length;
                resized++;
            }

            _owner.SetStatusMessage((rounds == 0
                ? "Iterate: alla constraints var redan uppfyllda."
                : $"Iterate: alla constraints uppfyllda efter {rounds} varv. {movedCount} Verlets flyttades.") +
                (reset > 0 ? $" {reset} avstånd fick först ny längd." : "") + (lockedNow > 0 ? $" {lockedNow} avstånd låstes." : "") +
                (resized > 0 ? $" {resized} olåsta avstånd fick ny längd." : ""));

            _owner.Composites.ResetCompositePositions(); // de inre har flyttats av sina constraints, inte med ringen
            _owner.Viewport.GrowToFit();
            if (movedCount > 0 || resized > 0 || reset > 0 || lockedNow > 0) _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.RaiseSelectionChanged(EventArgs.Empty); // så att positionerna i egenskapsfönstret följer med
            _owner.Invalidate();
            _owner.Update(); // rita om direkt
        }

        private static bool IsUnlocked(SceneConstraint c) => c.Unlocked && c.Type == SceneConstraintType.Distance;

        /// <summary>
        /// För varje constraint de av dess Verlets som har andra inuti sig, på alla nivåer, och som tar med sig dem när constrainten
        /// flyttar den: två bollar som skjuts isär flyttas då hela, i stället för att innehållet släpar efter och ska dras ikapp varv
        /// för varv. En constraint mellan en Verlet och något inuti den själv flyttar bara de två, och fasta Verlets följer aldrig med.
        /// </summary>
        private static Dictionary<Constraint, List<(Verlet Outer, List<Verlet> Inner)>> ContentsMovedBy(Scene scene, BuiltScene built)
        {
            var indexOf = scene.Verlets.Select((v, i) => (v.Id, i)).ToDictionary(p => p.Id, p => p.i);
            var direct = scene.Verlets.Where(v => v.Parent != null).Select(v => (Outer: v.Parent!.Value, Inner: v.Id))
                .Concat(scene.Constraints.Where(c => c.Type == SceneConstraintType.Inside).Select(c => (Outer: c.B, Inner: c.A)))
                .Where(p => indexOf.ContainsKey(p.Outer)).ToLookup(p => p.Outer, p => p.Inner);

            var within = new Dictionary<int, HashSet<int>>();
            HashSet<int> Within(int id)
            {
                if (within.TryGetValue(id, out var known)) return known;
                var all = new HashSet<int>();
                var next = new Stack<int>(direct[id]);
                while (next.TryPop(out int inner))
                    if (all.Add(inner))
                        foreach (int deeper in direct[inner]) next.Push(deeper);
                return within[id] = all;
            }

            var moved = new Dictionary<Constraint, List<(Verlet, List<Verlet>)>>(ReferenceEqualityComparer.Instance);
            for (int i = 0; i < scene.Constraints.Count; i++)
            {
                var c = scene.Constraints[i];
                if (c.Type == SceneConstraintType.Motion) continue;
                var ids = new HashSet<int>(c.Corners ?? []) { c.A, c.B };
                if (c.Joint is int joint) ids.Add(joint);
                var carriers = ids.Where(id => Within(id).Count > 0 && !Within(id).Overlaps(ids))
                    .Select(id => (built.Verlets[indexOf[id]], Within(id).Select(inner => built.Verlets[indexOf[inner]]).Where(v => v.InverseMass > 0f).ToList())).ToList();
                if (carriers.Count > 0) moved[built.Constraints[i]] = carriers;
            }
            return moved;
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
                    PlaneConstraint pc => MathF.Abs(pc.Error),
                    SceneOnlyConstraint => 0f, // en rörelse gör inget när scenen itereras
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

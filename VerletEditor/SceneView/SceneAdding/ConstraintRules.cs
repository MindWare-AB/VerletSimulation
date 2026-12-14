using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Reglerna för nya constraints i SceneView: om en constraint får läggas till, och att skapa den.</summary>
    internal sealed class ConstraintRules
    {
        private readonly SceneView _owner;

        internal ConstraintRules(SceneView owner) => _owner = owner;

        /// <summary>
        /// Lägger till en constraint för fast avstånd mellan varje par av markerade Verlets, med det
        /// avstånd de har nu. Par som redan har en sådan hoppas över. Markeringen behålls, så att de
        /// nya röda strecken syns även om fast avstånd är dolt under Visa constraints.
        /// </summary>
        internal void AddDistanceBetweenSelected()
        {
            if (_owner.Scene == null) return;
            var verlets = _owner.Selection._selectedVerlets.ToList();
            // Inga constraints alls om något par skulle gå mellan en inre Verlet och en Verlet utanför den.
            for (int i = 0; i < verlets.Count; i++)
                for (int j = i + 1; j < verlets.Count; j++)
                    if (CrossingProblem(verlets[i], verlets[j]) is { } crossing)
                    {
                        _owner.ReportError(crossing + " Ingen constraint fast avstånd skapades.");
                        return;
                    }

            int added = 0, skipped = 0;
            for (int i = 0; i < verlets.Count; i++)
                for (int j = i + 1; j < verlets.Count; j++)
                {
                    SceneVerlet a = verlets[i], b = verlets[j];
                    if (_owner.Scene.Constraints.Any(c => c.Type == SceneConstraintType.Distance && c.Connects(a.Id, b.Id)))
                    {
                        skipped++;
                        continue;
                    }
                    _owner.Scene.Constraints.Add(new SceneConstraint
                    {
                        Type = SceneConstraintType.Distance,
                        A = a.Id,
                        B = b.Id,
                        Distance = MathF.Max(0.01f, Vector3.Distance(a.Position, b.Position))
                    });
                    added++;
                }

            _owner.SetStatusMessage($"{added} constraints fast avstånd lades till mellan de {verlets.Count} markerade Verlets."
                + (skipped > 0 ? $" {skipped} par hade redan en och hoppades över." : ""));
            if (added > 0) _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        /// <summary>
        /// Hanterar ett klick på en Verlet medan en constraint läggs till. Fast avstånd gäller två
        /// Verlets och är klar efter det andra klicket. För inuti och utanför är den första Verleten
        /// den yttre, t.ex. skålen, och varje Verlet som klickas sedan får en egen constraint mot
        /// den, tills användaren avslutar med Esc eller Enter.
        /// </summary>
        /// <summary>
        /// Varför det inte får finnas en constraint mellan <paramref name="a"/> och <paramref name="b"/> för att
        /// den skulle gå mellan en inre Verlet i en sammansatt Verlet och en Verlet utanför den, eller null.
        /// Tillåtet är mellan Verlets på samma nivå, alltså i samma sammansatta Verlet eller båda utanför alla,
        /// och mellan en inre Verlet och dess egen sammansatta Verlet.
        /// </summary>
        internal string? CrossingProblem(SceneVerlet a, SceneVerlet b)
        {
            if (a.Parent == b.Parent || a.Parent == b.Id || b.Parent == a.Id) return null;
            // Den inre är den som ligger djupare; om båda är inre i olika sammansatta räcker den första.
            var inner = a.Parent != null && a.Parent != b.Id ? a : b;
            var other = ReferenceEquals(inner, a) ? b : a;
            var top = inner;
            for (int steps = 0; top.Parent is int parent && _owner.Scene!.Find(parent) is { } p && steps < _owner.Scene.Verlets.Count; steps++) top = p;
            return $"Verlet {inner.Id} ingår i den sammansatta Verleten {inner.Parent} och kan inte få en constraint mot Verlet {other.Id} utanför den. " +
                   $"Lägg constrainten mot den sammansatta Verleten {top.Id} i stället.";
        }

        /// <summary>Varför <paramref name="verlet"/> inte kan få en constraint av typen mot <paramref name="outer"/>, eller null.</summary>
        internal string? ProblemWith(SceneVerlet outer, SceneVerlet verlet, SceneConstraintType type)
        {
            if (CrossingProblem(outer, verlet) is { } crossing) return crossing;
            var between = _owner.Scene!.Constraints.Where(c => c.Connects(outer.Id, verlet.Id)).ToList();
            return between.Any(c => c.Type == type)
                    ? $"Verlet {verlet.Id} har redan en constraint {SceneView.NameOf(type)} mot Verlet {outer.Id}."
                : type == SceneConstraintType.Outside && between.Any(c => c.Type == SceneConstraintType.Inside)
                    ? $"Verlet {verlet.Id} och {outer.Id} har en constraint inuti och kan inte samtidigt vara utanför varandra."
                : type == SceneConstraintType.Inside && verlet.Radius >= outer.Radius
                    ? $"Verlet {verlet.Id} (radie {verlet.Radius:F2} m) får inte plats inuti Verlet {outer.Id} (radie {outer.Radius:F2} m)."
                : null;
        }

        /// <summary>
        /// Lägger till en constraint mellan <paramref name="outer"/> och <paramref name="verlet"/>. För inuti
        /// är <paramref name="verlet"/> A, inuti den yttre B, och en constraint utanför mellan dem tas bort.
        /// </summary>
        internal SceneConstraint AddConstraint(SceneVerlet outer, SceneVerlet verlet, SceneConstraintType type, out bool replacedOutside)
        {
            replacedOutside = type == SceneConstraintType.Inside &&
                _owner.Scene!.Constraints.RemoveAll(c => c.Type == SceneConstraintType.Outside && c.Connects(outer.Id, verlet.Id)) > 0;
            var constraint = type switch
            {
                // Fast avstånd: avståndet de har nu.
                SceneConstraintType.Distance => new SceneConstraint
                {
                    Type = type, A = outer.Id, B = verlet.Id,
                    Distance = MathF.Max(0.01f, Vector3.Distance(outer.Position, verlet.Position))
                },
                // Inuti: A ska vara inuti B, så den klickade är A och den yttre B.
                _ => new SceneConstraint { Type = type, A = verlet.Id, B = outer.Id }
            };
            _owner.Scene!.Constraints.Add(constraint);
            return constraint;
        }

        /// <summary>Om <paramref name="outer"/> helt omsluter <paramref name="inner"/> i 3D, med en liten marginal för avrundning.</summary>
        internal static bool EnclosesFully(SceneVerlet outer, SceneVerlet inner) =>
            !ReferenceEquals(outer, inner) &&
            Vector3.Distance(outer.Position, inner.Position) + inner.Radius <= outer.Radius + 1e-4f;

        /// <summary>Varför ingen av två Verlets kan vara inuti den andra.</summary>
        internal static string WhyNotEnclosing(SceneVerlet a, SceneVerlet b)
        {
            float d = Vector3.Distance(a.Position, b.Position);
            string how = d >= a.Radius + b.Radius ? "ligger utanför varandra" : "skär varandra";
            return $"Verlet {a.Id} och {b.Id} {how}: ingen av dem omsluter den andra helt, så ingen constraint inuti skapades.";
        }

        /// <summary>Standardintervallet för en ny vinkel: vinkeln den har nu, plus och minus så här många grader.</summary>
        public const float DefaultAngleRange = 30f;

        /// <summary>
        /// Lägger till en vinkel vid <paramref name="joint"/> mellan ändpunkterna <paramref name="a"/> och
        /// <paramref name="b"/>, med vinkeln de har nu plus och minus <see cref="DefaultAngleRange"/> grader som
        /// minsta och största vinkel. Returnerar den, eller null och varför inte.
        /// </summary>
        internal SceneConstraint? TryAddAngle(SceneVerlet a, SceneVerlet joint, SceneVerlet b, out string? problem)
        {
            problem = null;
            var three = new[] { a, joint, b };
            for (int i = 0; i < 3; i++)
                for (int k = i + 1; k < 3; k++)
                {
                    if (ReferenceEquals(three[i], three[k]))
                    {
                        problem = "En vinkel behöver tre olika Verlets.";
                        return null;
                    }
                    if (CrossingProblem(three[i], three[k]) is { } crossing)
                    {
                        problem = crossing + " Ingen vinkel skapades.";
                        return null;
                    }
                }
            if (_owner.Scene!.Constraints.Any(c => c.Type == SceneConstraintType.Angle && c.Joint == joint.Id && c.Connects(a.Id, b.Id)))
            {
                problem = $"Det finns redan en vinkel vid Verlet {joint.Id} mellan Verlet {a.Id} och {b.Id}.";
                return null;
            }
            float angle = AngleConstraint.AngleAt(a.Position, joint.Position, b.Position);
            if (float.IsNaN(angle))
            {
                problem = $"Verlet {(Vector3.Distance(a.Position, joint.Position) < 1e-6f ? a.Id : b.Id)} ligger på ledpunkten {joint.Id}, så det finns ingen vinkel att hålla.";
                return null;
            }
            var constraint = new SceneConstraint
            {
                Type = SceneConstraintType.Angle,
                A = a.Id,
                B = b.Id,
                Joint = joint.Id,
                MinAngle = MathF.Round(MathF.Max(0f, angle - DefaultAngleRange), 1),
                MaxAngle = MathF.Round(MathF.Min(180f, angle + DefaultAngleRange), 1)
            };
            _owner.Scene.Constraints.Add(constraint);
            _owner.SetStatusMessage($"Vinkel tillagd vid Verlet {joint.Id} mellan Verlet {a.Id} och {b.Id}: nu {angle:0.#}°, tillåtet {constraint.MinAngle:0.#}–{constraint.MaxAngle:0.#}°. Ändra gränserna i egenskapsfönstret.");
            _owner.RaiseSceneChanged(EventArgs.Empty);
            return constraint;
        }
    }
}

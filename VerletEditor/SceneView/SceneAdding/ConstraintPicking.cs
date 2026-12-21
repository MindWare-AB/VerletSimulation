using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Klickföljden när en constraint läggs till i SceneView: vilken typ, och vilka Verlets som redan är valda.</summary>
    internal sealed class ConstraintPicking
    {
        private readonly SceneView _owner;

        internal ConstraintPicking(SceneView owner) => _owner = owner;

        internal SceneConstraintType? _pendingConstraint;

        internal SceneVerlet? _pendingFirst;   // för inuti och utanför: den yttre, t.ex. skålen

        internal int _pendingAdded;            // hur många constraints som lagts till mot den yttre

        /// <summary>Börjar lägga till en constraint: användaren klickar sedan på två Verlets. Esc avbryter.</summary>
        public void BeginAddConstraint(SceneConstraintType type)
        {
            if (_owner.Scene == null) return;
            _owner.Adding.CancelPending();
            // Vinkel: exakt tre Verlets måste vara markerade, och den som markerades i mitten är ledpunkten.
            // Annars visas ett felmeddelande och ingen constraint skapas.
            if (type == SceneConstraintType.Angle)
            {
                var selected = _owner.Selection._selectedVerlets;
                if (selected.Count != 3)
                {
                    _owner.ReportError($"Markera exakt tre Verlets för en vinkel, inte {selected.Count}: en ändpunkt, ledpunkten och den andra ändpunkten, i den ordningen. Ingen vinkel skapades.");
                    return;
                }
                if (_owner.Adding.Rules.TryAddAngle(selected[0], selected[1], selected[2], out var problem) is { } added)
                    _owner.Selection.Selected = added;
                else
                    _owner.ReportError(problem!);
                _owner.Invalidate();
                return;
            }

            if (_owner.Scene.Verlets.Count < 2)
            {
                _owner.SetStatusMessage("Det behövs minst två Verlets för en constraint.");
                return;
            }

            // Fast avstånd med minst två markerade Verlets: en constraint mellan varje par, direkt.
            if (type == SceneConstraintType.Distance && _owner.Selection._selectedVerlets.Count >= 2)
            {
                _owner.Adding.Rules.AddDistanceBetweenSelected();
                return;
            }

            // Inuti med minst två markerade Verlets: den som helt omsluter de andra är den yttre, oavsett
            // i vilken ordning de markerades. Finns ingen sådan skapas ingenting.
            if (type == SceneConstraintType.Inside && _owner.Selection._selectedVerlets.Count >= 2)
            {
                var outer = _owner.Selection._selectedVerlets.FirstOrDefault(o => _owner.Selection._selectedVerlets.All(v => ReferenceEquals(v, o) || ConstraintRules.EnclosesFully(o, v)));
                if (outer == null)
                {
                    _owner.ReportError(_owner.Selection._selectedVerlets.Count == 2
                        ? ConstraintRules.WhyNotEnclosing(_owner.Selection._selectedVerlets[0], _owner.Selection._selectedVerlets[1])
                        : $"Ingen av de {_owner.Selection._selectedVerlets.Count} markerade Verlets omsluter alla de andra helt, så ingen constraint inuti skapades.");
                    return;
                }
                AddAgainst(outer, type);
                return;
            }

            // Utanför med minst två markerade Verlets: mot den som markerades först, direkt.
            if (type == SceneConstraintType.Outside && _owner.Selection._selectedVerlets.Count >= 2)
            {
                AddAgainst(_owner.Selection._selectedVerlets[0], type);
                return;
            }

            _pendingConstraint = type;
            _pendingAdded = 0;
            _owner.SetStatusMessage(type switch
            {
                SceneConstraintType.Distance => "Add constraint fast avstånd: klicka på första Verleten. Esc avbryter.",
                SceneConstraintType.Inside => "Add constraint inuti: klicka på en Verlet, och sedan på varje Verlet som den ska ligga inuti eller som ska ligga inuti den. Esc avbryter.",
                _ => $"Add constraint {SceneView.NameOf(type)}: klicka först på den yttre Verleten, t.ex. skålen. Esc avbryter."
            });
            _owner.Focus();
            _owner.Invalidate();
        }

        /// <summary>
        /// Constraint > Add > Inside eller Outside med minst två markerade Verlets: varje annan markerad
        /// Verlet får en constraint mot <paramref name="outer"/>, direkt. För inuti är den yttre den som
        /// omsluter de andra, och för utanför den som markerades först. De som inte går hoppas över, och
        /// statusraden säger hur många det blev.
        /// </summary>
        private void AddAgainst(SceneVerlet outer, SceneConstraintType type)
        {
            // Inga constraints alls om någon skulle gå mellan en inre Verlet och en Verlet utanför den.
            foreach (var verlet in _owner.Selection._selectedVerlets.Where(v => !ReferenceEquals(v, outer)))
                if (_owner.Adding.Rules.CrossingProblem(outer, verlet) is { } crossing)
                {
                    _owner.ReportError(crossing + $" Ingen constraint {SceneView.NameOf(type)} skapades.");
                    return;
                }

            int added = 0;
            var skipped = new List<string>();
            foreach (var verlet in _owner.Selection._selectedVerlets.Where(v => !ReferenceEquals(v, outer)))
            {
                if (_owner.Adding.Rules.ProblemWith(outer, verlet, type) is { } problem)
                {
                    skipped.Add(problem);
                    continue;
                }
                _owner.Adding.Rules.AddConstraint(outer, verlet, type, out _);
                added++;
            }

            string which = type == SceneConstraintType.Inside ? "som omsluter de andra" : "som markerades först";
            _owner.SetStatusMessage($"{added} constraints {SceneView.NameOf(type)} lades till mot Verlet {outer.Id}, {which}."
                + (skipped.Count == 0 ? "" : skipped.Count == 1 ? $" Hoppade över: {skipped[0]}" : $" {skipped.Count} hoppades över."));
            if (added > 0) _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        internal void PickForConstraint(SceneVerlet verlet, SceneConstraintType type)
        {
            if (_owner.Scene == null) return;
            if (_pendingFirst == null)
            {
                _pendingFirst = verlet;
                _owner.SetStatusMessage(type switch
                {
                    SceneConstraintType.Distance => $"Verlet {verlet.Id} vald: klicka på den andra Verleten. Esc avbryter.",
                    SceneConstraintType.Inside => $"Verlet {verlet.Id} vald: klicka på varje Verlet som den ska ligga inuti eller som ska ligga inuti den. Esc eller Enter avslutar.",
                    _ => $"Verlet {verlet.Id} är den yttre: klicka på varje Verlet som ska vara {SceneView.NameOf(type)} den. Esc eller Enter avslutar."
                });
                _owner.Invalidate();
                return;
            }

            var first = _pendingFirst;
            if (ReferenceEquals(first, verlet))
            {
                _owner.SetStatusMessage($"Verlet {verlet.Id} är redan vald. Klicka på en annan Verlet, eller Esc.");
                return;
            }

            // Inuti: den av de två som helt omsluter den andra är den yttre, oavsett vilken som klickades först.
            var outer = first;
            if (type == SceneConstraintType.Inside)
            {
                if (ConstraintRules.EnclosesFully(first, verlet)) outer = first;
                else if (ConstraintRules.EnclosesFully(verlet, first)) (outer, verlet) = (verlet, first);
                else
                {
                    _owner.ReportError(ConstraintRules.WhyNotEnclosing(first, verlet) + " Klicka på nästa Verlet, eller Esc/Enter för att avsluta.");
                    return;
                }
            }

            if (_owner.Adding.Rules.CrossingProblem(outer, verlet) is { } crossing)
            {
                _owner.ReportError(crossing + (type == SceneConstraintType.Distance
                    ? " Välj en annan Verlet, eller Esc."
                    : " Klicka på nästa Verlet, eller Esc/Enter för att avsluta."));
                return;
            }

            if (_owner.Adding.Rules.ProblemWith(outer, verlet, type) is { } problem)
            {
                _owner.SetStatusMessage(type == SceneConstraintType.Distance
                    ? $"{problem} Välj en annan Verlet, eller Esc."
                    : $"{problem} Klicka på nästa Verlet, eller Esc/Enter för att avsluta.");
                return;
            }

            var constraint = _owner.Adding.Rules.AddConstraint(outer, verlet, type, out bool replacedOutside);
            string replaced = replacedOutside ? " Constrainten utanför mellan dem togs bort." : "";
            _owner.RaiseSceneChanged(EventArgs.Empty);

            if (type == SceneConstraintType.Distance)
            {
                _pendingConstraint = null;
                _pendingFirst = null;
                _owner.SetStatusMessage($"Constraint fast avstånd tillagd mellan Verlet {outer.Id} och {verlet.Id}.");
                _owner.Selection.Selected = constraint;
            }
            else
            {
                // Fortsätt: nästa klick lägger till ännu en constraint mot samma yttre Verlet.
                _pendingAdded++;
                _owner.SetStatusMessage($"Verlet {verlet.Id} är nu {SceneView.NameOf(type)} Verlet {outer.Id} ({_pendingAdded} tillagda).{replaced} Klicka på nästa, eller Esc/Enter för att avsluta.");
            }
            _owner.Invalidate();
        }
    }
}

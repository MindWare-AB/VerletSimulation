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

        internal SceneVerlet? _pendingJoint;   // för vinkel: ledpunkten, den andra som klickades

        internal int _pendingAdded;            // hur många constraints som lagts till mot den yttre

        /// <summary>Börjar lägga till en constraint: användaren klickar sedan på två Verlets. Esc avbryter.</summary>
        public void BeginAddConstraint(SceneConstraintType type)
        {
            if (_owner.Scene == null) return;
            _owner.Adding.CancelPending();
            // Scenens yttersta Body räknas med, eftersom den kan ingå i constraints som en vanlig Verlet.
            if (_owner.Scene.Verlets.Count + (_owner.Scene.RootBody != null ? 1 : 0) < (type == SceneConstraintType.Angle ? 3 : 2))
            {
                _owner.SetStatusMessage(type == SceneConstraintType.Angle
                    ? "Det behövs minst tre Verlets för en vinkel."
                    : "Det behövs minst två Verlets för en constraint.");
                return;
            }

            // Vinkel med tre markerade Verlets: den som markerades i mitten är ledpunkten, direkt.
            if (type == SceneConstraintType.Angle && _owner.Selection._selectedVerlets.Count == 3)
            {
                if (_owner.Adding.Rules.TryAddAngle(_owner.Selection._selectedVerlets[0], _owner.Selection._selectedVerlets[1], _owner.Selection._selectedVerlets[2], out var problem) is { } added)
                    _owner.Selection.Selected = added;
                else
                    _owner.ReportError(problem!);
                _owner.Invalidate();
                return;
            }
            if (type == SceneConstraintType.Angle && _owner.Selection._selectedVerlets.Count > 3)
            {
                _owner.ReportError($"Markera exakt tre Verlets för en vinkel, inte {_owner.Selection._selectedVerlets.Count}: en ändpunkt, ledpunkten och den andra ändpunkten, i den ordningen.");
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
                SceneConstraintType.Angle => "Add constraint vinkel: klicka på den första ändpunkten, sedan på ledpunkten och sist på den andra ändpunkten. Esc avbryter.",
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

        /// <summary>
        /// Ett klick medan en vinkel läggs till: först den ena ändpunkten, sedan ledpunkten och sist den
        /// andra ändpunkten. Efter det tredje klicket läggs vinkeln till och markeras.
        /// </summary>
        private void PickForAngle(SceneVerlet verlet)
        {
            if (_pendingFirst == null)
            {
                _pendingFirst = verlet;
                _owner.SetStatusMessage($"Verlet {verlet.Id} är den första ändpunkten: klicka på ledpunkten. Esc avbryter.");
            }
            else if (_pendingJoint == null)
            {
                if (ReferenceEquals(verlet, _pendingFirst))
                {
                    _owner.SetStatusMessage($"Verlet {verlet.Id} är redan vald. Klicka på ledpunkten, eller Esc.");
                    return;
                }
                _pendingJoint = verlet;
                _owner.SetStatusMessage($"Verlet {verlet.Id} är ledpunkten: klicka på den andra ändpunkten. Esc avbryter.");
            }
            else
            {
                if (ReferenceEquals(verlet, _pendingFirst) || ReferenceEquals(verlet, _pendingJoint))
                {
                    _owner.SetStatusMessage($"Verlet {verlet.Id} är redan vald. Klicka på den andra ändpunkten, eller Esc.");
                    return;
                }
                if (_owner.Adding.Rules.TryAddAngle(_pendingFirst, _pendingJoint, verlet, out var problem) is { } added)
                {
                    string message = _owner.StatusMessage;
                    _pendingConstraint = null;
                    _pendingFirst = null;
                    _pendingJoint = null;
                    _owner.Selection.Selected = added;
                    _owner.SetStatusMessage(message);
                }
                else
                {
                    _owner.ReportError(problem! + " Klicka på en annan ändpunkt, eller Esc.");
                }
            }
            _owner.Invalidate();
        }

        internal void PickForConstraint(SceneVerlet verlet, SceneConstraintType type)
        {
            if (_owner.Scene == null) return;
            if (type == SceneConstraintType.Angle)
            {
                PickForAngle(verlet);
                return;
            }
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

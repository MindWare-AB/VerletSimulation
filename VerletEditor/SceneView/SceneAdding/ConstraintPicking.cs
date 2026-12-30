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

        /// <summary>
        /// Lägger till constraints mellan de markerade Verlets. Fast avstånd kräver minst två markerade och vinkel exakt tre, annars visas ett
        /// felmeddelande. För inuti och utanför med färre än två markerade klickar användaren sedan på Verletarna, och Esc avbryter.
        /// </summary>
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

            if (type == SceneConstraintType.Plane)
            {
                _owner.Adding.Rules.AddPlanesBetweenSelected();
                return;
            }

            if (_owner.Scene.Verlets.Count < 2)
            {
                _owner.SetStatusMessage("Det behövs minst två Verlets för en constraint.");
                return;
            }

            // Fast avstånd: en constraint mellan varje par av markerade Verlets, direkt. De väljs aldrig med klick efteråt, eftersom ett klick
            // på en inre Verlet då valde den yttre, med en röd ring runt den.
            if (type == SceneConstraintType.Distance)
            {
                if (_owner.Selection._selectedVerlets.Count < 2)
                {
                    _owner.ReportError("Markera minst två Verlets för ett fast avstånd, med Ctrl-klick i bilden eller trädet, och välj sedan Add > Fixed igen. " +
                        (_owner.Selection._selectedVerlets.Count == 1 ? $"Nu är bara Verlet {_owner.Selection._selectedVerlets[0].Id} markerad." : "Nu är ingen Verlet markerad.") + " Ingen constraint skapades.");
                    return;
                }
                _owner.Adding.Rules.AddDistanceBetweenSelected();
                return;
            }

            // Inuti med minst två markerade Verlets: den som helt omsluter de andra är den yttre, oavsett
            // i vilken ordning de markerades. Annars, och för en enda, är det föräldern i hierarkin.
            if (type == SceneConstraintType.Inside && _owner.Selection._selectedVerlets.Count >= 1)
            {
                var outer = _owner.Selection._selectedVerlets.Count < 2 ? null
                    : _owner.Selection._selectedVerlets.FirstOrDefault(o => _owner.Selection._selectedVerlets.All(v => ReferenceEquals(v, o)
                        || ConstraintRules.EnclosesFully(o, v) && _owner.Adding.Rules.CrossingProblem(o, v) == null));
                if (outer == null && PairsWithParents() is { } withParents)
                {
                    AddToPairs(withParents, type, "mot den Verlet som de ligger i enligt hierarkin");
                    return;
                }
                if (outer == null && _owner.Selection._selectedVerlets.Count >= 2)
                {
                    _owner.ReportError(_owner.Selection._selectedVerlets.Count == 2
                        ? ConstraintRules.WhyNotEnclosing(_owner.Selection._selectedVerlets[0], _owner.Selection._selectedVerlets[1])
                        : $"Ingen av de {_owner.Selection._selectedVerlets.Count} markerade Verlets omsluter alla de andra helt, så ingen constraint inuti skapades.");
                    return;
                }
                if (outer != null)
                {
                    var selected = _owner.Selection._selectedVerlets;
                    AddToPairs(selected.Where(v => !ReferenceEquals(v, outer)).Select(v => (outer, v)), type, $"mot Verlet {outer.Id}, som omsluter de andra");
                    return;
                }
            }

            // Utanför med minst två markerade Verlets: mellan varje par av dem, direkt, som för fast avstånd.
            if (type == SceneConstraintType.Outside && _owner.Selection._selectedVerlets.Count >= 2)
            {
                var selected = _owner.Selection._selectedVerlets;
                AddToPairs(selected.SelectMany((a, i) => selected.Skip(i + 1).Select(b => (a, b))), type, $"mellan de {selected.Count} markerade Verlets");
                return;
            }

            _pendingConstraint = type;
            _pendingAdded = 0;
            _owner.SetStatusMessage(type switch
            {
                SceneConstraintType.Inside => "Add constraint inuti: klicka på en Verlet, och sedan på varje Verlet som den ska ligga inuti eller som ska ligga inuti den. Esc avbryter.",
                _ => $"Add constraint {SceneView.NameOf(type)}: klicka först på den yttre Verleten, t.ex. skålen. Esc avbryter."
            });
            _owner.Focus();
            _owner.Invalidate();
        }

        /// <summary>
        /// Varje markerad Verlet och dess förälder, för en ny constraint inuti. En utan förälder får bara vara med om den själv är förälder
        /// till en annan markerad. Annars, eller om ingen har en förälder, null: då säger hierarkin inte vad som ska ligga i vad.
        /// </summary>
        private List<(SceneVerlet outer, SceneVerlet verlet)>? PairsWithParents()
        {
            var selected = _owner.Selection._selectedVerlets;
            var pairs = selected.Where(v => v.Parent != null).Select(v => (outer: _owner.Scene!.Find(v.Parent!.Value), verlet: v))
                .Where(p => p.outer != null).Select(p => (p.outer!, p.verlet)).ToList();
            var placed = pairs.SelectMany(p => new[] { p.Item1.Id, p.verlet.Id }).ToHashSet();
            return pairs.Count > 0 && selected.All(v => placed.Contains(v.Id)) ? pairs : null;
        }

        /// <summary>
        /// Constraint > Add > Inside eller Outside med minst två markerade Verlets: varje par får en constraint, direkt. För
        /// inuti är paren den som omsluter de andra och var och en av dem, eller föräldern i hierarkin och varje markerad, och för utanför alla par av markerade. De par som
        /// inte går hoppas över, och statusraden säger hur många det blev och <paramref name="where"/>.
        /// </summary>
        private void AddToPairs(IEnumerable<(SceneVerlet outer, SceneVerlet verlet)> between, SceneConstraintType type, string where)
        {
            var pairs = between.ToList();
            // Inga constraints alls om någon skulle gå mellan en inre Verlet och en Verlet utanför den.
            foreach (var (outer, verlet) in pairs)
                if (_owner.Adding.Rules.CrossingProblem(outer, verlet) is { } crossing)
                {
                    _owner.ReportError(crossing + $" Ingen constraint {SceneView.NameOf(type)} skapades.");
                    return;
                }

            int added = 0;
            var skipped = new List<string>();
            foreach (var (outer, verlet) in pairs)
            {
                if (_owner.Adding.Rules.ProblemWith(outer, verlet, type) is { } problem)
                {
                    skipped.Add(problem);
                    continue;
                }
                _owner.Adding.Rules.AddConstraint(outer, verlet, type, out _);
                added++;
            }

            _owner.SetStatusMessage($"{added} constraints {SceneView.NameOf(type)} lades till {where}."
                + (skipped.Count == 0 ? "" : skipped.Count == 1 ? $" Hoppade över: {skipped[0]}" : $" {skipped.Count} par hoppades över.")
                + (added > 0 && type == SceneConstraintType.Inside && pairs.Any(p => !ConstraintRules.EnclosesFully(p.outer, p.verlet)) ? " Alla ligger inte innanför än; Iterate flyttar in dem." : ""));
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
                _owner.ReportError(crossing + " Klicka på nästa Verlet, eller Esc/Enter för att avsluta.");
                return;
            }

            if (_owner.Adding.Rules.ProblemWith(outer, verlet, type) is { } problem)
            {
                _owner.SetStatusMessage($"{problem} Klicka på nästa Verlet, eller Esc/Enter för att avsluta.");
                return;
            }

            _owner.Adding.Rules.AddConstraint(outer, verlet, type, out bool replacedOutside);
            string replaced = replacedOutside ? " Constrainten utanför mellan dem togs bort." : "";
            _owner.RaiseSceneChanged(EventArgs.Empty);

            // Fortsätt: nästa klick lägger till ännu en constraint mot samma yttre Verlet.
            _pendingAdded++;
            _owner.SetStatusMessage($"Verlet {verlet.Id} är nu {SceneView.NameOf(type)} Verlet {outer.Id} ({_pendingAdded} tillagda).{replaced} Klicka på nästa, eller Esc/Enter för att avsluta.");
            _owner.Invalidate();
        }
    }
}

using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Constraint > Add i SceneView: väljer ut paren bland de markerade Verletarna och lägger till deras constraints.</summary>
    internal sealed class ConstraintAdding
    {
        private readonly SceneView _owner;

        internal ConstraintAdding(SceneView owner) => _owner = owner;

        /// <summary>
        /// Lägger till constraints mellan de markerade Verlets. Fast avstånd och utanför kräver minst två markerade och vinkel exakt tre, annars
        /// visas ett felmeddelande. Inuti gäller de markerade och den som de ligger i, eller med bara den yttre markerad allt som ligger direkt
        /// inuti den.
        /// </summary>
        public void AddConstraint(SceneConstraintType type)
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

            if (type is SceneConstraintType.Surface or SceneConstraintType.VolumeInside or SceneConstraintType.VolumeOutside)
            {
                _owner.Adding.Rules.AddToSelectedFigure(type);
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
            // i vilken ordning de markerades. Annars, och för en enda, är det föräldern i hierarkin. Ligger den enda inte i någon
            // är den själv den yttre, för allt som ligger direkt inuti den. De väljs aldrig med klick efteråt, som för fast avstånd.
            if (type == SceneConstraintType.Inside)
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
                if (_owner.Selection._selectedVerlets is [var only] && _owner.Scene.Verlets.Where(v => v.Parent == only.Id).ToList() is { Count: > 0 } contents)
                {
                    AddToPairs(contents.Select(v => (only, v)), type, $"mot Verlet {only.Id}, för allt som ligger direkt inuti den");
                    return;
                }
                _owner.ReportError("Markera de Verlets som ska ligga inuti, eller den yttre Verleten med något i sig, och välj sedan Add > Inside igen. " +
                    (_owner.Selection._selectedVerlets.Count == 1 ? $"Nu är bara Verlet {_owner.Selection._selectedVerlets[0].Id} markerad, och den är tom och ligger inte i någon annan." : "Nu är ingen Verlet markerad.") +
                    " Ingen constraint skapades.");
                return;
            }

            // Utanför: mellan varje par av markerade Verlets, som för fast avstånd.
            if (type == SceneConstraintType.Outside)
            {
                var selected = _owner.Selection._selectedVerlets;
                if (selected.Count < 2)
                {
                    _owner.ReportError("Markera minst två Verlets som ska hållas utanför varandra, med Ctrl-klick i bilden eller trädet, och välj sedan Add > Outside igen. " +
                        (selected.Count == 1 ? $"Nu är bara Verlet {selected[0].Id} markerad." : "Nu är ingen Verlet markerad.") + " Ingen constraint skapades.");
                    return;
                }
                AddToPairs(selected.SelectMany((a, i) => selected.Skip(i + 1).Select(b => (a, b))), type, $"mellan de {selected.Count} markerade Verlets");
            }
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
                _owner.Adding.Rules.AddConstraint(outer, verlet, type);
                added++;
            }

            _owner.SetStatusMessage($"{added} constraints {SceneView.NameOf(type)} lades till {where}."
                + (skipped.Count == 0 ? "" : skipped.Count == 1 ? $" Hoppade över: {skipped[0]}" : $" {skipped.Count} par hoppades över.")
                + (added > 0 && type == SceneConstraintType.Inside && pairs.Any(p => !ConstraintRules.EnclosesFully(p.outer, p.verlet)) ? " Alla ligger inte innanför än; Iterate flyttar in dem." : ""));
            if (added > 0)
            {
                _owner.RaiseSceneChanged(EventArgs.Empty);
                _owner.RaiseConstraintAdded(type);
            }
            _owner.Invalidate();
        }
    }
}

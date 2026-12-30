using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Markeringen i SceneView: vilka Verlets och constraints som är markerade och vilken av dem panelen visar.</summary>
    internal sealed class SceneSelection
    {
        private readonly SceneView _owner;

        internal SceneSelection(SceneView owner) => _owner = owner;

        /// <summary>
        /// Det markerade som panelen visar: en Verlet (SceneVerlet), en constraint (SceneConstraint) eller inget.
        /// När flera Verlets är markerade med Ctrl-klick är det den senast markerade. Att sätta
        /// Selected ersätter hela markeringen.
        /// </summary>
        public object? Selected
        {
            get => _selected;
            set => SetSelection(value is SceneVerlet v ? [v] : [], value is SceneConstraint c ? [c] : [], value);
        }

        internal object? _selected;

        /// <summary>Alla markerade Verlets, i den ordning de markerades.</summary>
        public IReadOnlyList<SceneVerlet> SelectedVerlets => _selectedVerlets;

        internal readonly List<SceneVerlet> _selectedVerlets = new();

        /// <summary>Alla markerade constraints, i den ordning de markerades.</summary>
        public IReadOnlyList<SceneConstraint> SelectedConstraints => _selectedConstraints;

        internal readonly List<SceneConstraint> _selectedConstraints = new();

        internal void SetSelection(List<SceneVerlet> verlets, List<SceneConstraint> constraints, object? primary)
        {
            if (ReferenceEquals(_selected, primary) && _selectedVerlets.SequenceEqual(verlets)
                && _selectedConstraints.SequenceEqual(constraints)) return;
            _selectedVerlets.Clear();
            _selectedVerlets.AddRange(verlets);
            _selectedConstraints.Clear();
            _selectedConstraints.AddRange(constraints);
            _selectedVerletIds.Clear();
            _selectedVerletIds.UnionWith(verlets.Select(v => v.Id));
            _selectedConstraintSet.Clear();
            _selectedConstraintSet.UnionWith(constraints);
            _selected = primary;
            _owner.Invalidate();
            _owner.RaiseSelectionChanged(EventArgs.Empty);
        }

        /// <summary>
        /// Ctrl-klick: lägger till en Verlet eller en constraint i markeringen, eller tar bort den om den
        /// redan är markerad. Det senast tillagda blir det som panelen visar.
        /// </summary>
        internal void ToggleSelected(object item)
        {
            var verlets = _selectedVerlets.ToList();
            var constraints = _selectedConstraints.ToList();
            bool added = item switch
            {
                SceneVerlet v => verlets.Remove(v) ? false : Add(verlets, v),
                SceneConstraint c => constraints.Remove(c) ? false : Add(constraints, c),
                _ => false
            };
            object? primary = added ? item
                : ReferenceEquals(_selected, item) ? (object?)constraints.LastOrDefault() ?? verlets.LastOrDefault()
                : _selected;
            SetSelection(verlets, constraints, primary);

            static bool Add<T>(List<T> list, T value) { list.Add(value); return true; }
        }

        /// <summary>Avmarkerar alla Verlets. Markerade constraints förblir markerade.</summary>
        public void DeselectAllVerlets()
        {
            _owner.Adding.CancelPending();
            var constraints = _selectedConstraints.ToList();
            SetSelection([], constraints, constraints.LastOrDefault());
        }

        /// <summary>Avmarkerar alla constraints. Markerade Verlets förblir markerade.</summary>
        public void DeselectAllConstraints()
        {
            _owner.Adding.CancelPending();
            var verlets = _selectedVerlets.ToList();
            SetSelection(verlets, [], verlets.LastOrDefault());
        }

        /// <summary>
        /// Markerar alla Verlets på nästa nivå, de som ligger direkt inuti de markerade (SceneComposites.DirectContentsOf), och behåller
        /// de markerade själva: med skålen markerad blir det den och bollarna, och en gång till ger också det som är i bollarna. Finns
        /// inget mer inuti, eller är ingen Verlet markerad, ändras inte markeringen, och statusraden säger varför.
        /// </summary>
        public void SelectAllVerlets()
        {
            if (_owner.Scene == null) return;
            _owner.Adding.CancelPending();
            if (NoVerletToSelectIn()) return;
            var next = SceneComposites.DirectContentsOf(_owner.Scene, _selectedVerletIds);
            var verlets = _owner.Scene.Verlets.Where(v => next.Contains(v.Id)).ToList();
            string where = SelectedName();
            if (verlets.Count == 0)
            {
                _owner.SetStatusMessage($"Select All: det finns inga fler Verlets inuti {where}.");
                return;
            }
            SetSelection([.. _selectedVerlets, .. verlets], [], verlets[^1]);
            _owner.SetStatusMessage($"{verlets.Count} Verlets till markerades, så nu är {_selectedVerlets.Count} markerade." +
                (SceneComposites.DirectContentsOf(_owner.Scene, _selectedVerletIds).Count > 0 ? " Select All igen tar med nästa nivå." : ""));
        }

        /// <summary>
        /// Markerar alla constraints inom de markerade Verlets: de där alla Verlets som ingår är markerade eller ligger inuti
        /// en markerad. En constraint mot något utanför, som inuti mot skålen när gubben är markerad, räknas inte.
        /// Markerade constraints ritas även om deras typ är dold. Till skillnad från <see cref="SelectAllVerlets"/> gäller det alla nivåer på en gång. Med en
        /// <paramref name="type"/> markeras bara constraints av den typen, för Constraint > Select.
        /// </summary>
        public void SelectAllConstraints(SceneConstraintType? type = null)
        {
            if (_owner.Scene == null) return;
            _owner.Adding.CancelPending();
            if (NoVerletToSelectIn()) return;
            var constraints = ConstraintsWithinSelected().Where(c => type == null || c.Type == type).ToList();
            string kind = type is { } t ? $"constraints ({SceneView.NameOf(t)})" : "constraints";
            string where = SelectedName();
            if (constraints.Count == 0)
            {
                _owner.SetStatusMessage($"Select: det finns inga {kind} inom {where}.");
                return;
            }
            SetSelection([], constraints, constraints[^1]);
            _owner.SetStatusMessage($"{constraints.Count} {kind} inom {where} markerade.");
        }

        /// <summary>Constraints där alla Verlets som ingår är markerade eller ligger inuti en markerad.</summary>
        internal IEnumerable<SceneConstraint> ConstraintsWithinSelected()
        {
            if (_owner.Scene == null || _selectedVerlets.Count == 0) return [];
            var scope = SceneComposites.ContentsOf(_owner.Scene, _selectedVerletIds);
            scope.UnionWith(_selectedVerletIds);
            return _owner.Scene.Constraints
                .Where(c => scope.Contains(c.A) && scope.Contains(c.B) && (c.Joint is not int joint || scope.Contains(joint)));
        }

        private bool NoVerletToSelectIn()
        {
            if (_selectedVerlets.Count > 0) return false;
            _owner.SetStatusMessage("Select: markera först den Verlet som det gäller.");
            return true;
        }

        private string SelectedName() => _selectedVerlets.Count == 1 ? $"Verlet {_selectedVerlets[0].Id}" : $"de {_selectedVerlets.Count} markerade Verlets";

        // Samma markering som mängder, så att det går snabbt att fråga även när tusentals är markerade.
        internal readonly HashSet<int> _selectedVerletIds = new();

        private readonly HashSet<SceneConstraint> _selectedConstraintSet = new(ReferenceEqualityComparer.Instance);

        /// <summary>De markerade Verletarna har fått nya id.</summary>
        internal void RefreshIds()
        {
            _selectedVerletIds.Clear();
            _selectedVerletIds.UnionWith(_selectedVerlets.Select(v => v.Id));
        }

        internal bool IsSelectedVerlet(int id) => _selectedVerletIds.Contains(id);

        internal bool IsSelectedConstraint(SceneConstraint constraint) => _selectedConstraintSet.Contains(constraint);
    }
}

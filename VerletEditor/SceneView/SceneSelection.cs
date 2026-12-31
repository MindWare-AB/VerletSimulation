using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Markeringen i SceneView: vilka Verlets, constraints, ytor och volymer som är markerade och vilken av dem panelen visar.</summary>
    internal sealed class SceneSelection
    {
        private readonly SceneView _owner;

        internal SceneSelection(SceneView owner) => _owner = owner;

        /// <summary>
        /// Root, scenens översta nivå (<see cref="SceneRoot.Of"/>), som <see cref="Selected"/> när den är markerad i trädet. Det är inte Verleten
        /// själv, så att inget som gäller markerade Verlets kan ändra eller ta bort den. Då är inga Verlets, constraints, ytor eller volymer markerade.
        /// </summary>
        public static readonly object Root = new();

        /// <summary>Om Root är vald: alltid när inget annat är markerat, så att Select All då gäller översta nivån.</summary>
        internal bool RootSelected => _selectedVerlets.Count == 0 && _selectedConstraints.Count == 0 && _selectedFigures.Count == 0;

        /// <summary>Om Root har markerats i trädet, så att egenskapsfönstret visar den och inte egenskaperna för nästa nya Verlet.</summary>
        internal bool RootShown => ReferenceEquals(_selected, Root);

        /// <summary>Id för Verletarna på översta nivån, de som ligger direkt i Root.</summary>
        private HashSet<int> TopLevel()
        {
            var ids = _owner.Scene!.Verlets.Select(v => v.Id).ToHashSet();
            return [.. _owner.Scene.Verlets.Where(v => v.Parent is not int parent || !ids.Contains(parent)).Select(v => v.Id)];
        }

        /// <summary>
        /// Det markerade som panelen visar: en Verlet (SceneVerlet), en constraint (SceneConstraint), en yta eller volym (SceneFigure) eller inget.
        /// När flera Verlets är markerade med Ctrl-klick är det den senast markerade. Att sätta
        /// Selected ersätter hela markeringen.
        /// </summary>
        public object? Selected
        {
            get => _selected;
            set => SetSelection(value is SceneVerlet v ? [v] : [], value is SceneConstraint c ? [c] : [], value, value is SceneFigure s ? [s] : []);
        }

        internal object? _selected;

        /// <summary>Alla markerade Verlets, i den ordning de markerades.</summary>
        public IReadOnlyList<SceneVerlet> SelectedVerlets => _selectedVerlets;

        internal readonly List<SceneVerlet> _selectedVerlets = new();

        /// <summary>Alla markerade constraints, i den ordning de markerades.</summary>
        public IReadOnlyList<SceneConstraint> SelectedConstraints => _selectedConstraints;

        internal readonly List<SceneConstraint> _selectedConstraints = new();

        /// <summary>Alla markerade ytor och volymer, i den ordning de markerades. De väljs med ett klick i bilden eller trädet, eller med menyerna Surface och Volume.</summary>
        public IReadOnlyList<SceneFigure> SelectedFigures => _selectedFigures;

        internal readonly List<SceneFigure> _selectedFigures = new();

        /// <summary>Byter hela markeringen. Utan <paramref name="figures"/> är ingen yta eller volym markerad efteråt.</summary>
        internal void SetSelection(List<SceneVerlet> verlets, List<SceneConstraint> constraints, object? primary, List<SceneFigure>? figures = null)
        {
            figures ??= [];
            if (ReferenceEquals(_selected, primary) && _selectedVerlets.SequenceEqual(verlets)
                && _selectedConstraints.SequenceEqual(constraints) && _selectedFigures.SequenceEqual(figures)) return;
            _selectedVerlets.Clear();
            _selectedVerlets.AddRange(verlets);
            _selectedConstraints.Clear();
            _selectedConstraints.AddRange(constraints);
            _selectedVerletIds.Clear();
            _selectedVerletIds.UnionWith(verlets.Select(v => v.Id));
            _selectedConstraintSet.Clear();
            _selectedConstraintSet.UnionWith(constraints);
            _selectedFigures.Clear();
            _selectedFigures.AddRange(figures);
            _selected = primary;
            _owner.Invalidate();
            _owner.RaiseSelectionChanged(EventArgs.Empty);
        }

        /// <summary>
        /// Ctrl-klick: lägger till en Verlet, en constraint, yta eller volym i markeringen, eller tar bort den om den
        /// redan är markerad. Det senast tillagda blir det som panelen visar.
        /// </summary>
        internal void ToggleSelected(object item)
        {
            var verlets = _selectedVerlets.ToList();
            var constraints = _selectedConstraints.ToList();
            var figures = _selectedFigures.ToList();
            bool added = item switch
            {
                SceneVerlet v => verlets.Remove(v) ? false : Add(verlets, v),
                SceneConstraint c => constraints.Remove(c) ? false : Add(constraints, c),
                SceneFigure s => figures.Remove(s) ? false : Add(figures, s),
                _ => false
            };
            object? primary = added ? item
                : ReferenceEquals(_selected, item) ? LastOf(verlets, constraints, figures)
                : _selected;
            SetSelection(verlets, constraints, primary, figures);

            static bool Add<T>(List<T> list, T value) { list.Add(value); return true; }
        }

        /// <summary>Det som panelen visar när det som den visade inte längre är markerat.</summary>
        internal static object? LastOf(IEnumerable<SceneVerlet> verlets, IEnumerable<SceneConstraint> constraints, IEnumerable<SceneFigure> figures) =>
            (object?)figures.LastOrDefault() ?? (object?)constraints.LastOrDefault() ?? verlets.LastOrDefault();

        /// <summary>Avmarkerar alla Verlets. Markerade constraints, ytor och volymer förblir markerade.</summary>
        public void DeselectAllVerlets()
        {
            _owner.Adding.CancelPending();
            SetSelection([], _selectedConstraints.ToList(), LastOf([], _selectedConstraints, _selectedFigures), _selectedFigures.ToList());
        }

        /// <summary>Avmarkerar alla constraints. Markerade Verlets, ytor och volymer förblir markerade.</summary>
        public void DeselectAllConstraints()
        {
            _owner.Adding.CancelPending();
            SetSelection(_selectedVerlets.ToList(), [], LastOf(_selectedVerlets, [], _selectedFigures), _selectedFigures.ToList());
        }

        /// <summary>Avmarkerar alla ytor, eller alla volymer om <paramref name="volumes"/> är sant. Allt annat förblir markerat.</summary>
        public void DeselectAllFigures(bool volumes)
        {
            _owner.Adding.CancelPending();
            var figures = _selectedFigures.Where(f => f.IsVolume != volumes).ToList();
            SetSelection(_selectedVerlets.ToList(), _selectedConstraints.ToList(), LastOf(_selectedVerlets, _selectedConstraints, figures), figures);
        }

        /// <summary>
        /// Markerar alla ytor, eller alla volymer om <paramref name="volumes"/> är sant, med alla hörn inom de markerade Verletarna, eller alla i
        /// scenen om ingen Verlet är markerad.
        /// </summary>
        public void SelectAllFigures(bool volumes)
        {
            if (_owner.Scene == null) return;
            _owner.Adding.CancelPending();
            var figures = _owner.Scene.Figures.Where(f => f.IsVolume == volumes).ToList();
            string where = "i scenen";
            if (_selectedVerlets.Count > 0)
            {
                where = $"inom {SelectedName()}";
                var scope = SceneComposites.ContentsOf(_owner.Scene, _selectedVerletIds);
                scope.UnionWith(_selectedVerletIds);
                figures.RemoveAll(s => !s.Corners.All(scope.Contains));
            }
            if (figures.Count == 0)
            {
                _owner.SetStatusMessage($"Select All: det finns ingen {(volumes ? "Volume" : "Surface")} {where}.");
                return;
            }
            SetSelection([], [], figures[^1], figures);
            _owner.SetStatusMessage($"{SceneFigure.Count(figures)} {where} markerade.");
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
            var next = RootSelected ? TopLevel() : SceneComposites.DirectContentsOf(_owner.Scene, _selectedVerletIds);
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
        /// Markerar alla constraints en nivå in i de markerade Verlets: de där alla Verlets som ingår är markerade eller ligger direkt
        /// inuti en markerad, som <see cref="SelectAllVerlets"/>. Med skålen markerad blir det bollarnas constraints mot skålen och mot
        /// varandra, men inte de inuti bollarna. En constraint mot något utanför, som inuti mot skålen när gubben är markerad, räknas inte.
        /// Markerade constraints ritas även om deras typ är dold. Med en <paramref name="type"/> markeras bara constraints av den typen, för Constraint > Select.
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

        /// <summary>Constraints där alla Verlets som ingår är markerade eller ligger direkt inuti en markerad.</summary>
        internal IEnumerable<SceneConstraint> ConstraintsWithinSelected()
        {
            if (_owner.Scene == null || (_selectedVerlets.Count == 0 && !RootSelected)) return [];
            var scope = RootSelected ? TopLevel() : SceneComposites.DirectContentsOf(_owner.Scene, _selectedVerletIds);
            scope.UnionWith(_selectedVerletIds);
            return _owner.Scene.Constraints
                .Where(c => scope.Contains(c.A) && scope.Contains(c.B) && (c.Joint is not int joint || scope.Contains(joint)) && (c.Corners == null || c.Corners.All(scope.Contains)));
        }

        private bool NoVerletToSelectIn()
        {
            if (_selectedVerlets.Count > 0 || RootSelected) return false;
            _owner.SetStatusMessage("Select: markera först den Verlet som det gäller, eller avmarkera allt med Esc för att välja Root.");
            return true;
        }

        private string SelectedName() => RootSelected ? "Root" : _selectedVerlets.Count == 1 ? $"Verlet {_selectedVerlets[0].Id}" : $"de {_selectedVerlets.Count} markerade Verlets";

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

        internal bool IsSelectedFigure(SceneFigure figure) => _selectedFigures.Contains(figure);

        /// <summary>Om en Verlet, constraint, yta eller volym är markerad.</summary>
        internal bool IsSelected(object? item) => item switch
        {
            SceneVerlet v => IsSelectedVerlet(v.Id),
            SceneConstraint c => IsSelectedConstraint(c),
            SceneFigure f => IsSelectedFigure(f),
            _ => false
        };
    }
}

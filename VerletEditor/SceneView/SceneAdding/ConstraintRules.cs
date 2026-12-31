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
        /// avstånd de har nu. Par som redan har en sådan hoppas över. Markeringen behålls. Skulle ett avstånd
        /// gå mellan en yttre Verlet och något inuti den varnas användaren först.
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

            if (!OuterDistancesConfirmed(verlets))
            {
                _owner.SetStatusMessage("Ingen constraint fast avstånd skapades.");
                return;
            }

            int added = 0, skipped = 0;
            for (int i = 0; i < verlets.Count; i++)
                for (int j = i + 1; j < verlets.Count; j++)
                {
                    SceneVerlet a = verlets[i], b = verlets[j];
                    if (HasDistance(a, b))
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
            if (added > 0)
            {
                _owner.RaiseSceneChanged(EventArgs.Empty);
                _owner.RaiseConstraintAdded(SceneConstraintType.Distance);
            }
            _owner.Invalidate();
        }

        private bool HasDistance(SceneVerlet a, SceneVerlet b) =>
            _owner.Scene!.Constraints.Any(c => c.Type == SceneConstraintType.Distance && c.Connects(a.Id, b.Id));

        /// <summary>
        /// Varnar när nya fasta avstånd skulle gå från en markerad yttre Verlets mitt till markerade Verlets inuti den. Det är tillåtet, men
        /// oftast är den yttre med av misstag efter Select All, och då går det sällan att uppfylla alla avstånd. False om användaren ångrar sig.
        /// </summary>
        private bool OuterDistancesConfirmed(List<SceneVerlet> verlets)
        {
            if (_owner.ConfirmOuterDistances == null) return true;
            var outer = new List<int>();
            int distances = 0;
            foreach (var v in verlets)
            {
                var contents = SceneComposites.ContentsOf(_owner.Scene!, [v.Id]);
                int toInner = verlets.Count(inner => !ReferenceEquals(inner, v) && contents.Contains(inner.Id) && !HasDistance(v, inner));
                if (toInner == 0) continue;
                outer.Add(v.Id);
                distances += toInner;
            }
            if (outer.Count == 0) return true;

            string names = $"Verlet {string.Join(", ", outer.Order())}";
            return _owner.ConfirmOuterDistances($"{names} är markerad{(outer.Count > 1 ? "e" : "")} tillsammans med Verlets som ligger inuti.\n\n" +
                $"Då skapas också {(distances == 1 ? "ett fast avstånd" : $"{distances} fasta avstånd")} från den yttres mittpunkt till de inre, " +
                "och då kan det bli omöjligt för Iterate att uppfylla alla.\n\n" +
                $"Vill du bara ha avstånd mellan de inre väljer du Avbryt, avmarkerar {names} med Ctrl-klick i trädet och väljer Add > Fixed igen.\n\n" +
                "Vill du skapa alla avstånden ändå?");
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
                : type == SceneConstraintType.Inside && verlet.Radius > outer.Radius + 1e-4f // lika stora går, med samma mitt
                    ? $"Verlet {verlet.Id} (radie {verlet.Radius:F2} m) får inte plats inuti Verlet {outer.Id} (radie {outer.Radius:F2} m)."
                : null;
        }

        /// <summary>
        /// Lägger till en constraint inuti eller utanför mellan <paramref name="outer"/> och <paramref name="verlet"/>. För inuti
        /// är <paramref name="verlet"/> A, inuti den yttre B, och en constraint utanför mellan dem tas bort.
        /// </summary>
        internal void AddConstraint(SceneVerlet outer, SceneVerlet verlet, SceneConstraintType type)
        {
            if (type == SceneConstraintType.Inside)
                _owner.Scene!.Constraints.RemoveAll(c => c.Type == SceneConstraintType.Outside && c.Connects(outer.Id, verlet.Id));
            _owner.Scene!.Constraints.Add(new SceneConstraint { Type = type, A = verlet.Id, B = outer.Id });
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

        /// <summary>
        /// Constraint > Add > Surface, Volume Inside och Volume Outside: med en yta eller volym och minst en Verlet markerade stannar varje Verlet
        /// mot den. Med två av dem markerade gäller det hörnen i den andra. De nya constraints markeras.
        /// </summary>
        internal void AddToSelectedFigure(SceneConstraintType type)
        {
            var scene = _owner.Scene!;
            var figures = _owner.Selection._selectedFigures;
            var verlets = _owner.Selection._selectedVerlets.ToList();
            const string None = " Ingen constraint skapades.";
            bool volume = type != SceneConstraintType.Surface, inside = type == SceneConstraintType.VolumeInside;
            var figure = figures.FirstOrDefault(f => f.IsVolume == volume);
            if (figure != null && figures.Count == 2 && verlets.Count == 0)
            {
                var other = figures.First(f => f != figure);
                if (other.Corners.Any(figure.Involves))
                {
                    _owner.ReportError($"{figure.Name} och {other.Name} har gemensamma hörn och kan inte {(inside ? "ligga i varandra" : "hållas isär")}." + None);
                    return;
                }
                verlets = [.. other.Corners.Select(id => scene.Find(id)!)];
            }
            else if (figure == null || figures.Count != 1 || verlets.Count == 0)
            {
                _owner.ReportError((volume
                    ? $"Markera en Volume och minst en Verlet som ska hållas {(inside ? "inuti" : "utanför")} den. De markeras i bilden eller trädet, med Ctrl-klick för flera."
                    : "Markera en Surface och minst en Verlet, eller en Surface och en annan Surface eller Volume som ska hållas isär. De markeras i bilden eller trädet, med Ctrl-klick för flera.") + None);
                return;
            }

            if (verlets.FirstOrDefault(v => figure.Involves(v.Id)) is { } corner)
            {
                _owner.ReportError($"Verlet {corner.Id} är ett hörn i {figure.Name}, så den kan inte {(inside ? "hållas inuti" : "stanna mot")} den." + None);
                return;
            }
            if (verlets.FirstOrDefault(v => SceneComposites.ContentsOf(scene, [v.Id]).Overlaps(figure.Corners)) is { } around)
            {
                _owner.ReportError($"{figure.Name} ligger inuti Verlet {around.Id}, så den kan inte {(inside ? "hållas inuti den" : "stanna mot den")}. Markera i stället den Verlet som ska studsa mot {figure.Name}." + None);
                return;
            }
            var corners = figure.Corners.Select(id => scene.Find(id)!).ToList();
            Vector3[] at = [.. corners.Select(c => c.Position)];
            float room = volume ? VolumeConstraint.Room(at) : 0f;
            if (volume ? room < 1e-4f : FigureShape.NormalOf(at[0], at[1], at[2]) == Vector3.Zero)
            {
                _owner.ReportError((volume ? $"Hörnen i {figure.Name} ligger i samma plan just nu, så den har ingen insida."
                    : $"Hörnen i {figure.Name} ligger på en rak linje just nu, så det finns ingen yta att stanna mot.") + None);
                return;
            }
            if (inside && verlets.FirstOrDefault(v => v.Radius > room) is { } large)
            {
                _owner.ReportError($"Verlet {large.Id} har radien {large.Radius:0.###} m och får inte plats i {figure.Name}, där det största klotet som ryms har radien {room:0.###} m." + None);
                return;
            }
            if (verlets.SelectMany(v => corners.Select(c => CrossingProblem(c, v))).FirstOrDefault(p => p != null) is { } crossing)
            {
                _owner.ReportError(crossing + None);
                return;
            }
            var opposite = inside ? SceneConstraintType.VolumeOutside : SceneConstraintType.VolumeInside;
            bool Has(SceneVerlet v, SceneConstraintType of) => scene.Constraints.Any(c => c.Type == of && c.A == v.Id && figure.Connects(c.Corners!));
            if (volume && verlets.FirstOrDefault(v => Has(v, opposite)) is { } both)
            {
                _owner.ReportError($"Verlet {both.Id} hålls redan {(inside ? "utanför" : "inuti")} {figure.Name} och kan inte vara både inuti och utanför." + None);
                return;
            }

            var added = verlets.Where(v => !Has(v, type))
                .Select(v => new SceneConstraint { Type = type, A = v.Id, B = figure.Corners[0], Corners = [.. figure.Corners] }).ToList();
            if (added.Count == 0)
            {
                _owner.ReportError($"Det finns redan en constraint {SceneView.NameOf(type)} mellan {figure.Name} och de markerade." + None);
                return;
            }
            scene.Constraints.AddRange(added);
            _owner.Selection.SetSelection([], added, added[^1]);
            var built = SceneBuilder.Build(scene).Constraints;
            bool wrong = built.Skip(built.Count - added.Count).OfType<TouchConstraint>().Any(c => c.Error > 1e-4f);
            string who = added.Count == 1 ? $"Verlet {added[0].A}" : $"{added.Count} Verlets";
            _owner.SetStatusMessage((inside ? $"{who} hålls nu inuti {figure.Name}." : $"{who} stannar nu mot {(volume ? "utsidan av " : "")}{figure.Name}.")
                + (!wrong ? "" : inside ? " Alla är inte helt inuti än; Iterate flyttar in dem." : " Alla är inte utanför än; Iterate flyttar ut dem."));
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.RaiseConstraintAdded(type);
            _owner.Invalidate();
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
            _owner.RaiseConstraintAdded(SceneConstraintType.Angle);
            return constraint;
        }
    }
}

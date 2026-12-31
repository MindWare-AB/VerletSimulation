using System.Numerics;

namespace VerletEditor
{
    /// <summary>Surface > Add och Volume > Add: en triangel mellan tre markerade Verlets, eller en tetraeder mellan fyra.</summary>
    internal sealed class FigureAdding
    {
        private readonly SceneView _owner;

        internal FigureAdding(SceneView owner) => _owner = owner;

        /// <summary>Så platt får en yta eller volym inte vara när den skapas, som andel av dess storlek.</summary>
        private const float Flat = 1e-3f;

        /// <summary>Lägger till en yta, eller en volym om <paramref name="volume"/> är sant, och markerar den, eller visar ett felmeddelande.</summary>
        internal void Add(bool volume)
        {
            if (_owner.Scene is not { } scene) return;
            _owner.Adding.CancelPending();
            // En markerad Verlet runt andra markerade, som efter Select All, är inget hörn.
            var selected = _owner.Selection._selectedVerlets;
            var outer = selected.Where(v => _owner.Composites.DescendantsOf([v]).Any(d => _owner.Selection.IsSelectedVerlet(d.Id))).ToHashSet();
            var corners = selected.Where(v => !outer.Contains(v)).ToList();
            if (corners.Count != (volume ? SceneFigure.VolumeCorners : SceneFigure.SurfaceCorners))
            {
                _owner.ReportError(WrongCount(scene, volume, corners.Count, outer));
                return;
            }
            if (scene.Figures.FirstOrDefault(f => f.Connects(corners.Select(v => v.Id))) is { } existing)
            {
                _owner.ReportError($"Det finns redan en {Kind(volume)} mellan de markerade Verletarna: {existing.Name}.");
                return;
            }

            var middle = MiddleOf(corners);
            float size = corners.Max(v => Vector3.Distance(v.Position, middle));
            if (volume ? !(Volume(corners) > Flat * size * size * size) : !(Area(corners) > Flat * size * size))
            {
                _owner.ReportError(volume ? "De fyra markerade Verletarna ligger i samma plan, så det blir ingen volym mellan dem. Flytta en av dem ut ur planet och välj Volume > Add igen."
                    : "De tre markerade Verletarna ligger på en rak linje, så det blir ingen yta mellan dem. Flytta en av dem och välj Surface > Add igen.");
                return;
            }

            var added = new SceneFigure { Corners = volume ? OrderedVolume(corners) : Clockwise(corners, OutwardOf(corners, middle, size)) };
            scene.Figures.Add(added);
            scene.NumberFigures();
            _owner.Selection.SetSelection([], [], added, [added]);
            string message = $"{added.Name} lades till. Välj en bild vid Texture i egenskapsfönstret.";
            var hidden = scene.HiddenInside();
            var hiding = added.Corners.Where(hidden.ContainsKey).Select(id => hidden[id]).Distinct().ToList();
            if (hiding.Count > 0) message += $" I 3D döljs den av Verlet {string.Join(", ", hiding)}; sätt dess egenskap Transparent till True för att se den.";
            _owner.SetStatusMessage(message);
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.RaiseFigureAdded(added);
            _owner.Invalidate();
        }

        private static string Kind(bool volume) => volume ? "Volume" : "Surface";

        /// <summary>Varför det inte blir någon yta eller volym av <paramref name="count"/> hörn, och vad man ska göra i stället.</summary>
        private static string WrongCount(Scene scene, bool volume, int count, HashSet<SceneVerlet> outer)
        {
            int needed = volume ? SceneFigure.VolumeCorners : SceneFigure.SurfaceCorners;
            string marked = count switch
            {
                _ when outer.Count > 0 => $"{count} av de {count + outer.Count} markerade Verletarna kan vara hörn",
                0 => "ingen Verlet är markerad",
                1 => "bara 1 Verlet är markerad",
                _ => $"{count} Verlets är markerade"
            };
            string text = volume ? $"Det går inte att skapa en Volume, eftersom {marked}. En Volume är en tetraeder med precis fyra hörn, och varje hörn är en Verlet."
                : $"Det går inte att skapa en Surface, eftersom {marked}. En Surface är en triangel med precis tre hörn, och varje hörn är en Verlet.";
            if (outer.Count > 0) text += $" Verlet {string.Join(" och ", outer.Select(v => v.Id))} räknas inte, eftersom {(outer.Count == 1 ? "den" : "de")} ligger runt andra markerade.";
            return text + (scene.Verlets.Count < needed
                ? $"\n\nScenen har för få Verlets. Lägg till fler med Verlet > Add New, så att det finns {needed} hörn."
                : $"\n\nMarkera {(volume ? "fyra" : "tre")} Verlets med Ctrl-klick, och välj {Kind(volume)} > Add igen.");
        }

        private static Vector3 MiddleOf(IReadOnlyCollection<SceneVerlet> verlets) =>
            verlets.Aggregate(Vector3.Zero, (sum, v) => sum + v.Position) / verlets.Count;

        /// <summary>Dubbla ytan mellan de tre första.</summary>
        private static float Area(List<SceneVerlet> c) => Vector3.Cross(c[1].Position - c[0].Position, c[2].Position - c[0].Position).Length();

        /// <summary>Sex gånger volymen mellan fyra.</summary>
        private static float Volume(List<SceneVerlet> c) =>
            MathF.Abs(Vector3.Dot(Vector3.Cross(c[1].Position - c[0].Position, c[2].Position - c[0].Position), c[3].Position - c[0].Position));

        /// <summary>
        /// Ytans riktning utåt: bort från mitten av det som ligger i samma Verlet, eller mot den som tittar om det inte finns något sådant.
        /// </summary>
        private Vector3 OutwardOf(List<SceneVerlet> corners, Vector3 middle, float size)
        {
            var normal = FigureShape.NormalOf(corners[0].Position, corners[1].Position, corners[2].Position);
            var siblings = corners.Select(v => v.Parent).Distinct().Count() == 1 && corners[0].Parent is int parent
                ? _owner.Scene!.Verlets.Where(v => v.Parent == parent).ToList() : corners;
            float outward = Vector3.Dot(normal, middle - MiddleOf(siblings));
            if (MathF.Abs(outward) < 0.01f * size) outward = _owner.Viewport.NearDepth(normal) - _owner.Viewport.NearDepth(Vector3.Zero);
            return outward < 0f ? -normal : normal;
        }

        /// <summary>
        /// Tre hörn medurs, sedda från utsidan, dit <paramref name="normal"/> pekar. Det första är det översta i scenen, och på en vågrät yta det
        /// som är längst bort från den som ser den från sidan.
        /// </summary>
        private static List<int> Clockwise(List<SceneVerlet> corners, Vector3 normal)
        {
            var up = MathF.Abs(normal.Y) < 0.9f ? Vector3.UnitY : normal.Y > 0f ? -Vector3.UnitZ : Vector3.UnitZ;
            var top = corners.MaxBy(v => Vector3.Dot(v.Position, up))!;
            var rest = corners.Where(v => v != top).ToList();
            if (Vector3.Dot(FigureShape.NormalOf(top.Position, rest[0].Position, rest[1].Position), normal) < 0f) rest.Reverse();
            return [top.Id, rest[0].Id, rest[1].Id];
        }

        /// <summary>Fyra hörn i den ordning som <see cref="SceneFigure.Corners"/> har, med det översta först.</summary>
        private static List<int> OrderedVolume(List<SceneVerlet> corners)
        {
            var top = corners.MaxBy(v => v.Position.Y)!;
            var rest = corners.Where(v => v != top).ToList();
            var normal = FigureShape.NormalOf(top.Position, rest[0].Position, rest[1].Position);
            if (Vector3.Dot(normal, top.Position - rest[2].Position) < 0f) (rest[0], rest[1]) = (rest[1], rest[0]);
            return [top.Id, .. rest.Select(v => v.Id)];
        }
    }
}

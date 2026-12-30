using System.Numerics;

namespace VerletEditor
{
    /// <summary>
    /// Side > Add: nya sidor mellan de markerade Verletarna. Fyra Verlets ger en sida. Fler än fyra, som kubens åtta hörn, ger en sida
    /// för varje plan yta med fyra hörn runt om dem.
    /// </summary>
    internal sealed class SideAdding
    {
        private readonly SceneView _owner;

        internal SideAdding(SceneView owner) => _owner = owner;

        /// <summary>Så många hörn kan markeras på en gång; tiden växer snabbt med antalet.</summary>
        private const int MaxCorners = 100;

        /// <summary>Lägger till sidorna och markerar dem, så att de kan få en textur på en gång, eller visar ett felmeddelande.</summary>
        internal void AddSides()
        {
            if (_owner.Scene is not { } scene) return;
            _owner.Adding.CancelPending();
            // En markerad Verlet runt andra markerade, som efter Select All, är inget hörn.
            var selected = _owner.Selection._selectedVerlets;
            var outer = selected.Where(v => _owner.Composites.DescendantsOf([v]).Any(d => _owner.Selection.IsSelectedVerlet(d.Id))).ToHashSet();
            var corners = selected.Where(v => !outer.Contains(v)).ToList();
            if (corners.Count < SceneSide.CornerCount)
            {
                _owner.ReportError($"En sida behöver {SceneSide.CornerCount} Verlets som hörn, och {corners.Count} är markerade. Markera hörnen med Ctrl-klick och välj Side > Add igen.");
                return;
            }
            if (corners.Count > MaxCorners)
            {
                _owner.ReportError($"{corners.Count} Verlets är för många på en gång. Markera högst {MaxCorners}.");
                return;
            }

            var faces = corners.Count == SceneSide.CornerCount ? OneFace(corners) : Faces(corners);
            if (faces.Count == 0)
            {
                _owner.ReportError(corners.Count == SceneSide.CornerCount
                    ? "De markerade Verletarna ligger på en rak linje, så det blir ingen yta mellan dem."
                    : $"Bland de {corners.Count} markerade Verletarna finns ingen plan yta med precis {SceneSide.CornerCount} hörn. Markera de {SceneSide.CornerCount} hörnen till en sida i taget.");
                return;
            }
            var added = faces.Where(f => !scene.Sides.Any(s => s.Connects(f))).Select(f => new SceneSide { Corners = f }).ToList();
            if (added.Count == 0)
            {
                _owner.ReportError(faces.Count == 1 ? "Det finns redan en sida mellan de markerade Verletarna." : "Alla sidor mellan de markerade Verletarna finns redan.");
                return;
            }

            scene.Sides.AddRange(added);
            scene.NumberSides();
            _owner.Selection.SetSelection([], [], added[^1], added);
            string message = added.Count == 1 ? $"Sida {added[0].Id} lades till." : $"{added.Count} sidor lades till.";
            message += " Välj en bild vid Texture i egenskapsfönstret.";
            var hidden = scene.HiddenInside();
            var hiding = added.SelectMany(s => s.Corners).Where(hidden.ContainsKey).Select(id => hidden[id]).Distinct().ToList();
            if (hiding.Count > 0)
                message += $" I 3D döljs {(added.Count == 1 ? "den" : "de")} av Verlet {string.Join(", ", hiding)}; sätt dess egenskap Transparent till True för att se {(added.Count == 1 ? "den" : "dem")}.";
            _owner.SetStatusMessage(message);
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }

        private static Vector3 MiddleOf(IReadOnlyCollection<SceneVerlet> verlets) =>
            verlets.Aggregate(Vector3.Zero, (sum, v) => sum + v.Position) / verlets.Count;

        /// <summary>
        /// Sidan mellan fyra Verlets. Utsidan är bort från mitten av det som ligger i samma Verlet, som de andra hörnen i en kub, eller mot
        /// den som tittar om det inte finns något sådant.
        /// </summary>
        private List<List<int>> OneFace(List<SceneVerlet> corners)
        {
            var normal = Vector3.Zero;
            for (int i = 0; i < 4; i++)
                for (int j = i + 1; j < 4; j++)
                    for (int k = j + 1; k < 4; k++)
                    {
                        var n = Vector3.Cross(corners[j].Position - corners[i].Position, corners[k].Position - corners[i].Position);
                        if (n.Length() > normal.Length()) normal = n;
                    }
            var middle = MiddleOf(corners);
            float size = corners.Max(v => Vector3.Distance(v.Position, middle));
            if (!(normal.Length() > 1e-4f * size * size)) return [];
            normal = Vector3.Normalize(normal);
            var siblings = corners.Select(v => v.Parent).Distinct().Count() == 1 && corners[0].Parent is int parent
                ? _owner.Scene!.Verlets.Where(v => v.Parent == parent).ToList() : corners;
            float outward = Vector3.Dot(normal, middle - MiddleOf(siblings));
            if (MathF.Abs(outward) < 0.01f * size) outward = _owner.Viewport.NearDepth(normal) - _owner.Viewport.NearDepth(Vector3.Zero);
            return [Ordered(corners, outward < 0f ? -normal : normal)];
        }

        /// <summary>De plana ytorna runt <paramref name="corners"/> som har precis fyra hörn: där alla andra ligger på samma sida om planet.</summary>
        private static List<List<int>> Faces(List<SceneVerlet> corners)
        {
            var faces = new List<List<int>>();
            var found = new HashSet<string>();
            var middle = MiddleOf(corners);
            float size = corners.Max(v => Vector3.Distance(v.Position, middle)), tolerance = 0.02f * size;
            for (int i = 0; i < corners.Count; i++)
                for (int j = i + 1; j < corners.Count; j++)
                    for (int k = j + 1; k < corners.Count; k++)
                    {
                        var at = corners[i].Position;
                        var normal = Vector3.Cross(corners[j].Position - at, corners[k].Position - at);
                        if (!(normal.Length() > 1e-3f * size * size)) continue;
                        normal = Vector3.Normalize(normal);
                        var distances = corners.Select(v => Vector3.Dot(v.Position - at, normal)).ToList();
                        bool above = distances.Any(d => d > tolerance), below = distances.Any(d => d < -tolerance);
                        if (above == below) continue; // på båda sidor, eller ligger alla i planet
                        var face = corners.Where((_, n) => MathF.Abs(distances[n]) <= tolerance).ToList();
                        if (face.Count != SceneSide.CornerCount || !found.Add(string.Join(",", face.Select(v => v.Id).Order()))) continue;
                        faces.Add(Ordered(face, above ? -normal : normal));
                    }
            return faces;
        }

        /// <summary>
        /// Hörnen i den ordning som <see cref="SceneSide.Corners"/> har, sedda från utsidan, dit <paramref name="normal"/> pekar. Bildens överkant är uppåt i
        /// scenen, och på en vågrät yta bort från den som ser den från sidan.
        /// </summary>
        private static List<int> Ordered(List<SceneVerlet> corners, Vector3 normal)
        {
            var up = MathF.Abs(normal.Y) < 0.9f ? Vector3.UnitY : normal.Y > 0f ? -Vector3.UnitZ : Vector3.UnitZ;
            up = Vector3.Normalize(up - normal * Vector3.Dot(up, normal));
            var right = Vector3.Cross(up, normal);
            var middle = MiddleOf(corners);
            var around = corners.OrderByDescending(v => MathF.Atan2(Vector3.Dot(v.Position - middle, up), Vector3.Dot(v.Position - middle, right))).ToList();
            int first = Enumerable.Range(0, around.Count).MaxBy(i => Vector3.Dot(around[i].Position - middle, up - right));
            return [.. around.Skip(first).Concat(around.Take(first)).Select(v => v.Id)];
        }
    }
}

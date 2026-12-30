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

        /// <summary>Så långt från planet får ett hörn ligga, som andel av avståndet från sidans mitt till det yttersta hörnet.</summary>
        private const float PlaneTolerance = 0.02f;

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
                _owner.ReportError(TooFew(scene, corners.Count, outer));
                return;
            }
            if (corners.Count > MaxCorners)
            {
                _owner.ReportError($"{corners.Count} Verlets är för många på en gång. Markera högst {MaxCorners}.");
                return;
            }

            string? problem = null;
            var faces = corners.Count == SceneSide.CornerCount ? OneFace(corners, out problem) : Faces(corners);
            if (faces.Count == 0)
            {
                _owner.ReportError(problem ??
                    $"Bland de {corners.Count} markerade Verletarna finns ingen plan yta med precis {SceneSide.CornerCount} hörn. Markera de {SceneSide.CornerCount} hörnen till en sida i taget.");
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

        /// <summary>Varför det inte blir någon sida av <paramref name="count"/> hörn, och vad man ska göra i stället.</summary>
        private static string TooFew(Scene scene, int count, HashSet<SceneVerlet> outer)
        {
            string marked = count switch
            {
                _ when outer.Count > 0 => $"bara {count} av de {count + outer.Count} markerade Verletarna kan vara hörn",
                0 => "ingen Verlet är markerad",
                1 => "bara 1 Verlet är markerad",
                _ => $"bara {count} Verlets är markerade"
            };
            string text = $"Det går inte att skapa en sida, eftersom {marked}. En sida är en yta med fyra hörn, och varje hörn är en Verlet.";
            if (outer.Count > 0) text += $" Verlet {string.Join(" och ", outer.Select(v => v.Id))} räknas inte, eftersom {(outer.Count == 1 ? "den" : "de")} ligger runt andra markerade.";
            return text + (scene.Verlets.Count < SceneSide.CornerCount
                ? $"\n\nScenen har för få Verlets. Lägg till fler med Verlet > Add New, så att det finns {SceneSide.CornerCount} hörn."
                : $"\n\nMarkera {SceneSide.CornerCount} Verlets i samma plan med Ctrl-klick, och välj Side > Add igen.");
        }

        private static Vector3 MiddleOf(IReadOnlyCollection<SceneVerlet> verlets) =>
            verlets.Aggregate(Vector3.Zero, (sum, v) => sum + v.Position) / verlets.Count;

        /// <summary>
        /// Sidan mellan fyra Verlets. Utsidan är bort från mitten av det som ligger i samma Verlet, som de andra hörnen i en kub, eller mot
        /// den som tittar om det inte finns något sådant. Tom, med orsaken i <paramref name="problem"/>, om hörnen ligger på en linje eller
        /// inte i samma plan: då skulle sidan bli vikt.
        /// </summary>
        private List<List<int>> OneFace(List<SceneVerlet> corners, out string? problem)
        {
            problem = null;
            // Planet genom de tre som har den största ytan mellan sig, och det fjärde hörnet.
            var normal = Vector3.Zero;
            var (plane, fourth) = (corners[0], corners[3]);
            for (int i = 0; i < 4; i++)
                for (int j = i + 1; j < 4; j++)
                    for (int k = j + 1; k < 4; k++)
                    {
                        var n = Vector3.Cross(corners[j].Position - corners[i].Position, corners[k].Position - corners[i].Position);
                        if (n.Length() > normal.Length()) (normal, plane, fourth) = (n, corners[i], corners[6 - i - j - k]);
                    }
            var middle = MiddleOf(corners);
            float size = corners.Max(v => Vector3.Distance(v.Position, middle));
            if (!(normal.Length() > 1e-4f * size * size))
            {
                problem = "De markerade Verletarna ligger på en rak linje, så det blir ingen yta mellan dem.";
                return [];
            }
            normal = Vector3.Normalize(normal);
            float off = MathF.Abs(Vector3.Dot(fourth.Position - plane.Position, normal));
            if (off > PlaneTolerance * size)
            {
                var (wrong, distance) = Misplaced(corners);
                problem = $"De fyra hörnen ligger inte i samma plan, så sidan skulle bli vikt. Verlet {wrong.Id} ligger {distance:0.###} m från planet genom de andra tre, " +
                          $"Verlet {string.Join(", ", corners.Where(v => v != wrong).Select(v => v.Id))}. Flytta ett av hörnen, eller markera andra, och välj Side > Add igen.";
                return [];
            }
            var siblings = corners.Select(v => v.Parent).Distinct().Count() == 1 && corners[0].Parent is int parent
                ? _owner.Scene!.Verlets.Where(v => v.Parent == parent).ToList() : corners;
            float outward = Vector3.Dot(normal, middle - MiddleOf(siblings));
            if (MathF.Abs(outward) < 0.01f * size) outward = _owner.Viewport.NearDepth(normal) - _owner.Viewport.NearDepth(Vector3.Zero);
            return [Ordered(corners, outward < 0f ? -normal : normal)];
        }

        /// <summary>
        /// Det av fyra hörn som troligen ligger fel, och hur långt från planet genom de andra tre. Vilket som helst kan räknas som fel, så
        /// det är det där de andra tre ligger rakast efter scenens axlar, som i en kub där ett hörn har flyttats.
        /// </summary>
        private static (SceneVerlet Wrong, float Distance) Misplaced(List<SceneVerlet> corners)
        {
            var planes = corners.Select(wrong =>
            {
                var p = corners.Where(v => v != wrong).Select(v => v.Position).ToList();
                var n = Vector3.Cross(p[1] - p[0], p[2] - p[0]);
                float area = n.Length();
                if (area > 0f) n /= area;
                return (Wrong: wrong, Area: area, Straight: MathF.Max(MathF.Abs(n.X), MathF.Max(MathF.Abs(n.Y), MathF.Abs(n.Z))),
                        Distance: MathF.Abs(Vector3.Dot(wrong.Position - p[0], n)));
            }).ToList();
            float largest = planes.Max(p => p.Area);
            var best = planes.Where(p => p.Area > 0.25f * largest).MaxBy(p => p.Straight); // tre nästan på en linje ger ett osäkert plan
            return (best.Wrong, best.Distance);
        }

        /// <summary>De plana ytorna runt <paramref name="corners"/> som har precis fyra hörn: där alla andra ligger på samma sida om planet.</summary>
        private static List<List<int>> Faces(List<SceneVerlet> corners)
        {
            var faces = new List<List<int>>();
            var found = new HashSet<string>();
            var middle = MiddleOf(corners);
            float size = corners.Max(v => Vector3.Distance(v.Position, middle)), tolerance = PlaneTolerance * size;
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

using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Numerics;

namespace VerletEditor
{
    /// <summary>Sammansatta Verlets i SceneView: vilka Verlets som är sammansatta eller inre, och att de inre följer med när den sammansatta flyttas.</summary>
    internal sealed class SceneComposites
    {
        private readonly SceneView _owner;

        internal SceneComposites(SceneView owner) => _owner = owner;

        // ---- Sammansatta Verlets ----
        //
        // En sammansatt Verlet är en vanlig Verlet, en ring, som andra Verlets pekar på med Parent.
        // I editorn beter den sig som en enda Verlet: den markeras, Ctrl-klickas och dras som en
        // vanlig Verlet, och dess inre Verlets och constraints följer med men kan inte markeras.

        /// <summary>Id för alla sammansatta Verlets: de som någon annan Verlet pekar på med Parent.</summary>
        internal HashSet<int> CompositeIds() =>
            _owner.Scene == null ? [] : _owner.Scene.Verlets.Where(v => v.Parent != null).Select(v => v.Parent!.Value).ToHashSet();

        /// <summary>Id för alla inre Verlets, på alla nivåer: de som ingår i en sammansatt Verlet.</summary>
        internal HashSet<int> InnerIds() =>
            _owner.Scene == null ? [] : _owner.Scene.Verlets.Where(v => v.Parent != null).Select(v => v.Id).ToHashSet();

        /// <summary>Alla Verlets inuti de givna, på alla nivåer, men inte de givna själva.</summary>
        internal List<SceneVerlet> DescendantsOf(IEnumerable<SceneVerlet> verlets)
        {
            var result = new List<SceneVerlet>();
            if (_owner.Scene == null) return result;
            var children = _owner.Scene.Verlets.Where(v => v.Parent != null).ToLookup(v => v.Parent!.Value);
            var queue = new Queue<int>(verlets.Select(v => v.Id));
            var seen = new HashSet<int>(queue);
            while (queue.Count > 0)
                foreach (var child in children[queue.Dequeue()])
                    if (seen.Add(child.Id))
                    {
                        result.Add(child);
                        queue.Enqueue(child.Id);
                    }
            return result;
        }

        /// <summary>
        /// Id för allt som ligger inuti de givna Verlets, i alla led, som deras inre (Parent) eller genom en constraint för
        /// inuti. En given Verlet räknas bara om den själv ligger inuti en annan av de givna.
        /// </summary>
        internal static HashSet<int> ContentsOf(Scene scene, IEnumerable<int> verlets)
        {
            var contents = new HashSet<int>();
            var outer = verlets.ToHashSet();
            for (bool found = outer.Count > 0; found;)
            {
                found = false;
                foreach (var c in scene.Constraints)
                    if (c.Type == SceneConstraintType.Inside && outer.Contains(c.B) && contents.Add(c.A)) found |= outer.Add(c.A);
                foreach (var v in scene.Verlets)
                    if (v.Parent is int parent && outer.Contains(parent) && contents.Add(v.Id)) found |= outer.Add(v.Id);
            }
            return contents;
        }

        /// <summary>
        /// Id för det som ligger direkt inuti de givna Verlets, alltså bara en nivå ner, utom de givna själva. Det som ligger i en
        /// Verlet på den nivån räknas inte, även om det också har en constraint inuti mot en av de givna.
        /// </summary>
        internal static HashSet<int> DirectContentsOf(Scene scene, HashSet<int> verlets)
        {
            var direct = scene.Constraints.Where(c => c.Type == SceneConstraintType.Inside && verlets.Contains(c.B)).Select(c => c.A)
                .Concat(scene.Verlets.Where(v => v.Parent is int parent && verlets.Contains(parent)).Select(v => v.Id))
                .Where(id => !verlets.Contains(id)).ToHashSet();
            var deeper = ContentsOf(scene, direct);
            return direct.All(deeper.Contains) ? direct : [.. direct.Where(id => !deeper.Contains(id))];
        }

        internal List<SceneVerlet> WithDescendants(IEnumerable<SceneVerlet> verlets)
        {
            var list = verlets.ToList();
            list.AddRange(DescendantsOf(list));
            return list;
        }

        /// <summary>
        /// Den radie <paramref name="verlet"/> får när <paramref name="radius"/> väljs: minst så stor att dess närmaste
        /// inre Verlets ryms, med mittpunkten där den är. Rymdes de inte redan före ändringen kan den bara göras större.
        /// </summary>
        internal float AllowedRadius(SceneVerlet verlet, float radius)
        {
            float needed = NeededRadius(verlet);
            return MathF.Max(radius, MathF.Min(needed, verlet.Radius));
        }

        /// <summary>Den minsta radie som rymmer de närmaste inre i <paramref name="verlet"/>, eller 0 utan inre.</summary>
        private float NeededRadius(SceneVerlet verlet) => _owner.Scene == null ? 0f
            : _owner.Scene.Verlets.Where(v => v.Parent == verlet.Id)
                .Select(v => Vector3.Distance(verlet.Position, v.Position) + v.Radius).DefaultIfEmpty(0f).Max();

        /// <summary>
        /// Ändrar radien för bara <paramref name="verlet"/>, se <see cref="AllowedRadius"/>. Dess inre Verlets behåller sin
        /// storlek och sina positioner, och den som den ligger i ändras inte heller. En omslutande Verlet minns den valda radien (<see cref="SceneVerlet.MinRadius"/>),
        /// så att <see cref="FitEnclosing"/> inte krymper den igen; görs den så liten som möjligt glöms den.
        /// </summary>
        internal void SetRadius(SceneVerlet verlet, float radius)
        {
            radius = AllowedRadius(verlet, radius);
            verlet.Radius = radius;
            if (verlet.Enclosing)
            {
                float needed = NeededRadius(verlet);
                verlet.MinRadius = needed > 0f && radius > needed * (1f + 1e-5f) ? radius : null;
            }
            KeepAsIs(); // varken det som ligger inuti eller en omslutande Verlet utanför ändras
        }

        /// <summary>
        /// Skalar allt inuti <paramref name="verlet"/>, på alla nivåer, med <paramref name="factor"/>, när skalfaktorn för en
        /// kropps rörelse har ändrats och dess radie har skalats lika mycket: varje inre Verlets position räknat från dess mitt, och dess radie, och längden i varje
        /// constraint för fast avstånd mellan två inre Verlets, och skalan i en rörelse för en kropp som ligger inuti. Vinklar ändras inte av en skalning, och constraints mot
        /// Verlets utanför ändras inte. Sedan får de omslutande Verlets sin storlek efter de skalade inre, och de
        /// sammansatta Verletarnas positioner glöms, så att de inte tas för ett drag. Gör ingenting utan inre Verlets.
        /// </summary>
        internal void ScaleContents(SceneVerlet verlet, float factor)
        {
            if (_owner.Scene == null || !(factor > 0f) || !float.IsFinite(factor) || factor == 1f) return;
            var inner = DescendantsOf([verlet]);
            if (inner.Count == 0) return;
            verlet.MinRadius *= factor;
            var center = verlet.Position;
            foreach (var v in inner)
            {
                v.Position = center + (v.Position - center) * factor;
                v.Radius *= factor;
                v.MinRadius *= factor;
            }
            var ids = inner.Select(v => v.Id).ToHashSet();
            foreach (var c in _owner.Scene.Constraints)
                if ((c.Type == SceneConstraintType.Distance || c.Type == SceneConstraintType.Plane && c.Corners!.All(ids.Contains))
                    && c.Distance is float d && ids.Contains(c.A) && ids.Contains(c.B))
                    c.Distance = d * factor;
            ResetCompositePositions();
            // Samma faktor för rörelsen hos en kropp inuti, så att målen i dragningen mot rörelsen är lika stora som
            // kroppen: en rörelse-constraint vars alla leder skalades får sin skala gånger faktorn. Med faktorn 1 ändras inget.
            foreach (var c in _owner.Scene.Constraints)
                if (c.Type == SceneConstraintType.Motion && c.Scale is double s && c.Joints is { Count: > 0 } joints && joints.Values.All(ids.Contains))
                    c.Scale = s * factor;
        }

        /// <summary>Var varje sammansatt Verlet låg senast, så att dess inre kan flyttas lika mycket när den flyttas.</summary>
        private readonly Dictionary<SceneVerlet, Vector3> _compositePositions = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// Flyttar de inre Verlets i varje sammansatt Verlet som har flyttats sedan förra gången, lika
        /// mycket som den. Anropas efter att något flyttats: när den dras, eller ändras i panelen eller
        /// i egenskapsfönstret.
        /// </summary>
        internal void SyncComposites()
        {
            if (_owner.Scene == null) return;
            var composites = CompositeIds();
            foreach (var composite in _owner.Scene.Verlets.Where(v => composites.Contains(v.Id)).ToList())
            {
                if (!_compositePositions.TryGetValue(composite, out var old))
                {
                    _compositePositions[composite] = composite.Position;
                    continue;
                }
                var delta = composite.Position - old;
                if (delta == Vector3.Zero) continue;
                foreach (var inner in DescendantsOf([composite]))
                {
                    inner.Position += delta;
                    // En sammansatt Verlet inuti har flyttats med, och ska inte flytta sina inre en gång till.
                    if (_compositePositions.TryGetValue(inner, out var innerOld)) _compositePositions[inner] = innerOld + delta;
                }
                _compositePositions[composite] = composite.Position;
            }
            FitEnclosing();
        }

        /// <summary>
        /// Minns var de sammansatta Verlets ligger som ännu inte finns med, till exempel en som nyss fick sin första inre.
        /// Anropas innan något flyttas, så att de inre följer med från första början.
        /// </summary>
        internal void RememberPositions()
        {
            if (_owner.Scene == null) return;
            var composites = CompositeIds();
            foreach (var v in _owner.Scene.Verlets.Where(v => composites.Contains(v.Id))) _compositePositions.TryAdd(v, v.Position);
        }

        /// <summary>
        /// De markerade Verletarna har kanske fått en ny position i egenskapsfönstret: allt inuti dem, på alla nivåer, flyttas
        /// lika mycket. En inre som också är markerad har fått sin egen position där, och flyttas inte en gång till; det som
        /// ligger i den följer den.
        /// </summary>
        internal void MoveContentsOfSelected()
        {
            if (_owner.Scene == null) return;
            var moved = new Dictionary<int, Vector3>();
            foreach (var v in _owner.Selection._selectedVerlets)
                moved[v.Id] = _compositePositions.TryGetValue(v, out var old) ? v.Position - old : Vector3.Zero;
            if (moved.Values.All(d => d == Vector3.Zero)) return;
            var parents = _owner.Scene.Verlets.ToDictionary(v => v.Id, v => v.Parent);
            foreach (var v in _owner.Scene.Verlets.Where(v => !moved.ContainsKey(v.Id)))
            {
                int steps = 0;
                for (var p = v.Parent; p is int id && steps++ <= parents.Count; p = parents.GetValueOrDefault(id))
                    if (moved.TryGetValue(id, out var delta))
                    {
                        v.Position += delta;
                        break;
                    }
            }
        }

        /// <summary>
        /// En egenskap hos en Verlet har ändrats, till exempel radien i egenskapsfönstret, eller en scen har
        /// öppnats: allt annat ligger kvar som det är. De inre flyttas inte efter den ändrade, och de omslutande runt den får
        /// inte ny storlek eller plats, varken nu eller när något annat flyttas senare; se <see cref="FitEnclosing"/>.
        /// </summary>
        internal void KeepAsIs()
        {
            _compositePositions.Clear();
            _fitted.Clear();
            if (_owner.Scene == null) return;
            var composites = CompositeIds();
            foreach (var v in _owner.Scene.Verlets.Where(v => composites.Contains(v.Id))) _compositePositions[v] = v.Position;
            var children = _owner.Scene.Verlets.Where(v => v.Parent != null).ToLookup(v => v.Parent!.Value);
            foreach (var v in _owner.Scene.Verlets.Where(v => v.Enclosing)) _fitted[v] = ContentsAround(v, children[v.Id]);
        }

        /// <summary>
        /// Hur de närmaste inre låg i varje omslutande Verlet, räknat från dess mitt, och hur stora de var, när den senast fick
        /// sin storlek eller lämnades som den var.
        /// </summary>
        private readonly Dictionary<SceneVerlet, List<(int Id, Vector3 Offset, float Radius)>> _fitted = new(ReferenceEqualityComparer.Instance);

        private static List<(int Id, Vector3 Offset, float Radius)> ContentsAround(SceneVerlet enclosing, IEnumerable<SceneVerlet> inner) =>
            [.. inner.Select(v => (v.Id, v.Position - enclosing.Position, v.Radius))];

        /// <summary>Om de inre ligger som förut i den omslutande, bortsett från avrundningar när hela kroppen har flyttats.</summary>
        private bool IsUnchanged(SceneVerlet enclosing, IEnumerable<SceneVerlet> inner)
        {
            const float tolerance = 1e-4f;
            if (!_fitted.TryGetValue(enclosing, out var before)) return false;
            var now = ContentsAround(enclosing, inner);
            return now.Count == before.Count && now.Zip(before).All(p => p.First.Id == p.Second.Id
                && Vector3.DistanceSquared(p.First.Offset, p.Second.Offset) <= tolerance * tolerance
                && MathF.Abs(p.First.Radius - p.Second.Radius) <= tolerance);
        }

        /// <summary>
        /// Håller varje omslutande Verlet (<see cref="SceneVerlet.Enclosing"/>) så liten som möjligt: den minsta
        /// ringen som helt omsluter dess inre Verlets, med radierna medräknade, som har en constraint inuti mot den. Har
        /// en större radie valts för den (<see cref="SceneVerlet.MinRadius"/>) behåller den den radien.
        /// De innersta räknas först, så att en omslutande Verlet inuti en annan har sin nya storlek när den yttre
        /// räknas. Dess inre flyttas inte: positionen sparas som den senaste, så att <see cref="SyncComposites"/>
        /// inte tar den nya mittpunkten för ett drag. Anropas efter varje flytt, så att ringen följer kroppen när den
        /// ändras, t.ex. av Iterate. En vars inre ligger som förut i den lämnas som den är, så att en position eller radie som
        /// har ställts för hand, se <see cref="KeepAsIs"/>, finns kvar tills kroppen i den ändras.
        /// </summary>
        internal void FitEnclosing()
        {
            if (_owner.Scene == null) return;
            var byId = _owner.Scene.Verlets.ToDictionary(v => v.Id);
            var children = _owner.Scene.Verlets.Where(v => v.Parent != null).ToLookup(v => v.Parent!.Value);
            int Depth(SceneVerlet v)
            {
                int depth = 0;
                for (var p = v.Parent; p != null && byId.TryGetValue(p.Value, out var parent) && depth < byId.Count; p = parent.Parent) depth++;
                return depth;
            }
            foreach (var enclosing in _owner.Scene.Verlets.Where(v => v.Enclosing && children[v.Id].Any()).OrderByDescending(Depth).ToList())
            {
                if (IsUnchanged(enclosing, children[enclosing.Id])) continue;
                var (center, radius) = SceneRoot.Enclosing(children[enclosing.Id]);
                if (radius <= 0f) continue;
                enclosing.Position = center;
                enclosing.Radius = MathF.Max(radius, enclosing.MinRadius ?? 0f);
                _compositePositions[enclosing] = center;
                _fitted[enclosing] = ContentsAround(enclosing, children[enclosing.Id]);
            }
        }

        /// <summary>Glömmer var de sammansatta Verlets låg, när alla positioner ändrats på en gång, t.ex. av Iterate.</summary>
        internal void ResetCompositePositions()
        {
            _compositePositions.Clear();
            SyncComposites();
        }
    }
}

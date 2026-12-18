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

        /// <summary>Id för alla sammansatta Verlets: kropparna, de som är markerade som Body eller som någon annan Verlet pekar på med Parent.</summary>
        internal HashSet<int> CompositeIds() => _owner.Scene == null ? [] :
            _owner.Scene.Verlets.Where(v => v.Parent != null).Select(v => v.Parent!.Value)
                .Concat(_owner.Scene.Verlets.Where(v => v.Body != null).Select(v => v.Id)).ToHashSet();

        /// <summary>Id för alla inre Verlets, på alla nivåer: de som ingår i en sammansatt Verlet.</summary>
        internal HashSet<int> InnerIds() =>
            _owner.Scene == null ? [] : _owner.Scene.Verlets.Where(v => v.Parent != null).Select(v => v.Id).ToHashSet();

        /// <summary>En constraint mellan inre Verlets, eller mellan en inre och något annat, kan inte markeras.</summary>
        internal static bool IsInternal(SceneConstraint c, HashSet<int> inner) =>
            inner.Contains(c.A) || inner.Contains(c.B) || (c.Joint is int joint && inner.Contains(joint));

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

        internal List<SceneVerlet> WithDescendants(IEnumerable<SceneVerlet> verlets)
        {
            var list = verlets.ToList();
            list.AddRange(DescendantsOf(list));
            return list;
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

            // Scenens yttersta Body innehåller alla Verlets i scenen, och när den flyttas, flyttas alla lika mycket.
            if (_owner.Scene.RootBody is { } root)
            {
                if (!_compositePositions.TryGetValue(root, out var rootOld)) _compositePositions[root] = root.Position;
                else if (root.Position - rootOld is var rootDelta && rootDelta != Vector3.Zero)
                {
                    foreach (var v in _owner.Scene.Verlets)
                    {
                        v.Position += rootDelta;
                        if (_compositePositions.TryGetValue(v, out var vOld)) _compositePositions[v] = vOld + rootDelta;
                    }
                    _compositePositions[root] = root.Position;
                }
            }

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
        }

        /// <summary>Glömmer var de sammansatta Verlets låg, när alla positioner ändrats på en gång, t.ex. av Iterate.</summary>
        internal void ResetCompositePositions()
        {
            _compositePositions.Clear();
            SyncComposites();
        }
    }
}

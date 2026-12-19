namespace VerletEditor
{
    /// <summary>
    /// Låsta Verlets i SceneView (<see cref="SceneVerlet.Locked"/>): en låst Verlet, och alla Verlets inuti den, kan inte
    /// flyttas, ändras i storlek eller tas bort i editorn. Den yttersta låsta, den vars förälder inte är låst, kan ändå
    /// flyttas som helhet, och tar då med sig allt den innehåller. Låset gäller bara editorn, inte simuleringen.
    /// </summary>
    internal sealed class SceneLocks
    {
        private readonly SceneView _owner;

        internal SceneLocks(SceneView owner) => _owner = owner;

        /// <summary>Id för alla låsta Verlets: de som är låsta själva och allt som ligger inuti dem, på alla nivåer.</summary>
        internal HashSet<int> LockedIds()
        {
            if (_owner.Scene == null) return [];
            var locked = _owner.Scene.Verlets.Where(v => v.Locked).ToList();
            if (locked.Count == 0) return [];
            return _owner.Composites.WithDescendants(locked).Select(v => v.Id).ToHashSet();
        }

        internal bool IsLocked(SceneVerlet verlet) => LockedIds().Contains(verlet.Id);

        /// <summary>
        /// Den yttersta låsta Verlet som <paramref name="verlet"/> är eller ligger i, eller null om den inte är låst.
        /// </summary>
        internal SceneVerlet? OutermostLock(SceneVerlet verlet, HashSet<int>? locked = null)
        {
            if (_owner.Scene == null) return null;
            locked ??= LockedIds();
            if (!locked.Contains(verlet.Id)) return null;
            var byId = _owner.Scene.Verlets.ToDictionary(v => v.Id);
            var outer = verlet;
            for (int depth = 0; depth < byId.Count && outer.Parent is int p && locked.Contains(p) && byId.TryGetValue(p, out var parent); depth++)
                outer = parent;
            return outer;
        }

        /// <summary>
        /// Varför <paramref name="verlet"/> inte kan flyttas, eller null om den kan det: den är inte låst, eller är den
        /// yttersta låsta och flyttas som helhet.
        /// </summary>
        internal string? MoveBlocked(SceneVerlet verlet, HashSet<int>? locked = null)
        {
            var outer = OutermostLock(verlet, locked);
            return outer == null || ReferenceEquals(outer, verlet)
                ? null
                : $"Verlet {verlet.Id} ligger i den låsta Verlet {outer.Id} och kan inte flyttas. Den låsta kan flyttas som helhet.";
        }

        /// <summary>Varför <paramref name="verlet"/> inte kan ändras i storlek, eller null om den kan det.</summary>
        internal string? ResizeBlocked(SceneVerlet verlet)
        {
            var locked = LockedIds();
            var outer = OutermostLock(verlet, locked);
            if (outer != null)
                return ReferenceEquals(outer, verlet) ? $"Verlet {verlet.Id} är låst, och dess storlek kan inte ändras. Lås upp den med Verlet > Unlock."
                    : $"Verlet {verlet.Id} ligger i den låsta Verlet {outer.Id}, och dess storlek kan inte ändras.";
            // Allt inuti skalas med radien, så en låst Verlet inuti hindrar också.
            var inner = _owner.Composites.DescendantsOf([verlet]).FirstOrDefault(v => locked.Contains(v.Id));
            return inner == null ? null
                : $"Verlet {inner.Id}, som är låst, ligger inuti Verlet {verlet.Id} och skulle skalas med den, så dess storlek kan inte ändras. Lås upp den med Verlet > Unlock.";
        }

        /// <summary>
        /// Varför <paramref name="verlets"/> inte kan tas bort, eller null om de kan det: ingen av dem, och inget de
        /// innehåller, får vara låst, eftersom en sammansatt Verlet tas bort med allt den innehåller.
        /// </summary>
        internal string? RemoveBlocked(IEnumerable<SceneVerlet> verlets)
        {
            var locked = LockedIds();
            if (locked.Count == 0) return null;
            var list = verlets.ToList();
            foreach (var v in list)
                if (locked.Contains(v.Id))
                {
                    var outer = OutermostLock(v, locked)!;
                    return ReferenceEquals(outer, v)
                        ? $"Verlet {v.Id} är låst och kan inte tas bort. Lås upp den med Verlet > Unlock."
                        : $"Verlet {v.Id} ligger i den låsta Verlet {outer.Id} och kan inte tas bort.";
                }
            var inner = _owner.Composites.DescendantsOf(list).FirstOrDefault(v => locked.Contains(v.Id));
            return inner == null ? null
                : $"Verlet {inner.Id}, som är låst, ligger inuti det som skulle tas bort, så inget togs bort. Lås upp den med Verlet > Unlock.";
        }

        /// <summary>Verlet > Lock: låser de markerade Verlets.</summary>
        public void LockSelected() => SetLocked(true);

        /// <summary>Verlet > Unlock: låser upp de markerade Verlets.</summary>
        public void UnlockSelected() => SetLocked(false);

        private void SetLocked(bool locked)
        {
            if (_owner.Scene == null) return;
            _owner.Adding.CancelPending();
            var selected = _owner.Selection._selectedVerlets;
            var changed = selected.Where(v => v.Locked != locked).ToList();
            foreach (var v in changed) v.Locked = locked;

            string message = changed.Count switch
            {
                0 => locked ? "De markerade Verlets var redan låsta." : "Ingen av de markerade Verlets var låst själv.",
                1 => locked ? $"Verlet {changed[0].Id} är låst." : $"Verlet {changed[0].Id} är upplåst.",
                _ => locked ? $"{changed.Count} Verlets är låsta." : $"{changed.Count} Verlets är upplåsta."
            };
            if (!locked)
            {
                // En Verlet som ligger i en låst Verlet förblir låst tills den yttre låses upp.
                var ids = LockedIds();
                var still = selected.Where(v => ids.Contains(v.Id)).ToList();
                if (still.Count > 0 && OutermostLock(still[0], ids) is { } outer)
                    message += $" Verlet {still[0].Id} ligger i den låsta Verlet {outer.Id} och är låst tills den låses upp.";
            }
            _owner.SetStatusMessage(message);
            if (changed.Count == 0) return;
            _owner.RaiseSceneChanged(EventArgs.Empty);
            _owner.Invalidate();
        }
    }
}

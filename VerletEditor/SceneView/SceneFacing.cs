using System.Numerics;

namespace VerletEditor
{
    /// <summary>
    /// Åt vilket håll varje Verlet med inre Verlets rör sig vågrätt under Test > Iterate, som en vridning runt den lodräta
    /// axeln. Texturerna på den och på allt inuti den vrids lika mycket i 3D, så att gubbens huvud pekar åt samma håll som
    /// den svarta pilen. En textur är gjord för rörelse längs x, som är vridningen 0.
    /// </summary>
    internal sealed class SceneFacing
    {
        /// <summary>Under den här vågräta farten, i m/s, har rörelsen ingen tydlig riktning, och den förra gäller.</summary>
        private const float MinSpeed = 0.2f;

        /// <summary>Farten jämnas ut över ungefär så lång tid, i sekunder, så att varken pilen eller huvudet rycker i varje steg.</summary>
        private const float SmoothSeconds = 0.2f;

        /// <summary>Ungefär så lång tid, i sekunder, tar det att vrida huvudet mot en ny riktning.</summary>
        private const float TurnSeconds = 0.1f;

        internal readonly record struct State(Vector3 Velocity, float Yaw);

        private Dictionary<int, State> _states = [];

        /// <summary>
        /// Går fram tiden <paramref name="seconds"/> för en Verlet med inre Verlets som rörde sig med
        /// <paramref name="velocity"/> under den. Returnerar den utjämnade hastigheten, som pilen visar.
        /// </summary>
        internal Vector3 Update(int id, Vector3 velocity, float seconds)
        {
            var state = _states.TryGetValue(id, out var known) ? known : new State(velocity, 0f);
            var mean = Vector3.Lerp(state.Velocity, velocity, 1f - MathF.Exp(-seconds / SmoothSeconds));
            float yaw = state.Yaw;
            if (new Vector2(mean.X, mean.Z).Length() >= MinSpeed)
                yaw += MathF.IEEERemainder(MathF.Atan2(-mean.Z, mean.X) - yaw, 2f * MathF.PI) * (1f - MathF.Exp(-seconds / TurnSeconds));
            if (!float.IsFinite(yaw) || !float.IsFinite(mean.LengthSquared())) return velocity;
            _states[id] = new State(mean, MathF.IEEERemainder(yaw, 2f * MathF.PI));
            return mean;
        }

        /// <summary>Vridningen i radianer för en Verlet: dess egen, eller den närmaste som den ligger i, eller 0.</summary>
        internal float YawOf(SceneVerlet verlet, IReadOnlyDictionary<int, SceneVerlet> byId)
        {
            if (_states.Count == 0) return 0f;
            int steps = 0;
            for (SceneVerlet? v = verlet; v != null && steps++ < 100; v = v.Parent is int parent ? byId.GetValueOrDefault(parent) : null)
                if (_states.TryGetValue(v.Id, out var state)) return state.Yaw;
            return 0f;
        }

        internal Dictionary<int, State> Save() => new(_states);

        internal void Restore(Dictionary<int, State> states) => _states = new(states);

        internal void Clear() => _states.Clear();
    }
}

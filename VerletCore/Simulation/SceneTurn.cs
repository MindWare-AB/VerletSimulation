using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Shift och musen vrider den yttersta Verleten, till exempel skålen, med allt som ligger inuti den, runt dess mitt. Bollarna lyfts
    /// upp längs sidan och rullar mot den nya lägsta punkten när simuleringen går. Här finns också hur allt har vridits, så att rutnäten
    /// och texturerna vrids med. Det sparas inte i scenen.
    /// </summary>
    public sealed class SceneTurn
    {
        /// <summary>Radianer per pixel som musen flyttas, som när vyn vrids.</summary>
        private const float PerPixel = 0.008f;

        /// <summary>Det som ska vridas: den yttersta Verleten, id för allt inuti den, och id för allt vars rutnät och textur följer med.</summary>
        public sealed record Target(SceneVerlet Outer, HashSet<int> Contents, HashSet<int> Turned);

        /// <summary>Hur varje Verlet, och planet i Show Grid 2D, har vridits, och vilka Verlets som rullar.</summary>
        public sealed record State(Dictionary<int, Quaternion> Verlets, Matrix4x4 Plane, HashSet<int> Rolling)
        {
            public static State None => new([], Matrix4x4.Identity, []);
        }

        private State _state = State.None;

        /// <summary>Hur planet i Show Grid 2D har vridits, för radvektorer. Det vrids runt den yttersta Verletens mitt, som inte måste vara origo.</summary>
        public Matrix4x4 Plane
        {
            get => _state.Plane;
            set => _state = _state with { Plane = value };
        }

        public Quaternion Of(int id) => _state.Verlets.TryGetValue(id, out var turn) ? turn : Quaternion.Identity;

        public State Save() => new(new(_state.Verlets), _state.Plane, [.. _state.Rolling]);

        public void Restore(State state) => _state = new(new(state.Verlets), state.Plane, [.. state.Rolling]);

        public void Clear() => _state = State.None;

        /// <summary>Minns att <paramref name="ids"/>, och planet, har vridits med <paramref name="turn"/> runt <paramref name="center"/>.</summary>
        public void Add(IEnumerable<int> ids, Vector3 center, Quaternion turn)
        {
            AddOnly(ids, turn);
            _state = _state with
            {
                Plane = _state.Plane * Matrix4x4.CreateTranslation(-center) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(center)
            };
        }

        /// <summary>Minns att bara <paramref name="ids"/> har vridits med <paramref name="turn"/>, inte planet.</summary>
        public void AddOnly(IEnumerable<int> ids, Quaternion turn)
        {
            foreach (int id in ids) _state.Verlets[id] = Quaternion.Normalize(turn * Of(id));
        }

        /// <summary>
        /// Efter ett steg i simuleringen: bilden på varje ensam boll snurrar med när bollen rullar, se <see cref="Friction"/>. En Verlet med
        /// andra inuti sig kan inte snurra för sig själv. <paramref name="simulated"/> ligger i samma ordning som <paramref name="verlets"/>.
        /// </summary>
        public void Roll(IReadOnlyList<SceneVerlet> verlets, IReadOnlyList<Verlet> simulated)
        {
            var outer = verlets.Where(v => v.Parent != null).Select(v => v.Parent!.Value).ToHashSet();
            for (int i = 0; i < Math.Min(verlets.Count, simulated.Count); i++)
            {
                if (!simulated[i].Rolls || simulated[i].IsRollingBall || outer.Contains(verlets[i].Id)) continue;
                _state.Rolling.Add(verlets[i].Id);
                if (!simulated[i].Rolled.IsIdentity) AddOnly([verlets[i].Id], simulated[i].Rolled);
            }
        }

        /// <summary>Om bilden på Verleten snurrar med när den rullar. Då vrids den inte åt det håll som det den ligger i rör sig, se <see cref="SceneFacing"/>.</summary>
        public bool IsRolling(int id) => _state.Rolling.Contains(id);

        /// <summary>Var en punkt hamnar när den vrids runt <paramref name="center"/>.</summary>
        public static Vector3 Around(Vector3 point, Vector3 center, Quaternion turn) => center + Vector3.Transform(point - center, turn);

        /// <summary>
        /// Den Verlet som ska vridas: den största yttersta under <paramref name="at"/>, eller annars den största av alla. Yttersta är de som
        /// har något inuti sig och inte själva ligger i något. Null om scenen inte har någon. En kropp med en rörelse följer med, men dess
        /// texturer vrids inte, eftersom rörelsen reser den igen.
        /// </summary>
        public static Target? At(IScene3DView view, Point at)
        {
            if (view.Scene is not { } scene) return null;
            var containers = scene.ContainerIds();
            containers.UnionWith(scene.Verlets.Where(v => v.Parent != null).Select(v => v.Parent!.Value));
            var inner = scene.ContentsOf(containers);
            var outer = scene.Verlets.Select((v, i) => (Verlet: v, Index: i))
                .Where(v => containers.Contains(v.Verlet.Id) && !inner.Contains(v.Verlet.Id))
                .OrderByDescending(v => IsAt(v.Verlet, v.Index)).ThenByDescending(v => v.Verlet.Radius).Select(v => v.Verlet).FirstOrDefault();
            if (outer == null) return null;

            var contents = scene.ContentsOf([outer.Id]);
            return new Target(outer, contents, WithoutBodies(scene, contents.Append(outer.Id)));

            bool IsAt(SceneVerlet v, int index)
            {
                var p = Vector3.Transform(view.PositionOf(v, index), view.ScreenAxes) * view.PixelsPerMeter;
                var away = new Vector2(at.X - view.OriginOnScreen.X - p.X, at.Y - view.OriginOnScreen.Y + p.Y);
                return away.Length() <= v.Radius * view.PixelsPerMeter;
            }
        }

        /// <summary>De av <paramref name="ids"/> vars rutnät och textur vrids med: inte en kropp med en rörelse, som reser den igen.</summary>
        public static HashSet<int> WithoutBodies(Scene scene, IEnumerable<int> ids)
        {
            var bodies = MotionConstraints.In(scene).Select(c => c.A).ToHashSet();
            return [.. ids.Except(scene.ContentsOf(bodies)).Except(bodies)];
        }

        /// <summary>
        /// Vridningen när musen flyttas <paramref name="dx"/> och <paramref name="dy"/> pixlar. Det som ligger på botten följer med musen: åt
        /// höger på skärmen när den flyttas åt höger, och mot betraktaren när den flyttas nedåt. Axeln är alltid vågrät, för runt den lodräta
        /// blir den lägsta punkten densamma.
        /// </summary>
        public static Quaternion ByMouse(IScene3DView view, float dx, float dy)
        {
            var m = view.ScreenAxes;
            Vector3 right = Flat(m.M11, m.M31), up = Flat(m.M12, m.M32), toward = Flat(m.M13, m.M33);
            // Sedd rakt ovanifrån är skärmens uppåt vågrät; från sidan är det i stället riktningen mot betraktaren.
            Vector3 down = m.M23 < 0f ? up : -up; // sedd underifrån vänds den, så att den fortfarande är mot betraktaren
            if (up.Length() < 0.01f) down = toward;
            right = Vector3.Normalize(right.Length() < 0.01f ? Vector3.Cross(Vector3.UnitY, down) : right);
            down -= right * Vector3.Dot(down, right);
            down = down.Length() < 0.01f ? Vector3.Cross(right, Vector3.UnitY) : Vector3.Normalize(down);

            var move = right * dx + down * dy;
            float length = move.Length();
            return length < 1e-6f ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.Cross(move / length, Vector3.UnitY), length * PerPixel);

            static Vector3 Flat(float x, float z) => new(x, 0f, z);
        }
    }
}

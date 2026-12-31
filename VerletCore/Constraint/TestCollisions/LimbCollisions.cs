using System.Numerics;

namespace VerletCore
{
    public sealed partial class TestCollisions
    {
        /// <summary>
        /// En del av en kropp mellan två leder med fast avstånd, som en underarm: samma avsmalnande cylinder som 3D-vyn ritar. Är
        /// <paramref name="A"/> och <paramref name="B"/> samma Verlet är delen ledens eget klot.
        /// </summary>
        private readonly record struct Limb(Verlet A, Verlet B)
        {
            public bool IsJoint => A == B;
            public float RadiusA => IsJoint ? A.Radius : A.Radius * Scene3DShapes.CylinderShare;
            public float RadiusB => IsJoint ? B.Radius : B.Radius * Scene3DShapes.CylinderShare;
        }

        /// <summary>
        /// Krockarna mellan två kroppars alla delar, lederna och cylindrarna mellan dem. Två tomma Verlets är kroppar med en enda led.
        /// <paramref name="wholeA"/> och <paramref name="wholeB"/> är det som flyttas tillsammans när de skjuts isär utan att få fart.
        /// </summary>
        private sealed class LimbCollisions(Simulation simulation, List<Limb> partsA, List<Limb> partsB, Verlet outerA, Verlet outerB,
                                            List<Verlet> wholeA, List<Verlet> wholeB)
        {
            /// <summary>Så nära varandra, i meter, ska två delar vara för att jämföras i de närmaste varven.</summary>
            private const float Margin = 0.05f;

            /// <summary>Så många varv används samma par: ett delsteg med standardvärdena, då ingenting hinner röra sig så långt som marginalen.</summary>
            private const int KeepRounds = 10;

            /// <summary>Så fort, i m/s, skjuts två delar som överlappar högst isär.</summary>
            private const float ApartSpeed = 1f;

            /// <summary>
            /// Hur hårt en led i en gubbe sparkar iväg något löst, som en boll: hela bollen lämnar leden med så många gånger farten som de möttes med.
            /// Gubben påverkas inte av det, så att han kan gå vidare.
            /// </summary>
            private const float Kick = 2f;

            /// <summary>Så fort, i m/s, åker något högst iväg av en spark.</summary>
            private const float MaxKickSpeed = 5f;

            private readonly List<(Limb A, Limb B, Friction? Friction)> _near = [];
            // Två tomma Verlets studsar mot varandra. Lederna i en gubbe gör det inte, mot något.
            private readonly Bounce? _bounce = partsA is [{ IsJoint: true } a] && partsB is [{ IsJoint: true } b] ? Bounce.Between(simulation, [a.A, b.A]) : null;
            private readonly Dictionary<(Limb, Limb), Friction> _frictions = []; // samma hela tiden, eftersom paren kan letas upp mitt i ett delsteg
            private int _rounds;

            public void Solve()
            {
                if (_rounds++ % KeepRounds == 0) FindNear();
                foreach (var (a, b, friction) in _near) Push(a, b, friction);
            }

            /// <summary>De två kropparna är för långt isär för att krocka, så paren måste letas upp på nytt nästa gång.</summary>
            public void Reset() => _rounds = 0;

            private void FindNear()
            {
                _near.Clear();
                foreach (var a in partsA)
                {
                    var (centerA, reachA) = Sphere(a);
                    // Hela den andra kroppen på en gång: de flesta delar är inte i närheten av den.
                    float all = reachA + outerB.Radius + Margin;
                    if (Vector3.DistanceSquared(centerA, outerB.Position) > all * all) continue;
                    foreach (var b in partsB)
                    {
                        var (centerB, reachB) = Sphere(b);
                        float reach = reachA + reachB + Margin;
                        if (Vector3.DistanceSquared(centerA, centerB) <= reach * reach) _near.Add((a, b, FrictionOf(a, b)));
                    }
                }
            }

            private Friction? FrictionOf(Limb a, Limb b)
            {
                if (!HasFriction(a) && !HasFriction(b)) return null;
                if (!_frictions.TryGetValue((a, b), out var friction)) _frictions[(a, b)] = friction = new Friction(simulation);
                return friction;
            }

            private static bool HasFriction(Limb limb) => limb.IsJoint && limb.A.Friction > 0f; // delarna mellan lederna i en gubbe har ingen egen

            /// <summary>Ett klot som rymmer hela delen.</summary>
            private static (Vector3 Center, float Radius) Sphere(Limb limb) =>
                ((limb.A.Position + limb.B.Position) / 2f, Vector3.Distance(limb.A.Position, limb.B.Position) / 2f + MathF.Max(limb.RadiusA, limb.RadiusB));

            /// <summary>
            /// Skjuter isär två delar som överlappar, där de är närmast varandra. Varje delars två leder flyttas efter sina massor och
            /// efter hur nära krocken de är, så att delen vrids om den träffas i ena änden. Knuffen tar bort farten som för
            /// dem mot varandra och skjuter isär dem med högst <see cref="ApartSpeed"/>.
            /// Räcker inte det flyttas hela kropparna resten av vägen utan att få någon fart: två kroppar som har hamnat i varandra, till
            /// exempel efter ett drag med Shift, skulle annars skjutas iväg. Studsen räknas efteråt, se <see cref="Bounce"/>.
            /// </summary>
            private void Push(Limb a, Limb b, Friction? friction)
            {
                var (s, t) = Closest(a.A.Position, a.B.Position, b.A.Position, b.B.Position);
                Vector3 delta = Vector3.Lerp(b.A.Position, b.B.Position, t) - Vector3.Lerp(a.A.Position, a.B.Position, s);
                float reach = float.Lerp(a.RadiusA, a.RadiusB, s) + float.Lerp(b.RadiusA, b.RadiusB, t);
                float squared = delta.LengthSquared();
                if (squared >= reach * reach) return;
                float distance = MathF.Sqrt(squared);
                // Går de tvärs genom varandra, som två ben i samma plan, skjuts de åt varsin kropps håll.
                Vector3 normal = distance > 1e-4f ? delta / distance : outerB.Position - outerA.Position;
                if (distance <= 1e-4f)
                {
                    if (normal.LengthSquared() < 1e-8f) return;
                    normal = Vector3.Normalize(normal);
                }

                float approach = Vector3.Dot(VelocityAt(b, t) - VelocityAt(a, s), normal); // negativ när de närmar sig
                float sum = Give(a, s) + Give(b, t);
                if (sum <= 0f) return;
                _bounce?.Touch(-normal, reach - distance, Vector4.UnitX);
                float overlap = reach - distance, move = Math.Clamp(ApartSpeed * simulation.LastSubStep - approach, 0f, overlap);
                Vector3 push = normal * (move / sum);
                Move(a, s, -push);
                Move(b, t, push);
                if (friction != null)
                {
                    var rub = friction.Rub(SideOf(a, s, normal), SideOf(b, t, -normal), normal, move / sum);
                    Move(a, s, rub);
                    Move(b, t, -rub);
                }
                float met = -approach + Vector3.Dot(a.A.Walked - b.A.Walked, normal); // gubbens gång syns inte i farten
                if (met > Bounce.MinSpeed * simulation.SubStepLength)
                {
                    if (Kicks(a, b)) KickAway(wholeB, normal, VelocityAt(a, s) + a.A.Walked, met);
                    else if (Kicks(b, a)) KickAway(wholeA, -normal, VelocityAt(b, t) + b.A.Walked, met);
                }
                if (move < overlap) ShiftBodies(normal * (overlap - move));

                // Bara lederna i en gubbe studsar inte alls. En RollingBall räknar sina egna stötar.
                static bool Kicks(Limb limb, Limb ball) =>
                    limb.IsJoint && ball.IsJoint && limb.A.Bounce == 0f && ball.A is { Bounce: > 0f, InverseMass: > 0f, IsRollingBall: false };

                // Farten som bollen redan har bort från leden räknas av, så att flera träffar i rad inte läggs på varandra.
                void KickAway(List<Verlet> ball, Vector3 away, Vector3 limb, float met)
                {
                    float mass = 0f, has = 0f;
                    foreach (var v in ball)
                    {
                        if (v.InverseMass <= 0f) continue;
                        mass += v.Mass;
                        has += v.Mass * Vector3.Dot(v.Position - v.PreviousPosition, away);
                    }
                    if (mass <= 0f) return;
                    float missing = MathF.Min(Vector3.Dot(limb, away) + Kick * met, MaxKickSpeed * simulation.SubStepLength) - has / mass;
                    if (missing <= 0f) return;
                    foreach (var v in ball)
                        if (v.InverseMass > 0f) v.PreviousPosition -= away * missing;
                }

                static Friction.Side SideOf(Limb limb, float at, Vector3 toOther) =>
                    limb.IsJoint ? new(limb.A, toOther * limb.A.Radius) : new(null, VelocityAt(limb, at), Give(limb, at), Vector3.Zero);

                // Hastigheterna är förskjutningar per delsteg.
                static Vector3 VelocityAt(Limb limb, float at) =>
                    Vector3.Lerp(limb.A.Position - limb.A.PreviousPosition, limb.B.Position - limb.B.PreviousPosition, at);

                // Hur mycket delen ger efter för en knuff vid at.
                static float Give(Limb limb, float at) =>
                    limb.IsJoint ? limb.A.InverseMass : limb.A.InverseMass * (1f - at) * (1f - at) + limb.B.InverseMass * at * at;

                static void Move(Limb limb, float at, Vector3 push)
                {
                    if (limb.IsJoint) limb.A.Position += push * limb.A.InverseMass;
                    else
                    {
                        limb.A.Position += push * (limb.A.InverseMass * (1f - at));
                        limb.B.Position += push * (limb.B.InverseMass * at);
                    }
                }
            }

            /// <summary>Flyttar kropparna isär, så att avståndet mellan dem ändras med <paramref name="apart"/>, fördelat efter massorna och utan att ändra farten.</summary>
            private void ShiftBodies(Vector3 apart)
            {
                float massA = MassOf(wholeA), massB = MassOf(wholeB);
                if (massA + massB <= 0f) return;
                // Den som är tung, med massan 0 här, står still, och den andra flyttas hela vägen.
                float shareA = massA <= 0f ? 0f : massB <= 0f ? 1f : massB / (massA + massB);
                Shift(wholeA, -apart * shareA);
                Shift(wholeB, apart * (1f - shareA));

                static float MassOf(List<Verlet> whole)
                {
                    float mass = 0f;
                    foreach (var v in whole)
                        if (v.InverseMass > 0f) mass += 1f / v.InverseMass;
                    return mass;
                }

                static void Shift(List<Verlet> whole, Vector3 move)
                {
                    foreach (var v in whole)
                    {
                        if (v.InverseMass <= 0f) continue;
                        v.Position += move;
                        v.PreviousPosition += move;
                    }
                }
            }

            /// <summary>Var två sträckor är närmast varandra, som andelar från 0 till 1 längs var och en. En sträcka får vara en punkt.</summary>
            private static (float S, float T) Closest(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
            {
                const float tiny = 1e-10f;
                Vector3 u = a1 - a0, v = b1 - b0, r = a0 - b0;
                float a = u.LengthSquared(), e = v.LengthSquared(), f = Vector3.Dot(v, r);
                if (a <= tiny) return (0f, e <= tiny ? 0f : Math.Clamp(f / e, 0f, 1f));
                float c = Vector3.Dot(u, r);
                if (e <= tiny) return (Math.Clamp(-c / a, 0f, 1f), 0f);
                float b = Vector3.Dot(u, v), apart = a * e - b * b;
                float s = apart > 1e-6f * a * e ? Math.Clamp((b * f - c * e) / apart, 0f, 1f) : 0.5f; // parallella: mitt på
                float t = (b * s + f) / e;
                if (t < 0f) (s, t) = (Math.Clamp(-c / a, 0f, 1f), 0f);
                else if (t > 1f) (s, t) = (Math.Clamp((b - c) / a, 0f, 1f), 1f);
                return (s, t);
            }
        }
    }
}

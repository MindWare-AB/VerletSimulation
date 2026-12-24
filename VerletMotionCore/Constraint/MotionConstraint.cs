using System.Numerics;

namespace VerletMotionCore
{
    /// <summary>
    /// Rörelsen för en kropp i simuleringen, som en rörelse i scenen (SceneConstraintType.Motion) byggs till, se
    /// TestScene.AddMotionConstraints. Den drar mjukt kroppen mot rörelsefilen: varje led mot sin plats i filens ställning, räknat från rot-Verleten.
    /// Dessutom flyttas hela kroppen i sidled lika mycket som filens rot går under varje delsteg, så att kroppen
    /// går framåt som i filen. Det är bara en förflyttning, ingen dragning mot en plats: kroppen hålls inte kvar
    /// på filens väg, och höjden, gravitationen och skålen sköts av fysiken. Går kroppen upp längs skålens
    /// sluttning faller den alltså tillbaka ner mot botten. Rörelsen följer simuleringens tid med filens bildfrekvens och spelas om och om igen.
    ///
    /// <b>Bildrutorna.</b> Mellan två bildrutor dras kroppen mot en blandning av dem efter tiden, så att den i
    /// början av bildruta k dras precis mot bildruta k. Ett steg från en bildruta till nästa, som Next i
    /// Test > Step, slutar alltså med kroppen på väg mot den bildruta som visas.
    ///
    /// <b>Varven.</b> Varje varv spelar alla bildrutor i filen, i ordning, och efter den sista kommer den första
    /// direkt, utan övergång. Hela varvet, alla dess bildrutor, flyttas och vrids så att det fortsätter där förra
    /// varvet slutade: första bildrutan hamnar där filen hade varit bildrutan efter den sista, om roten hade
    /// fortsatt lika långt som mellan de två sista, och vrids lika mycket som filens gångriktning har vridits
    /// under varvet, mätt på rotens väg under den första och den sista halvsekunden. Så fortsätter kroppen framåt
    /// åt samma håll i stället för att hoppa tillbaka. Varven före det första, som Previous kan backa till, räknas
    /// på samma sätt baklänges.
    ///
    /// <b>Styrkan.</b> <see cref="Strength"/> är hur stor del av avståndet till målet som tas bort i varje
    /// delsteg, fördelad på delstegets varv så att den inte beror på hur många varv simuleringen löser. Leden och
    /// roten flyttas mot varandra efter sina inversa massor. Förflyttningen längs filens väg beror inte på
    /// styrkan, men görs inte när styrkan är 0. En låst (tung) rot flyttas inte; då tas hela korrektionen av
    /// lederna och kroppen står kvar.
    ///
    /// <b>Dämpningen.</b> <see cref="Damping"/> bromsar bara skakningar inne i kroppen, en gång per delsteg: varje
    /// egen Verlets, rotens och ledernas, hastighet räknat från kroppens gemensamma, massviktade hastighet krymps med
    /// exp(−Damping · delstegets längd). Den gemensamma hastigheten, alltså hur kroppen går, faller och studsar som
    /// helhet, dämpas inte, och inte heller något utanför kroppen. 0 dämpar inte.
    ///
    /// <b>Hoppet till ett nytt varv.</b> Lederna flyttas direkt till det nya varvets ställning, men de släpar efter
    /// sina mål och hamnar därför inte helt där benen och vinklarna tillåter. De andra constraints drar dem tillbaka,
    /// vilket utan vidare blev en hastighet i ett delsteg på upp till 90 m/s och en knuff, mest uppåt, på hela kroppen
    /// vid varje nytt varv: studsen växte för varje varv. <see cref="CreateSettle"/> ger därför lederna tillbaka den
    /// hastighet de hade före hoppet, efter alla constraints i delsteget, med kroppens rörelsemängd oförändrad.
    /// </summary>
    public sealed class MotionConstraint : Constraint
    {
        /// <summary>Styrkan som gäller om inget annat väljs: 5 % av avståndet per delsteg.</summary>
        public const float DefaultStrength = 0.05f;

        // En liten marginal i bildrutor: en tid som ska vara precis på en bildruta men blir en aning mindre av
        // avrundning räknas dit.
        private const double FrameEpsilon = 1e-3;

        private readonly VerletSimulation.Simulation _simulation;
        private readonly Verlet _root;
        private readonly Verlet[] _joints;
        private readonly string[] _names;
        private readonly SceneMotion _motion;
        private readonly Vector3[]?[] _offsets; // per bildruta: varje leds avstånd från roten i meter
        private readonly Vector3[] _rootPath;   // per bildruta: rotens plats i sidled, i meter, från bildruta 0
        private readonly bool[] _rootKnown;
        private readonly Vector3 _firstRoot;    // rotens plats i bildruta 0, i filens enhet

        private readonly int _frameCount;    // bildrutor per varv: alla i filen
        private readonly float _turnPerLoop; // radianer som varje varv vrids, kring den lodräta axeln
        private readonly Vector3 _loopStep;  // från bildruta 0 till bildrutan efter den sista, i sidled, i filen

        private double _walkedAt = double.NaN; // tiden för det delsteg som kroppen senast flyttades längs vägen i

        // Målen för bildrutan där den nuvarande blandningen börjar och för nästa, räknade när bildrutan byts.
        private long _poseFrame = long.MinValue;
        private long? _loop;                 // varvet som kroppen senast drogs i; när det byts flyttas lederna direkt
        private readonly Vector3[] _poseFrom, _poseTo, _targets;

        // Hoppet till ett nytt varv, se JumpAtNewLoop och SettleAfterJump: tiden för delsteget det gjordes i, varje leds
        // förflyttning under delsteget före hoppet, och hur många gånger SettleAfterJump har anropats i delsteget.
        private double _jumpedAt = double.NaN;
        private readonly Vector3[] _beforeJump;
        private int _settleCalls;

        private float _strength = DefaultStrength, _damping = DefaultDamping;

        /// <summary>
        /// Rörelsen i scenen (SceneConstraintType.Motion) som styrkan och dämpningen läses från, i varje delsteg, så att en
        /// ändring i den, t.ex. i editorns egenskapsfönster, gäller direkt i en simulering som redan går. Null läser dem
        /// från <see cref="Strength"/> och <see cref="Damping"/> som de sattes här.
        /// </summary>
        public SceneConstraint? Settings { get; set; }

        /// <summary>
        /// Hur stor del av avståndet till målet som tas bort i varje delsteg, från 0 (av) till 1: rörelsens i scenen när
        /// <see cref="Settings"/> är satt, och då sätter en ändring här den.
        /// </summary>
        public float Strength
        {
            get => Settings?.Strength ?? _strength;
            set { _strength = value; if (Settings != null) Settings.Strength = value; }
        }

        /// <summary>Dämpningen som gäller om inget annat väljs: ingen.</summary>
        public const float DefaultDamping = 0f;

        /// <summary>
        /// Hur mycket av skakningarna inne i kroppen, hastigheten i förhållande till kroppens gemensamma, som tas bort
        /// per sekund, se klassens beskrivning; 0 dämpar inte. Rörelsens i
        /// scenen när <see cref="Settings"/> är satt, och då sätter en ändring här den.
        /// </summary>
        public float Damping
        {
            get => Settings?.Damping ?? _damping;
            set { _damping = value; if (Settings != null) Settings.Damping = value; }
        }

        private double _dampedAt = double.NaN; // tiden för det delsteg som kroppen senast dämpades i

        // ---- Gränser ----

        /// <summary>Den största fart som en Verlet i kroppen får ha, i m/s, om inget annat väljs.</summary>
        public const float DefaultMaxSpeed = 10f;

        /// <summary>Hur långt rörelsen högst får flytta en Verlet i kroppen per delsteg, i meter, om inget annat väljs.</summary>
        public const float DefaultMaxMovePerSubStep = 0.01f;

        /// <summary>
        /// Den största fart som roten och lederna får ha, i m/s. Sist i varje delsteg, efter alla constraints, kortas
        /// förflyttningen för en Verlet som går fortare till den här farten, utan att kroppens gemensamma hastighet ändras; se
        /// <see cref="LimitSpeed"/>. 0 eller mindre stänger av gränsen. 10 m/s räcker för att gå och för att falla
        /// från skålens kant till botten, men stoppar de stötar som annars kastade iväg kroppen.
        /// </summary>
        public float MaxSpeed { get; set; } = DefaultMaxSpeed;

        /// <summary>
        /// Hur långt rörelsen högst får flytta en Verlet i kroppen per delsteg, i meter: dragningen mot målen, fördelad
        /// på delstegets varv, och hoppet till ett nytt varv, som sprids över flera delsteg om det är längre. 1 cm per
        /// delsteg av 1/480 s är 4,8 m/s. 0 eller mindre stänger av gränsen. Förflyttningen längs filens väg, som går
        /// lika långt för hela kroppen, räknas inte.
        /// </summary>
        public float MaxMovePerSubStep { get; set; } = DefaultMaxMovePerSubStep;

        // Det som är kvar av hoppet till det nya varvet för varje led, som sprids över de närmaste delstegen.
        private readonly Vector3[] _jumpLeft;

        // ---- Kroppens riktning ----

        /// <summary>
        /// Om gången ska följa kroppens egen riktning: i varje delsteg mäts hur kroppen är vriden runt den lodräta axeln, och
        /// ledernas mål och stegen längs filens väg räknas från den riktningen, se <see cref="FollowHeading"/>. Rörelsen
        /// vrider alltså aldrig kroppen; det gör bara fysiken, till exempel kollisionerna. Av som standard, då riktningen
        /// alltid är filens; editorns Test > Iterate slår på den.
        /// </summary>
        public bool FollowBody { get; set; }

        /// <summary>
        /// Fötternas grepp med <see cref="FollowBody"/>: på så många sekunder bromsas 63 % av den vågräta fart som kroppen
        /// glider med utöver sina steg, medan den står på något. Se <see cref="Grip"/>. 0 ger inget grepp.
        /// </summary>
        public float GripSeconds { get; set; } = 0.5f;

        private Vector3 _lastCommon;               // kroppens gemensamma förflyttning i förra delsteget
        private float _support;                    // hur mycket av tyngden som underlaget bär, utjämnat, 0–1
        private double _grippedAt = double.NaN;

        /// <summary>Det som <see cref="Grip"/> minns mellan delstegen; sparas och ställs tillbaka med <see cref="Steer"/>.</summary>
        public (Vector3 Common, float Support) GripState
        {
            get => (_lastCommon, _support);
            set => (_lastCommon, _support) = value;
        }

        private float _steer;                  // radianer, se Steer
        private double _steeredAt = double.NaN; // tiden för det delsteg som riktningen senast mättes i

        /// <summary>
        /// Hur mycket hela rörelsen är vriden runt den lodräta axeln utöver varvens egen vridning, i radianer, mellan −π och
        /// π: ledernas mål och förflyttningen längs filens väg vrids lika mycket. Med <see cref="FollowBody"/>
        /// är det kroppens egen riktning, mätt i varje delsteg; kan sättas, t.ex. när ett sparat läge ställs tillbaka.
        /// </summary>
        public float Steer
        {
            get => _steer;
            set
            {
                float steer = float.IsFinite(value) ? Wrap(value) : 0f;
                if (steer == _steer) return;
                _steer = steer;
                _poseFrame = long.MinValue; // ställningarna räknas om med den nya vridningen
            }
        }

        /// <summary>Antalet bildrutor i filen, alltså i varje varv.</summary>
        public int FrameCount => _frameCount;

        /// <summary>Rot-Verletens position, där kroppen är.</summary>
        public Vector3 RootPosition => _root.Position;

        /// <summary>Kroppens leder med sina namn i rörelsen, roten först.</summary>
        public IEnumerable<(string Name, Verlet Verlet)> Body =>
            _names.Zip(_joints).Prepend((SceneMotion.RootName, _root));

        /// <summary>Hur mycket varje varv vrids kring den lodräta axeln, i radianer.</summary>
        public float TurnPerLoop => _turnPerLoop;

        /// <summary>Kroppens lägsta punkt i höjdled: den lägsta ledens undersida, i meter.</summary>
        public float LowestY => _joints.Append(_root).Min(v => v.Position.Y - v.Radius);

        /// <summary>
        /// Hur många bildrutor som har spelats sedan start, vid simuleringens nuvarande tid. Negativt när Previous
        /// har backat förbi första bildrutan.
        /// </summary>
        public long PlayedFrames =>
            _frameCount > 1 && _motion.FrameRate > 0 ? (long)Math.Floor(_simulation.Time * _motion.FrameRate + FrameEpsilon) : 0;

        /// <summary>Bildrutan i filen som spelas nu, räknad från 0.</summary>
        public int FrameIndex => FrameOf(PlayedFrames);

        /// <summary>Varvet som spelas nu, räknat från 0. Negativt före det första.</summary>
        public long Loop => LoopOf(PlayedFrames);

        /// <summary>
        /// Hur många sekunder simuleringen ska stega för att komma exakt till början av nästa bildruta. Står den
        /// mitt i en bildruta blir det resten av den. En rörelse med bara en bildruta stegar en bildrutas tid.
        /// </summary>
        public double SecondsToNextFrame
        {
            get
            {
                double rate = _motion.FrameRate > 0 ? _motion.FrameRate : 120;
                if (_frameCount <= 1) return 1 / rate;
                return Math.Max((PlayedFrames + 1) / rate - _simulation.Time, 1e-6 / rate);
            }
        }

        /// <param name="joints">Kroppens leder utom roten, med sina namn i rörelsen.</param>
        public MotionConstraint(VerletSimulation.Simulation simulation, SceneMotion motion, Verlet root,
                           IReadOnlyList<(string name, Verlet verlet)> joints) : base(root, root)
        {
            _simulation = simulation;
            _motion = motion;
            _root = root;
            _names = [.. joints.Select(j => j.name)];
            _joints = [.. joints.Select(j => j.verlet)];
            _poseFrom = new Vector3[_joints.Length];
            _poseTo = new Vector3[_joints.Length];
            _targets = new Vector3[_joints.Length];
            _beforeJump = new Vector3[_joints.Length];
            _jumpLeft = new Vector3[_joints.Length];
            _frameCount = Math.Max(1, motion.Frames.Count);
            _offsets = new Vector3[]?[_frameCount];
            _rootPath = new Vector3[_frameCount];
            _rootKnown = new bool[_frameCount];
            if (motion.Frames.Count > 0) _firstRoot = motion.JointPositions(0)[SceneMotion.RootName];

            if (_frameCount >= 2)
            {
                // Bildrutan efter den sista: roten fortsätter lika långt som mellan de två sista.
                Vector3 last = RootAt(_frameCount - 1);
                _loopStep = last + (last - RootAt(_frameCount - 2));

                // Vridningen per varv: hur mycket gångriktningen har vridits från varvets början till dess slut,
                // mätt på rotens väg under en halvsekund. Står kroppen still i filen vrids inget.
                int span = Math.Clamp((int)Math.Round((motion.FrameRate > 0 ? motion.FrameRate : 120) / 2), 1, _frameCount - 1);
                Vector3 start = RootAt(span) - RootAt(0), end = last - RootAt(_frameCount - 1 - span);
                const float minTravel = 0.01f; // meter
                if (start.Length() > minTravel && end.Length() > minTravel)
                    _turnPerLoop = Wrap(MathF.Atan2(end.X, end.Z) - MathF.Atan2(start.X, start.Z));
            }
            if (!float.IsFinite(_turnPerLoop) || motion.Planar) _turnPerLoop = 0f; // en rörelse i 2D går rakt fram
            if (!float.IsFinite(_loopStep.X) || !float.IsFinite(_loopStep.Z)) _loopStep = Vector3.Zero;
        }

        /// <summary>
        /// Tar reda på åt vilket håll en kropp i 2D står när simuleringen byggs, och sätter <see cref="Steer"/> efter det, t.ex.
        /// när testet byggs om efter att kroppen har vridits runt. Det syns på lederna i <paramref name="bends"/> (A, leden, B) som
        /// i hela filen är böjda åt samma sida, som knän och fotleder: är alla böjda åt andra sidan är kroppen vänd. Är bara
        /// några det, som i scener sparade när kroppen gick baklänges, kan de inte byta sida i planet av sig själva. Då ställs
        /// kroppen i filens första ställning, där den står, med den lägsta punkten på samma höjd.
        /// </summary>
        public void AlignAtStart(IEnumerable<(Verlet A, Verlet Joint, Verlet B)> bends)
        {
            if (!_motion.Planar || _joints.Any(j => j.InverseMass <= 0f)) return;
            const float clear = 0.05f; // sinus för en böj som syns tydligt åt en sida
            var frames = Enumerable.Range(0, _frameCount).Where(f => f % Math.Max(1, _frameCount / 60) == 0).Select(Offsets).ToArray();
            int same = 0, turned = 0;
            foreach (var (a, joint, b) in bends)
            {
                int ia = Array.IndexOf(_joints, a), ij = Array.IndexOf(_joints, joint), ib = Array.IndexOf(_joints, b);
                if (ia < 0 && a != _root || ij < 0 && joint != _root || ib < 0 && b != _root) continue;
                Vector3 In(Vector3[] pose, int i) => i < 0 ? Vector3.Zero : pose[i];
                var inFile = Array.ConvertAll(frames, p => Side(In(p, ia) - In(p, ij), In(p, ib) - In(p, ij)));
                int side = inFile.All(s => s > clear) ? 1 : inFile.All(s => s < -clear) ? -1 : 0;
                float now = Side(a.Position - joint.Position, b.Position - joint.Position) * side;
                if (now > clear) same++;
                else if (now < -clear) turned++;
            }
            if (turned == 0) return;
            if (same == 0) { Steer = -MathF.PI; return; }

            float lowest = LowestY;
            var pose = new Vector3[_joints.Length];
            Pose(PlayedFrames, pose);
            for (int i = 0; i < _joints.Length; i++) _joints[i].Position = _root.Position + pose[i];
            var up = new Vector3(0f, lowest - LowestY, 0f);
            foreach (var verlet in _joints.Append(_root))
            {
                if (verlet.InverseMass > 0f) verlet.Position += up;
                verlet.PreviousPosition = verlet.Position;
            }

            // Sinus för vinkeln från u till v sedd från sidan: tecknet säger åt vilken sida leden är böjd.
            static float Side(Vector3 u, Vector3 v) =>
                (u.X * v.Y - u.Y * v.X) / MathF.Max(1e-9f, MathF.Sqrt((u.X * u.X + u.Y * u.Y) * (v.X * v.X + v.Y * v.Y)));
        }

        /// <summary>
        /// Om rörelsen är avstängd: då drar, flyttar, vänder och dämpar den inte kroppen, som bara följer fysiken och
        /// faller ihop. Farten är fortfarande begränsad till <see cref="MaxSpeed"/>. Sätts till sant av
        /// <see cref="Release"/>; kan sättas när ett sparat läge ställs tillbaka.
        /// </summary>
        public bool Released { get; set; }

        /// <summary>
        /// Stänger av rörelsen, se <see cref="Released"/>. Kroppen behåller sin verkliga fart: de egna stegen längs filens
        /// väg, som annars inte syns i Verletarnas hastighet, blir en del av den, så att en gående kropp inte tvärstannar.
        /// </summary>
        public void Release()
        {
            if (Released) return;
            Released = true;
            Array.Clear(_jumpLeft);
            float subStep = _simulation.SubStepLength;
            if (_root.InverseMass <= 0f || !(subStep > 0f)) return;
            Vector3 step = PathAt(_simulation.Time) - PathAt(_simulation.Time - subStep);
            foreach (var verlet in _joints.Append(_root))
                if (verlet.InverseMass > 0f) verlet.PreviousPosition -= step;
        }

        public override void Solve()
        {
            if (Released) return;
            Damp();
            float strength = Math.Clamp(Strength, 0f, 1f);
            if (strength <= 0f) return;
            // Samma andel per delsteg oavsett antal varv: (1 − a)^varv = 1 − Strength.
            int rounds = Math.Max(1, _simulation.SolverIterations);
            float alpha = strength >= 1f ? 1f : 1f - MathF.Pow(1f - strength, 1f / rounds);

            FollowHeading();
            JumpAtNewLoop();
            ContinueJump();
            Walk();
            Grip();

            Targets();
            float wRoot = _root.InverseMass;
            // Varje varv får flytta en Verlet en del av gränsen per delsteg, så att hela delsteget håller sig inom den.
            float maxMove = MaxMovePerSubStep > 0f ? MaxMovePerSubStep / rounds : float.PositiveInfinity;
            for (int i = 0; i < _joints.Length; i++)
            {
                var joint = _joints[i];
                float wJoint = joint.InverseMass;
                float wSum = wJoint + wRoot;
                if (wSum <= 0f) continue;
                Vector3 error = _targets[i] - (joint.Position - _root.Position);
                Vector3 correction = error * (alpha / wSum);
                // Den Verlet som flyttas längst, leden eller roten, får inte flyttas längre än gränsen.
                float longest = correction.Length() * MathF.Max(wJoint, wRoot);
                if (longest > maxMove) correction *= maxMove / longest;
                joint.Position += correction * wJoint;
                _root.Position -= correction * wRoot;
            }
        }

        /// <summary>Kortar <paramref name="move"/> så att den är högst <paramref name="max"/> lång.</summary>
        private static Vector3 Clamp(Vector3 move, float max)
        {
            float length = move.Length();
            return length > max && length > 0f ? move * (max / length) : move;
        }

        /// <summary>
        /// Sist i varje delsteg, efter alla constraints: en Verlet i kroppen som går fortare än <see cref="MaxSpeed"/> får
        /// sin förflyttning under delsteget kortad till den farten, genom att förra positionen flyttas. Positionen ändras inte,
        /// så inga constraints bryts. Det som kortas bort fördelas på hela kroppen, så att dess gemensamma hastighet är
        /// densamma: annars gav en arm eller fot som ryckte till en knuff åt hela kroppen, i Body1.json 1,3 m/s bakåt redan
        /// i luften. Bara när kroppen som helhet går fortare än gränsen bromsas den.
        /// </summary>
        private void LimitSpeed()
        {
            float max = MaxSpeed;
            if (!(max > 0f)) return;
            float maxStep = max * _simulation.SubStepLength;
            var moving = _joints.Append(_root).Where(v => v.InverseMass > 0f).ToArray();
            if (!moving.Any(v => Vector3.DistanceSquared(v.Position, v.PreviousPosition) > maxStep * maxStep)) return;

            var steps = Array.ConvertAll(moving, v => v.Position - v.PreviousPosition);
            Vector3 common = Clamp(Momentum(out float mass) / mass, maxStep);
            // Fördelningen kan föra en Verlet lite över gränsen igen, så det görs i några varv. Den görs sist, så att den
            // gemensamma hastigheten alltid stämmer.
            for (int round = 0; round < 8; round++)
            {
                Vector3 sum = Vector3.Zero;
                for (int i = 0; i < steps.Length; i++)
                {
                    steps[i] = Clamp(steps[i], maxStep);
                    sum += steps[i] * moving[i].Mass;
                }
                Vector3 missing = common - sum / mass;
                for (int i = 0; i < steps.Length; i++) steps[i] += missing;
                if (missing.Length() <= 1e-3f * maxStep) break;
            }
            for (int i = 0; i < steps.Length; i++) moving[i].PreviousPosition = moving[i].Position - steps[i];
        }

        /// <summary>
        /// Dämpar skakningar inne i kroppen en gång per delsteg: varje Verlets hastighet räknat från kroppens gemensamma
        /// hastighet, massviktad över roten och lederna, krymps med exp(−Damping · delstegets längd). Den gemensamma
        /// hastigheten, alltså hur hela kroppen går, faller och glider, dämpas inte. Tunga Verlets rörs inte och räknas
        /// inte in.
        /// </summary>
        private void Damp()
        {
            double now = _simulation.Time;
            if (now == _dampedAt) return;
            _dampedAt = now;
            float damping = Damping; // läses i varje delsteg, se Settings
            if (!(damping > 0f) || !float.IsFinite(damping)) return;
            float keep = MathF.Exp(-damping * _simulation.SubStepLength);
            Vector3 momentum = Momentum(out float mass);
            if (!(mass > 0f)) return;
            Vector3 common = momentum / mass; // kroppens gemensamma förflyttning under delsteget
            foreach (var verlet in _joints.Append(_root))
            {
                if (verlet.InverseMass <= 0f) continue;
                Vector3 own = verlet.Position - verlet.PreviousPosition - common;
                verlet.Position = verlet.PreviousPosition + common + own * keep;
            }
        }

        /// <summary>
        /// Mäter kroppens riktning en gång per delsteg, när <see cref="FollowBody"/> är på, och sätter <see cref="Steer"/> till
        /// den: den vridning runt den lodräta axeln som bäst för filens ställning till ledernas verkliga platser, räknat från
        /// roten med minsta kvadratmetoden över x och z. Målen vrids alltså med kroppen, så att dragningen mot dem inte vrider
        /// den tillbaka, och stegen går dit kroppen pekar. Medan lederna hoppar till ett nytt varv mäts inget, och inte heller
        /// om ställningen skiljer sig så mycket att den hellre passar bakvänd; då behålls riktningen.
        /// </summary>
        private void FollowHeading()
        {
            double now = _simulation.Time;
            if (now == _steeredAt) return;
            _steeredAt = now;
            if (!FollowBody || _jumpLeft.Any(j => j != Vector3.Zero)) return;
            Targets();
            float cross = 0f, dot = 0f;
            for (int i = 0; i < _joints.Length; i++)
            {
                Vector3 target = _targets[i], actual = _joints[i].Position - _root.Position;
                cross += target.Z * actual.X - target.X * actual.Z;
                dot += target.X * actual.X + target.Z * actual.Z;
            }
            if (dot > 0f) Steer = _steer + MathF.Atan2(cross, dot);
        }

        /// <summary>
        /// Flyttar hela kroppen i sidled lika mycket som filens rot går under delsteget, en gång per delsteg.
        /// Förra positionen flyttas lika mycket, så att förflyttningen inte blir en hastighet som kroppen behåller:
        /// gravitationen och skålen bestämmer resten. Görs inte med låst rot.
        /// </summary>
        private void Walk()
        {
            double now = _simulation.Time;
            if (now == _walkedAt) return;
            _walkedAt = now;
            if (_root.InverseMass <= 0f || _frameCount <= 1) return;
            Vector3 move = PathAt(now) - PathAt(now - _simulation.SubStepLength);
            Move(move);
        }

        /// <summary>
        /// Fötternas grepp, en gång per delsteg med <see cref="FollowBody"/>: den vågräta delen av kroppens gemensamma
        /// hastighet, alltså glidningen utöver stegen, krymps med exp(−delsteg / <see cref="GripSeconds"/>), så att kroppen går
        /// dit den pekar i stället för att glida som på is. Bara så stor del som underlaget bär: i fritt fall ökar farten
        /// nedåt med hela gravitationen och då finns inget grepp. Alla Verlets bromsas lika mycket, så att ingen vrids.
        /// </summary>
        private void Grip()
        {
            double now = _simulation.Time;
            if (now == _grippedAt) return;
            _grippedAt = now;
            float subStep = _simulation.SubStepLength, fall = -_simulation.Gravity.Y * subStep * subStep;
            if (!FollowBody || !(GripSeconds > 0f) || !(fall > 0f)) return;
            Vector3 momentum = Momentum(out float mass);
            if (!(mass > 0f)) return;
            Vector3 common = momentum / mass;
            float carried = Math.Clamp(1f + (common.Y - _lastCommon.Y) / fall, 0f, 1f);
            _lastCommon = common;
            _support += (carried - _support) * (1f - MathF.Exp(-subStep / 0.1f));
            Vector3 slowed = Flat(common) * ((1f - MathF.Exp(-subStep / GripSeconds)) * _support);
            foreach (var verlet in _joints.Append(_root))
                if (verlet.InverseMass > 0f) verlet.PreviousPosition += slowed;
        }

        /// <summary>Flyttar roten och alla rörliga leder, både position och förra position.</summary>
        private void Move(Vector3 move)
        {
            if (move == Vector3.Zero) return;
            _root.Position += move;
            _root.PreviousPosition += move;
            foreach (var joint in _joints)
            {
                if (joint.InverseMass <= 0f) continue;
                joint.Position += move;
                joint.PreviousPosition += move;
            }
        }

        /// <summary>Rotens plats i sidled på filens väg vid en tid, blandad mellan bildrutorna.</summary>
        private Vector3 PathAt(double time)
        {
            double rate = _motion.FrameRate > 0 ? _motion.FrameRate : 120;
            long played = (long)Math.Floor(time * rate + FrameEpsilon);
            float t = (float)Math.Clamp(time * rate - played, 0, 1);
            return Vector3.Lerp(PathOf(played), PathOf(played + 1), t);
        }

        /// <summary>Rotens plats i sidled på filens väg i bildrutan <paramref name="played"/>, med varvets flytt och vridning.</summary>
        private Vector3 PathOf(long played)
        {
            long loop = LoopOf(played);
            return LoopStart(loop) + Vector3.Transform(RootAt(FrameOf(played)), Turn(loop));
        }

        /// <summary>
        /// När ett nytt varv börjar flyttas varje led direkt lika mycket som dess mål flyttas från sista bildrutan
        /// till den första, med hastigheten kvar, i stället för att dras dit. Filens sista och första bildruta har
        /// benen och armarna i motsatta steg, upp till 76 cm isär i 07_01, och om lederna drogs igenom varandra på
        /// en bildruta skulle hela kroppen vridas runt. Ett varv bakåt, som efter Previous, flyttar inget.
        /// </summary>
        private void JumpAtNewLoop()
        {
            long loop = Loop;
            long? before = _loop;
            _loop = loop;
            if (before is not { } last || loop != last + 1 || _frameCount <= 1) return;
            long first = loop * _frameCount;
            var from = new Vector3[_joints.Length];
            var to = new Vector3[_joints.Length];
            Pose(first - 1, from);
            Pose(first, to);
            // Hoppet görs av ContinueJump, högst MaxMovePerSubStep per delsteg.
            for (int i = 0; i < _joints.Length; i++) _jumpLeft[i] += to[i] - from[i];
        }

        /// <summary>
        /// Flyttar varje led en bit av det som är kvar av hoppet till det nya varvet, en gång per delsteg: högst
        /// <see cref="MaxMovePerSubStep"/>, så att ett långt hopp sprids över några delsteg i stället för att göras på ett.
        /// Positionen och förra positionen flyttas lika mycket, så att hoppet i sig inte blir en hastighet, och
        /// <see cref="SettleAfterJump"/> tar efter delsteget bort den hastighet som de andra constraints annars ger.
        /// </summary>
        private void ContinueJump()
        {
            double now = _simulation.Time;
            if (now == _jumpedAt) return;
            float max = MaxMovePerSubStep > 0f ? MaxMovePerSubStep : float.PositiveInfinity;
            bool any = false;
            for (int i = 0; i < _joints.Length; i++)
            {
                if (_jumpLeft[i] == Vector3.Zero) continue;
                if (_joints[i].InverseMass <= 0f) { _jumpLeft[i] = Vector3.Zero; continue; }
                if (!any)
                {
                    any = true;
                    _jumpedAt = now;
                    _settleCalls = 0;
                    for (int k = 0; k < _joints.Length; k++) _beforeJump[k] = _joints[k].Position - _joints[k].PreviousPosition;
                }
                Vector3 piece = Clamp(_jumpLeft[i], max);
                _jumpLeft[i] -= piece;
                if (_jumpLeft[i].LengthSquared() < 1e-12f) _jumpLeft[i] = Vector3.Zero;
                _joints[i].Position += piece;
                _joints[i].PreviousPosition += piece;
            }
        }

        /// <summary>
        /// En constraint som ska ligga sist i simuleringen, efter alla andra, och som efter ett hopp till ett nytt varv tar
        /// bort den hastighet som hoppet annars ger lederna; se <see cref="SettleAfterJump"/>.
        /// TestScene.DriveTowardsMotion lägger till den.
        /// </summary>
        public Constraint CreateSettle() => new Settle(this);

        private sealed class Settle(MotionConstraint drive) : Constraint(drive.A, drive.B)
        {
            public override void Solve() => drive.EndOfIteration();
        }

        // Hur många gånger EndOfIteration har anropats i delsteget, och i vilket delsteg.
        private int _endCalls;
        private double _endAt = double.NaN;

        /// <summary>
        /// Sist i varje varv av constraints. Efter det sista varvet i delsteget: först <see cref="SettleAfterJump"/>, om
        /// lederna hoppade i delsteget, och sedan <see cref="LimitSpeed"/>.
        /// </summary>
        private void EndOfIteration()
        {
            double now = _simulation.Time;
            if (now != _endAt) { _endAt = now; _endCalls = 0; }
            SettleAfterJump();
            if (++_endCalls == Math.Max(1, _simulation.SolverIterations)) LimitSpeed();
        }

        /// <summary>
        /// Efter det sista varvet i det delsteg där lederna hoppade till ett nytt varv: varje led får tillbaka den
        /// förflyttning per delsteg, alltså den hastighet, den hade före hoppet. Den hoppade ställningen passar inte helt
        /// ihop med benen och vinklarna, eftersom lederna släpar efter sina mål, och de andra constraints flyttar dem
        /// tillbaka upp till en decimeter. De flyttar bara positionen, så utan det här blev flytten en
        /// hastighet på upp till 90 m/s i ett delsteg vid varje nytt varv, som kroppen sedan studsade av.
        /// </summary>
        private void SettleAfterJump()
        {
            if (_simulation.Time != _jumpedAt) return;
            if (++_settleCalls < Math.Max(1, _simulation.SolverIterations)) return;
            // Kroppens rörelsemängd, roten och lederna, ska vara densamma efteråt: bara hastigheten inne i kroppen tas
            // bort, inte hur hela kroppen rör sig. Annars knuffade varje nytt varv hela kroppen, mest uppåt.
            Vector3 before = Momentum(out float mass);
            for (int i = 0; i < _joints.Length; i++)
                if (_joints[i].InverseMass > 0f) _joints[i].PreviousPosition = _joints[i].Position - _beforeJump[i];
            if (mass > 0f)
            {
                Vector3 change = (Momentum(out _) - before) / mass;
                foreach (var verlet in _joints.Append(_root))
                    if (verlet.InverseMass > 0f) verlet.PreviousPosition += change;
            }
            _jumpedAt = double.NaN;
        }

        /// <summary>Kroppens rörelsemängd i delsteget, massa gånger förflyttning, summerad över roten och de rörliga lederna.</summary>
        private Vector3 Momentum(out float mass)
        {
            Vector3 momentum = Vector3.Zero;
            mass = 0f;
            foreach (var verlet in _joints.Append(_root))
            {
                if (verlet.InverseMass <= 0f) continue;
                momentum += (verlet.Position - verlet.PreviousPosition) * verlet.Mass;
                mass += verlet.Mass;
            }
            return momentum;
        }

        /// <summary>
        /// Fyller _targets med varje leds mål, räknat från roten, vid simuleringens nuvarande tid. Mellan två
        /// bildrutor blandas de efter tiden.
        /// </summary>
        private void Targets()
        {
            double rate = _motion.FrameRate > 0 ? _motion.FrameRate : 120;
            long played = PlayedFrames;
            float t = _frameCount > 1 ? (float)Math.Clamp(_simulation.Time * rate - played, 0, 1) : 0f;
            if (played != _poseFrame)
            {
                _poseFrame = played;
                Pose(played, _poseFrom);
                Pose(played + 1, _poseTo);
                // Under den sista bildrutan står ställningen kvar; den första i nästa varv tas direkt, av JumpAtNewLoop.
                if (_frameCount > 1 && FrameOf(played) == _frameCount - 1) Array.Copy(_poseFrom, _poseTo, _poseTo.Length);
            }
            for (int i = 0; i < _targets.Length; i++) _targets[i] = Vector3.Lerp(_poseFrom[i], _poseTo[i], t);
        }

        /// <summary>
        /// Fyller <paramref name="pose"/> med varje leds mål, räknat från roten, i bildrutan <paramref name="played"/>
        /// räknad från start: filens bildruta i varvet, vriden med varvet.
        /// </summary>
        private void Pose(long played, Vector3[] pose)
        {
            if (_frameCount <= 1) played = 0;
            long loop = LoopOf(played);
            int frame = FrameOf(played);
            var current = Offsets(frame);
            var turn = Turn(loop);
            for (int i = 0; i < pose.Length; i++) pose[i] = Vector3.Transform(current[i], turn);
        }

        /// <summary>Vridningen för ett varv kring den lodräta axeln, plus styrningens vridning, se <see cref="Steer"/>.</summary>
        private Quaternion Turn(long loop) =>
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(loop * (double)_turnPerLoop % (2 * Math.PI)) + _steer);

        /// <summary>Var ett varvs bildruta 0 har sin rot i sidled, räknat från första varvets: varvens steg i rad.</summary>
        private Vector3 LoopStart(long loop)
        {
            if (_loopStep == Vector3.Zero) return Vector3.Zero;
            Vector3 sum = Vector3.Zero;
            for (long j = 0; j < loop; j++) sum += Vector3.Transform(_loopStep, Turn(j));
            for (long j = loop; j < 0; j++) sum -= Vector3.Transform(_loopStep, Turn(j));
            return sum;
        }

        private long LoopOf(long played) => (long)Math.Floor(played / (double)_frameCount);

        private int FrameOf(long played) => (int)(((played % _frameCount) + _frameCount) % _frameCount);

        /// <summary>En vinkel i radianer flyttad till mellan −π och π.</summary>
        private static float Wrap(float angle) =>
            angle - 2f * MathF.PI * MathF.Floor((angle + MathF.PI) / (2f * MathF.PI));

        private static Vector3 Flat(Vector3 v) => new(v.X, 0f, v.Z);

        /// <summary>
        /// Hoppar till bildrutan <paramref name="played"/>, räknad från start, som kan vara negativ: simuleringens tid
        /// ställs på dess början, kroppen flyttas i sidled lika långt som filens väg mellan tiderna, och varje led
        /// ställs i filens ställning för den, räknat från roten, stillastående. Används av Previous när det inte
        /// finns något sparat tillstånd att gå tillbaka till.
        /// </summary>
        public void JumpTo(long played)
        {
            if (_motion.FrameRate <= 0) return;
            double time = played / _motion.FrameRate;
            if (_root.InverseMass > 0f && _frameCount > 1) Move(PathAt(time) - PathAt(_simulation.Time));
            _simulation.SetTime(time);
            var pose = new Vector3[_joints.Length];
            Pose(played, pose);
            for (int i = 0; i < _joints.Length; i++)
            {
                if (_joints[i].InverseMass <= 0f) continue;
                _joints[i].Position = _root.Position + pose[i];
                _joints[i].PreviousPosition = _joints[i].Position;
                _joints[i].Velocity = Vector3.Zero;
            }
            _root.PreviousPosition = _root.Position;
            _root.Velocity = Vector3.Zero;
            _poseFrame = long.MinValue;
            _loop = LoopOf(played);
            _walkedAt = double.NaN;
            _dampedAt = double.NaN;
            Array.Clear(_jumpLeft);
        }

        /// <summary>
        /// Glömmer vilken bildruta, vilket varv och vilket delsteg dragningen senast räknade med, så att den fortsätter
        /// som nyskapad från simuleringens tid. Används av Test > Reset View, efter att simuleringen har ställts tillbaka.
        /// </summary>
        public void Reset()
        {
            _jumpedAt = double.NaN;
            _poseFrame = long.MinValue;
            _loop = null;
            _walkedAt = double.NaN;
            _dampedAt = double.NaN;
            _steeredAt = double.NaN;
            _grippedAt = double.NaN;
            _lastCommon = Vector3.Zero;
            _support = 0f;
            _endAt = double.NaN;
            Array.Clear(_jumpLeft);
        }

        /// <summary>Rotens plats i sidled i en bildruta i filen, i meter, räknat från bildruta 0.</summary>
        private Vector3 RootAt(int frame)
        {
            if (!_rootKnown[frame]) Offsets(frame);
            return _rootPath[frame];
        }

        /// <summary>Varje leds avstånd från roten i en bildruta i filen, i meter. Sparar också rotens plats.</summary>
        private Vector3[] Offsets(int frame)
        {
            if (_offsets[frame] is { } known) return known;
            var positions = _motion.JointPositions(frame);
            var root = positions[SceneMotion.RootName];
            float scale = (float)_motion.Scale;
            var offsets = new Vector3[_names.Length];
            for (int i = 0; i < _names.Length; i++)
                offsets[i] = positions.TryGetValue(_names[i], out var p) ? (p - root) * scale : _joints[i].Position - _root.Position;
            _rootPath[frame] = Flat((root - _firstRoot) * scale);
            _rootKnown[frame] = true;
            return _offsets[frame] = offsets;
        }
    }
}

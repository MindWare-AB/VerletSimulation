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
    /// <b>Dämpningen.</b> <see cref="Damping"/> bromsar bara kroppens egna Verlets, roten och lederna, en gång per
    /// delsteg: hur långt var och en har rört sig under delsteget krymps med exp(−Damping · delstegets längd), så att
    /// de tappar den andelen av sin hastighet per sekund. Förflyttningen längs filens väg dämpas inte, och inte heller
    /// något utanför kroppen. 0 dämpar inte.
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
        /// Hur mycket av kroppens hastighet som tas bort per sekund, se klassens beskrivning; 0 dämpar inte. Rörelsens i
        /// scenen när <see cref="Settings"/> är satt, och då sätter en ändring här den.
        /// </summary>
        public float Damping
        {
            get => Settings?.Damping ?? _damping;
            set { _damping = value; if (Settings != null) Settings.Damping = value; }
        }

        private double _dampedAt = double.NaN; // tiden för det delsteg som kroppen senast dämpades i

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
            if (!float.IsFinite(_turnPerLoop)) _turnPerLoop = 0f;
            if (!float.IsFinite(_loopStep.X) || !float.IsFinite(_loopStep.Z)) _loopStep = Vector3.Zero;
        }

        public override void Solve()
        {
            Damp();
            float strength = Math.Clamp(Strength, 0f, 1f);
            if (strength <= 0f) return;
            // Samma andel per delsteg oavsett antal varv: (1 − a)^varv = 1 − Strength.
            int rounds = Math.Max(1, _simulation.SolverIterations);
            float alpha = strength >= 1f ? 1f : 1f - MathF.Pow(1f - strength, 1f / rounds);

            JumpAtNewLoop();
            Walk();

            Targets();
            float wRoot = _root.InverseMass;
            for (int i = 0; i < _joints.Length; i++)
            {
                var joint = _joints[i];
                float wJoint = joint.InverseMass;
                float wSum = wJoint + wRoot;
                if (wSum <= 0f) continue;
                Vector3 error = _targets[i] - (joint.Position - _root.Position);
                Vector3 correction = error * (alpha / wSum);
                joint.Position += correction * wJoint;
                _root.Position -= correction * wRoot;
            }
        }

        /// <summary>
        /// Dämpar kroppens egna Verlets en gång per delsteg: hur långt var och en har rört sig sedan förra delsteget
        /// krymps med exp(−Damping · delstegets längd). Tunga Verlets rörs inte.
        /// </summary>
        private void Damp()
        {
            double now = _simulation.Time;
            if (now == _dampedAt) return;
            _dampedAt = now;
            float damping = Damping; // läses i varje delsteg, se Settings
            if (!(damping > 0f) || !float.IsFinite(damping)) return;
            float keep = MathF.Exp(-damping * _simulation.SubStepLength);
            foreach (var verlet in _joints.Append(_root))
            {
                if (verlet.InverseMass <= 0f) continue;
                verlet.Position = verlet.PreviousPosition + (verlet.Position - verlet.PreviousPosition) * keep;
            }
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
            for (int i = 0; i < _joints.Length; i++)
            {
                if (_joints[i].InverseMass <= 0f) continue;
                Vector3 jump = to[i] - from[i];
                _joints[i].Position += jump;
                _joints[i].PreviousPosition += jump;
            }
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

        /// <summary>Vridningen för ett varv kring den lodräta axeln.</summary>
        private Quaternion Turn(long loop) =>
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(loop * (double)_turnPerLoop % (2 * Math.PI)));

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
        }

        /// <summary>
        /// Glömmer vilken bildruta, vilket varv och vilket delsteg dragningen senast räknade med, så att den fortsätter
        /// som nyskapad från simuleringens tid. Används av Test > Reset View, efter att simuleringen har ställts tillbaka.
        /// </summary>
        public void Reset()
        {
            _poseFrame = long.MinValue;
            _loop = null;
            _walkedAt = double.NaN;
            _dampedAt = double.NaN;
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

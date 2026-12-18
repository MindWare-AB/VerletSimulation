using System.Numerics;
using VerletSimulation;

namespace VerletEditor
{
    /// <summary>
    /// Fritt rörlig kamera i testsimuleringen under File > Import Motion, likt kameran i TriRandomLandscape men
    /// utan mark. Scenen visas i 3D av simuleringsfönstrets egen vy; den här klassen styr dess kamera.
    ///
    /// Kameran står i en punkt och tittar på en fokuspunkt rakt fram, på oförändrat avstånd:
    /// - vänster- och högerpil vrider den åt vänster och höger,
    /// - upp- och nerpil flyttar den framåt och bakåt i blickriktningen,
    /// - Page Up och Page Down flyttar den rakt uppåt och nedåt.
    /// Fokuspunkten följer med. Hålls en tangent nere tas ett steg var 30:e millisekund, som i
    /// TriRandomLandscape. Kameran startar rakt från sidan, med z åt höger och y uppåt, riktad mot fokuspunkten, i testfönstren
    /// skålen, så att den fyller vyn. Den står långt bort med litet synfält, så att vågräta ringar ser vågräta ut. Ges en punkt att
    /// följa flyttas kameran lika mycket som den medan simuleringen går, så att vyn behålls; testfönstren ger ingen, utan
    /// kameran står fast mot skålen. <see cref="FrameBody"/> riktar kameran mot skålens botten, där kroppen står, efter
    /// File > Open Body och när Iterate startar.
    /// Kamerans position och fokuspunkten visas i en statusrad längst ner i fönstret.
    /// </summary>
    public sealed partial class TestCamera : IMessageFilter
    {
        /// <summary>Hur många grader vänster- och högerpil vrider kameran per steg, vid vanligt synfält.</summary>
        public const float TurnDegrees = 2f;

        /// <summary>
        /// Synfältet i grader: så litet att bilden nästan blir en parallellprojektion, utan perspektivets böjda ringar.
        /// </summary>
        public const float FieldOfViewDegrees = 0.2f;

        /// <summary>Synfältet som <see cref="TurnDegrees"/> är tänkt för; ett mindre ger lika mycket mindre vridning per steg.</summary>
        private const float NormalFieldOfViewDegrees = 50f;

        /// <summary>Millisekunder mellan stegen när en tangent hålls nere.</summary>
        public const int StepInterval = 30;

        private const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101;

        private readonly Form _window;
        private readonly SimulationView _view;
        private readonly ToolStripStatusLabel _status;
        private readonly System.Windows.Forms.Timer _timer = new() { Interval = StepInterval };
        private readonly HashSet<Keys> _held = [];
        private readonly float _moveStep;
        private string _shown = "";
        private string? _pending;                          // den senaste texten, som visas vid nästa tick
        private readonly System.Windows.Forms.Timer _statusTimer = new() { Interval = 250 };

        // Kamerorna i de öppna testfönstren, för Reset View.
        private static readonly Dictionary<Form, TestCamera> Installed = [];

        // Börjar följa kroppen från där den är nu, utan att flytta kameran.
        private Action _followFromHere = () => { };

        /// <summary>Kamerans läge: fokuspunkten, vridningen, lutningen, avståndet, zoomens gränser och synfältet.</summary>
        public sealed record View(Vector3 Target, float Yaw, float Pitch, float Distance, float MinDistance, float MaxDistance, float FieldOfView);

        /// <summary>Visar eller döljer vinklarna i ett testfönster, som View > Show Angle i editorn.</summary>
        public static void ShowAngles(Form window, bool show)
        {
            if (!Installed.TryGetValue(window, out var camera)) return;
            camera._view.ShowAngles = show;
            camera._view.Invalidate();
        }

        /// <summary>Kamerans läge i ett testfönster, eller null om fönstret inte har någon.</summary>
        public static View? SaveView(Form window)
        {
            if (!Installed.TryGetValue(window, out var camera)) return null;
            var c = camera._view.Camera;
            return new View(c.Target, c.Yaw, c.Pitch, c.Distance, c.MinDistance, c.MaxDistance, c.FieldOfView);
        }

        /// <summary>
        /// Ställer kameran i ett testfönster exakt som i <paramref name="saved"/>, och följer kroppen från där den är nu,
        /// så att kameran inte flyttas med när kroppen just har ställts tillbaka. Gör ingenting om fönstret inte har någon.
        /// </summary>
        public static void RestoreView(Form window, View saved)
        {
            if (!Installed.TryGetValue(window, out var camera)) return;
            var c = camera._view.Camera;
            c.MinDistance = saved.MinDistance;
            c.MaxDistance = saved.MaxDistance;
            c.FieldOfView = saved.FieldOfView;
            c.Target = saved.Target;
            c.Yaw = saved.Yaw;
            c.Pitch = saved.Pitch;
            c.Distance = saved.Distance;
            camera._followFromHere();
            camera._view.Invalidate();
            camera.ShowStatus();
        }

        /// <summary>
        /// Startvyn, samma för File > Import Motion och Test > Rest Pose: vågrätt längs x-axeln, med z åt
        /// höger och y uppåt, riktad mot <paramref name="focus"/> så att en sfär med radien <paramref name="focusRadius"/> fyller höjden.
        /// </summary>
        public static void SetStartView(Camera camera, Vector3 focus, float focusRadius)
        {
            camera.Yaw = -MathF.PI / 2f;
            camera.Pitch = 0f;
            camera.Target = focus;
            camera.FieldOfView = FieldOfViewDegrees * MathF.PI / 180f;
            float distance = focusRadius * 1.15f / MathF.Tan(camera.FieldOfView / 2f); // med lite marginal
            camera.MinDistance = distance * 0.1f;
            camera.MaxDistance = distance * 20f;
            camera.Distance = distance;
        }

        /// <summary>
        /// Riktar kameran i ett testfönster mot en sfär, i startvyn, så att hela sfären med medelpunkten
        /// <paramref name="center"/> och radien <paramref name="radius"/> syns, med lite marginal; se
        /// <see cref="SetStartView"/>. Används av Test > Reset View, så att hela TestBody syns. Följer kameran en punkt
        /// gör den det från där den är nu. Gör ingenting om fönstret inte har någon kamera eller sfären saknar storlek.
        /// </summary>
        public static void FrameSphere(Form window, Vector3 center, float radius)
        {
            if (!Installed.TryGetValue(window, out var camera) || !(radius > 0f) || !float.IsFinite(center.X + center.Y + center.Z)) return;
            var view = camera._view;
            SetStartView(view.Camera, center, radius);
            // SetStartView fyller höjden; är vyn smalare än hög får bredden avgöra i stället.
            if (view.ClientSize.Width > 0 && view.ClientSize.Height > view.ClientSize.Width)
                view.Camera.Distance *= (float)view.ClientSize.Height / view.ClientSize.Width;
            camera._followFromHere();
            view.Invalidate();
            camera.ShowStatus();
        }

        /// <summary>Hur stor del av bildens höjd kroppen tar upp när kameran riktas mot den med <see cref="FrameBody"/>.</summary>
        public const float BodyShareOfHeight = 0.5f;

        /// <summary>
        /// Riktar kameran i ett testfönster mot kroppen: i sidvyn, vågrätt längs x-axeln med z åt höger och y uppåt, som
        /// startvyn, med <paramref name="center"/> mitt i bilden, i testfönstren mitt över skålens botten, och så nära att
        /// kroppens höjd <paramref name="height"/> tar upp <see cref="BodyShareOfHeight"/> av bildens höjd. Följer kameran
        /// en punkt gör den det från där den är nu. Gör ingenting om fönstret inte har någon kamera.
        /// </summary>
        public static void FrameBody(Form window, Vector3 center, float height)
        {
            if (!Installed.TryGetValue(window, out var camera) || !(height > 0f) || !float.IsFinite(center.X + center.Y + center.Z)) return;
            var c = camera._view.Camera;
            c.Yaw = -MathF.PI / 2f;
            c.Pitch = 0f;
            c.FieldOfView = FieldOfViewDegrees * MathF.PI / 180f;
            c.Target = center;
            // Det synliga på avståndet d är 2·d·tan(synfält/2) högt; kroppen ska vara BodyShareOfHeight av det.
            float distance = height / BodyShareOfHeight / 2f / MathF.Tan(c.FieldOfView / 2f);
            c.MinDistance = MathF.Min(c.MinDistance, distance * 0.1f);
            c.MaxDistance = MathF.Max(c.MaxDistance, distance * 20f);
            c.Distance = distance;
            camera._followFromHere();
            camera._view.Invalidate();
            camera.ShowStatus();
        }

        private TestCamera(Form window, SimulationView view, ToolStripStatusLabel status, float radius)
        {
            _window = window;
            _view = view;
            _status = status;
            // Ett steg är en femtiondel av det kameran visar; framåt och bakåt i stället en del av avståndet, se Step.
            _moveStep = MathF.Max(0.001f, radius / 50f);
            _timer.Tick += (_, _) => Step();
        }

        /// <summary>
        /// Kopplar kameran till simuleringsvyn i VerletSimulations fönster och lägger till statusraden.
        /// Golvet, som inte ritas, läggs vid botten av skålen, med mitten <paramref name="center"/> och radien <paramref name="radius"/>,
        /// och kameran zoomas in på kroppen, med mitten <paramref name="focus"/> och radien <paramref name="focusRadius"/>.
        /// Ger <paramref name="follow"/> kroppens mittpunkt följer kameran den.
        /// Returnerar false om vyn inte hittas.
        /// </summary>
        public static bool Install(Form window, Vector3 center, float radius, Vector3 focus, float focusRadius, Func<Vector3>? follow = null)
        {
            var view = FindView(window);
            if (view == null) return false;

            // Kroppens ben, constraints för fast avstånd, som röda streck mellan mittpunkterna; tangenten C döljer dem.
            view.ShowConstraints = true;
            // Golvet vid skålens botten. Det ritas inte, men startvyns kontroll använder det.
            view.Floor = (center - Vector3.UnitY * radius, MathF.Min(radius, MathF.Max(focusRadius, 0.01f) * 50f));
            SetStartView(view.Camera, focus, focusRadius);

            // Kameran flyttas lika mycket som kroppens mittpunkt efter varje steg. Vyn ritas om efter varje steg,
            // och Invalidated kommer före ritningen, så att bilden visar kroppen där den är nu.
            Vector3 last = follow?.Invoke() ?? focus;
            if (follow != null)
                view.Invalidated += (_, _) =>
                {
                    var now = follow();
                    if (now == last || !float.IsFinite(now.X + now.Y + now.Z)) return;
                    view.Camera.Target += now - last;
                    last = now;
                };

            // Fast mörk bakgrund som resten av fönstret, i stället för den ljusa toningen som en StatusStrip annars får.
            var label = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.Gainsboro };
            var strip = new StatusStrip
            {
                SizingGrip = false,
                BackColor = Color.FromArgb(35, 35, 45),
                ForeColor = Color.Gainsboro,
                Renderer = new SolidRenderer()
            };
            strip.Items.Add(label);
            window.Controls.Add(strip); // läggs sist, så att den dockas nertill före vyn

            var camera = new TestCamera(window, view, label, focusRadius);
            if (follow != null) camera._followFromHere = () => last = follow();
            Installed[window] = camera;
            // Piltangenterna når annars knapparna och sifferfältet i fönstret och byter fokus.
            Application.AddMessageFilter(camera);
            window.Deactivate += (_, _) => camera.StopAll();
            window.FormClosed += (_, _) =>
            {
                Application.RemoveMessageFilter(camera);
                Installed.Remove(window);
                camera._timer.Dispose();
                camera._statusTimer.Dispose();
            };
            // Texten byts högst fyra gånger per sekund, och bara när den har ändrats.
            camera._statusTimer.Tick += (_, _) => camera.ApplyStatus();
            camera._statusTimer.Start();
            // Kameran kan också ändras med musen, som vrider kring fokuspunkten och zoomar.
            view.Paint += (_, _) => camera.ShowStatus();
            camera.ShowStatus();
            camera.ApplyStatus();
            return true;
        }

        internal static SimulationView? FindView(Control parent)
        {
            foreach (Control c in parent.Controls)
                if ((c as SimulationView ?? FindView(c)) is { } found) return found;
            return null;
        }

        private static bool IsCameraKey(Keys key) =>
            key is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown;

        /// <summary>Tar tangenterna i fönstret innan knapparna och fälten gör det.</summary>
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != WM_KEYDOWN && m.Msg != WM_KEYUP) return false;
            var key = (Keys)(int)m.WParam & Keys.KeyCode;
            if (!IsCameraKey(key) || !BelongsToWindow(m.HWnd)) return false;

            if (m.Msg == WM_KEYDOWN)
            {
                // Första steget tas direkt, sedan sköter timern resten. Windows egna tangentupprepningar
                // ignoreras, eftersom tangenten redan hålls.
                if (_held.Add(key) && !_timer.Enabled)
                {
                    Step();
                    _timer.Start();
                }
            }
            else
            {
                _held.Remove(key);
                if (_held.Count == 0) _timer.Stop();
            }
            return true;
        }

        private bool BelongsToWindow(IntPtr handle) =>
            !_window.IsDisposed && (handle == _window.Handle || Control.FromHandle(handle) is { } c && _window.Contains(c));

        private void StopAll()
        {
            _held.Clear();
            _timer.Stop();
        }

        /// <summary>Ett steg för varje kameratangent som hålls nere.</summary>
        private void Step()
        {
            int Held(Keys plus, Keys minus) => (_held.Contains(plus) ? 1 : 0) - (_held.Contains(minus) ? 1 : 0);
            int turn = Held(Keys.Right, Keys.Left);
            int move = Held(Keys.Up, Keys.Down);
            int lift = Held(Keys.PageUp, Keys.PageDown);
            if (turn == 0 && move == 0 && lift == 0) return;

            var camera = _view.Camera;
            var eye = camera.Eye;
            var look = camera.Forward;
            float focus = camera.Distance;

            // Vridning kring den lodräta axeln; högerpil vrider åt höger sett ovanifrån.
            if (turn != 0)
                look = Vector3.Normalize(Vector3.Transform(look, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -turn * TurnDegrees * FieldOfViewDegrees / NormalFieldOfViewDegrees * MathF.PI / 180f)));
            eye += look * (move * focus / 150f) + Vector3.UnitY * (lift * _moveStep);

            SetCamera(camera, eye, look, focus);
            _view.Invalidate();
            ShowStatus();
        }

        /// <summary>
        /// Ställer simuleringsvyns kamera, som kretsar kring en punkt, så att den står i <paramref name="eye"/>
        /// och tittar i riktningen <paramref name="look"/> på fokuspunkten <paramref name="focus"/> meter bort.
        /// </summary>
        private static void SetCamera(Camera camera, Vector3 eye, Vector3 look, float focus)
        {
            camera.MinDistance = MathF.Min(camera.MinDistance, focus);
            camera.MaxDistance = MathF.Max(camera.MaxDistance, focus);
            camera.Distance = focus;
            camera.Target = eye + look * focus;
            // Kameran står i Target + Distance · (cos Pitch · sin Yaw, sin Pitch, cos Pitch · cos Yaw).
            var back = -look;
            camera.Pitch = MathF.Asin(Math.Clamp(back.Y, -1f, 1f));
            camera.Yaw = MathF.Atan2(back.X, back.Z);
        }

        /// <summary>Visar kamerans position och fokuspunkten i statusraden, om de har ändrats.</summary>
        private void ShowStatus()
        {
            var camera = _view.Camera;
            var look = camera.Forward;
            float heading = (MathF.Atan2(look.X, -look.Z) * 180f / MathF.PI + 360f) % 360f;
            float pitch = MathF.Asin(Math.Clamp(look.Y, -1f, 1f)) * 180f / MathF.PI;
            string text = $"Kamera: {Format(camera.Eye)} m    Fokus: {Format(camera.Target)} m    " +
                          $"Riktning {heading:0}°    Lutning {pitch:0.0}°    " +
                          "←/→ vrider, ↑/↓ framåt/bakåt, Page Up/Down upp/ner";
            _pending = text;
        }

        /// <summary>Visar den senaste texten från ShowStatus i statusraden, om den skiljer sig från den som visas.</summary>
        private void ApplyStatus()
        {
            if (_pending == null || _pending == _shown) return;
            _shown = _pending;
            _status.Text = _pending;
        }

        // Med millimeter, så att även ett steg på en bildruta med Test > Step syns.
        private static string Format(Vector3 p) => $"({p.X:0.000}, {p.Y:0.000}, {p.Z:0.000})";
    }
}

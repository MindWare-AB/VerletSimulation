using System.Numerics;
using System.Reflection;
using VerletSimulation;

namespace VerletEditor
{
    /// <summary>
    /// Zoom med musen i testsimuleringen under Test > Scene, så att man kan se exakt hur Verlets ligger
    /// i förhållande till varandra: ett klick zoomar in ett steg och ett högerklick zoomar ut ett steg,
    /// båda kring den punkt man klickar på, som ligger kvar under muspekaren.
    ///
    /// Punkten är där strålen genom muspekaren först träffar en Verlet; behållare som skålen räknas inte,
    /// så att ett klick genom skålen träffar det som är inuti. Träffar strålen ingen Verlet är punkten där
    /// den korsar planet genom den punkt kameran tittar på.
    ///
    /// I VerletSimulation skjuter ett klick upp en Verlet; i testfönstret zoomar klicket i stället. Drag
    /// med vänster knapp vrider fortfarande kameran, och scrollhjulet zoomar som förut.
    /// </summary>
    public static class TestZoom
    {
        /// <summary>Hur mycket ett steg ändrar kamerans avstånd: in till 60 %, ut lika mycket tillbaka.</summary>
        public const float StepFactor = 0.6f;

        /// <summary>Kopplar zoomen till simuleringsvyn i VerletSimulations fönster. Returnerar false om vyn inte hittas.</summary>
        public static bool Install(Form window)
        {
            var view = FindView(window);
            if (view == null) return false;

            // Ta bort fönstrets egen hantering av klick, som skjuter upp en Verlet.
            typeof(SimulationView).GetField(nameof(SimulationView.RayClicked), BindingFlags.NonPublic | BindingFlags.Instance)
                ?.SetValue(view, null);

            // Så nära att en Verlet på några millimeter går att se.
            view.Camera.MinDistance = MathF.Min(view.Camera.MinDistance, 0.01f);

            view.RayClicked += (origin, direction) => ZoomAt(view, origin, direction, StepFactor);
            view.MouseUp += (_, e) =>
            {
                if (e.Button != MouseButtons.Right) return;
                var (origin, direction) = view.Camera.ScreenRay(e.Location, new SizeF(view.ClientSize.Width, view.ClientSize.Height));
                ZoomAt(view, origin, direction, 1f / StepFactor);
            };
            return true;
        }

        private static SimulationView? FindView(Control parent)
        {
            foreach (Control c in parent.Controls)
                if ((c as SimulationView ?? FindView(c)) is { } found) return found;
            return null;
        }

        /// <summary>
        /// Ändrar kamerans avstånd med <paramref name="factor"/> kring punkten under muspekaren: kameran och
        /// punkten den tittar på flyttas mot punkten (eller bort från den) i samma proportion. Kameran vrids
        /// inte, så punkten ligger kvar på samma ställe på skärmen.
        /// </summary>
        private static void ZoomAt(SimulationView view, Vector3 origin, Vector3 direction, float factor)
        {
            var camera = view.Camera;
            var point = PointAt(view, origin, direction);

            float before = camera.Distance;
            camera.Distance = before * factor; // begränsas till kamerans minsta och största avstånd
            float applied = camera.Distance / before;
            camera.Target = point + (camera.Target - point) * applied;

            // Det som ligger närmare kameran än NearPlane ritas inte; följ med när kameran kommer nära.
            camera.NearPlane = MathF.Min(0.05f, camera.Distance * 0.05f);
            view.Invalidate();
        }

        /// <summary>Den första punkt där strålen träffar en Verlet som inte är behållare, annars där den korsar planet genom Target.</summary>
        private static Vector3 PointAt(SimulationView view, Vector3 origin, Vector3 direction)
        {
            float best = float.PositiveInfinity;
            if (view.Simulation != null)
                foreach (var v in view.Simulation.Verlets.SelectMany(v => v.SelfAndDescendants()))
                {
                    if (view.Containers.Contains(v)) continue;
                    var toCenter = v.Position - origin;
                    float along = Vector3.Dot(toCenter, direction);
                    float missSquared = toCenter.LengthSquared() - along * along;
                    float r2 = v.Radius * v.Radius;
                    if (missSquared > r2) continue;
                    float t = along - MathF.Sqrt(r2 - missSquared);
                    if (t > 0f && t < best) best = t;
                }
            if (float.IsFinite(best)) return origin + direction * best;

            var forward = view.Camera.Forward;
            float denominator = Vector3.Dot(direction, forward);
            float distance = denominator > 1e-6f ? Vector3.Dot(view.Camera.Target - origin, forward) / denominator : view.Camera.Distance;
            return origin + direction * distance;
        }
    }
}

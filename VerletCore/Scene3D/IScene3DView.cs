using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Vyn som <see cref="Scene3DRenderer"/> ritar i: vilken scen, varifrån den ses och hur varje del av den ska se ut.
    /// VerletEditor har en för sin vy och VerletSimulation en för simuleringens. Vyn har inget perspektiv.
    /// </summary>
    public interface IScene3DView
    {
        /// <summary>Scenen som ritas, eller null.</summary>
        Scene? Scene { get; }

        /// <summary>Om vyn just nu visas i 3D, så att en skarp bild ska ritas när allt har stannat.</summary>
        bool Shows3D { get; }

        Size ClientSize { get; }

        int DeviceDpi { get; }

        float PixelsPerMeter { get; }

        /// <summary>Var scenens origo hamnar i vyn, i pixlar.</summary>
        PointF OriginOnScreen { get; }

        /// <summary>Från scenen till skärmens axlar, en ren vridning för radvektorer: x åt höger, y uppåt och z mot betraktaren.</summary>
        Matrix4x4 ScreenAxes { get; }

        /// <summary>Var Verleten med platsen <paramref name="index"/> i scenens lista är nu.</summary>
        Vector3 PositionOf(SceneVerlet verlet, int index);

        /// <summary>Färgen på en Verlet utan textur som inte är markerad. En fäst skål har alltid samma färg, <see cref="ColorScheme.Bowl3D"/>.</summary>
        Color ColorOf(SceneVerlet verlet);

        /// <summary>Om Verleten är en skål även när den är tom. Annars ritas en tom Verlet fylld.</summary>
        bool IsBowl(SceneVerlet verlet);

        bool IsSelected(SceneVerlet verlet);

        bool IsSelected(SceneConstraint constraint);

        bool IsVisible(SceneConstraint constraint);

        bool IsSelected(SceneFigure figure) => false;

        bool IsVisible(SceneFigure figure) => true;

        /// <summary>Om Verleten ritas med ett klotrutnät.</summary>
        bool HasGrid(SceneVerlet verlet);

        /// <summary>Hur mycket texturen är vriden runt den lodräta axeln, se <see cref="SceneFacing"/>.</summary>
        float YawOf(SceneVerlet verlet, IReadOnlyDictionary<int, SceneVerlet> byId);

        /// <summary>Hur en Verlet som rullar är vriden, eller null för en som bara följer <see cref="YawOf"/>.</summary>
        Quaternion? RotationOf(SceneVerlet verlet) => null;

        /// <summary>Hur en Verlet har vridits med Shift och musen, för dess rutnät och textur, se <see cref="SceneTurn"/>.</summary>
        Quaternion TurnOf(SceneVerlet verlet) => Quaternion.Identity;

        /// <summary>Streck på bakgrunden, bakom allt i scenen, som View > Show Grid 2D, se <see cref="PlaneGrid"/>.</summary>
        IReadOnlyList<BackdropLine> BackdropLines => [];

        void Invalidate();
    }
}

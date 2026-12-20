using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    /// <summary>Bygger simuleringens Verlets och constraints ur en scen, utan att lägga till något.</summary>
    public static class SceneBuilder
    {
        public static BuiltScene Build(Scene scene)
        {
            scene.Validate();
            var byId = new Dictionary<int, Verlet>();
            var verlets = new List<Verlet>();
            foreach (var v in scene.Verlets)
            {
                var verlet = new Verlet(v.X, v.Y, v.Z, v.Radius, v.Mass, v.Color) { IsPinned = v.Pinned, IsTransparent = v.Transparent };
                verlets.Add(verlet);
                byId[v.Id] = verlet;
            }

            var constraints = new List<Constraint>();
            var containers = new HashSet<Verlet>();
            foreach (var c in scene.Constraints)
            {
                Verlet a = byId[c.A], b = byId[c.B];
                Constraint built = c.Type switch
                {
                    SceneConstraintType.Distance => new DistanceConstraint(a, b, c.Distance ?? Vector3.Distance(a.Position, b.Position)),
                    SceneConstraintType.Inside => new InsideConstraint(a, b),
                    SceneConstraintType.Angle => new AngleConstraint(a, byId[c.Joint!.Value], b, c.MinAngle ?? 0f, c.MaxAngle ?? 180f),
                    // En rörelse gör inget i SceneBuilders simulering; testerna lägger till den själva, se SceneOnlyConstraint.
                    SceneConstraintType.Motion => new SceneOnlyConstraint(a, b),
                    _ => new OutsideConstraint(a, b)
                };
                if (built is AngleConstraint angle && c.Twist is { } t)
                    angle.SetTwist(byId[t.Origin], byId[t.Left], byId[t.Right], t.Axis, t.Min, t.Max);
                constraints.Add(built);
                if (c.Type == SceneConstraintType.Inside) containers.Add(b);
            }

            return new BuiltScene(verlets, constraints, containers);
        }
    }
}

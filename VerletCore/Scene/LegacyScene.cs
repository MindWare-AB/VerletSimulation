using System.Drawing;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    public partial class Scene
    {
        /// <summary>
        /// Formatet i version 1 och 2: en skål och bollar. Skålen blev en tung Verlet som bollarna
        /// automatiskt hölls inuti, och bollarna hölls utanför varandra utom där de hade en egen constraint.
        /// Det görs nu om till Verlets och uttryckliga constraints, så att scenen beter sig som förut.
        /// </summary>
        private class LegacyScene
        {
            public int Version { get; set; }
            public LegacyItem? Bowl { get; set; }
            public List<LegacyItem>? Balls { get; set; }
            public List<SceneConstraint>? Constraints { get; set; }

            public Scene ToScene()
            {
                var balls = Balls ?? new();
                var own = Constraints ?? new();
                // Version 1 hade inga id: numrera bollarna i ordning.
                if (Version < 2)
                {
                    for (int i = 0; i < balls.Count; i++) balls[i].Id = i + 1;
                    own.Clear();
                }

                var scene = new Scene();
                foreach (var b in balls)
                    scene.Verlets.Add(new SceneVerlet { Id = b.Id, X = b.X, Y = b.Y, Z = b.Z, Radius = b.Radius ?? 0.4f, Mass = b.Mass, Color = b.Color ?? DefaultVerletColor });
                scene.Constraints.AddRange(own);

                if (Bowl != null)
                {
                    var container = new SceneVerlet
                    {
                        Id = balls.Count == 0 ? 1 : balls.Max(b => b.Id) + 1,
                        X = Bowl.X, Y = Bowl.Y, Z = Bowl.Z,
                        Radius = Bowl.Radius ?? 4f,
                        Mass = 1f,
                        Color = Bowl.Color ?? DefaultContainerColor,
                        Pinned = true
                    };
                    scene.Verlets.Insert(0, container);
                    AddContainment(scene, container, scene.Verlets.Skip(1).ToList());
                }
                else
                {
                    // Utan skål höll bollarna sig ändå utanför varandra.
                    var existing = own.Select(c => (Math.Min(c.A, c.B), Math.Max(c.A, c.B))).ToHashSet();
                    for (int i = 0; i < balls.Count; i++)
                        for (int j = i + 1; j < balls.Count; j++)
                            if (!existing.Contains((Math.Min(balls[i].Id, balls[j].Id), Math.Max(balls[i].Id, balls[j].Id))))
                                scene.Constraints.Add(new SceneConstraint { Type = SceneConstraintType.Outside, A = balls[i].Id, B = balls[j].Id });
                }
                return scene;
            }
        }
    }
}

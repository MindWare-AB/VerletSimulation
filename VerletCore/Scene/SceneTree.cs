using System.Drawing;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerletCore
{
    public partial class Scene
    {
        /// <summary>Versionen för scenfilen som en hierarki, se <see cref="ToTreeJson"/>.</summary>
        public const int TreeVersion = 4;

        /// <summary>Typen i filen för en InnerBody.</summary>
        public const string InnerBodyType = "InnerBody";

        /// <summary>Typen i filen för en OuterBody.</summary>
        public const string OuterBodyType = "OuterBody";

        /// <summary>Typen i filen för en vanlig Verlet, som inte är en Body.</summary>
        public const string VerletType = "Verlet";

        /// <summary>
        /// Scenen som JSON i version 4, där hierarkin syns i filen: varje Verlet har en typ, InnerBody, OuterBody
        /// eller Verlet, och de Verlets den innehåller ligger inuti den, i dess fält "verlets", på alla nivåer. Fältet
        /// parent behövs då inte. Verlets på översta nivån ligger i filens "verlets", och constraints, som pekar ut
        /// Verlets med id, ligger som förut i "constraints". Barnen skrivs i scenens ordning. <see cref="FromJson"/>
        /// läser filen och ger samma hierarki, med Verletarna i trädets ordning: varje Verlet före sina inre.
        /// </summary>
        public string ToTreeJson()
        {
            var ids = Verlets.Select(v => v.Id).ToHashSet();
            var children = Verlets.Where(v => v.Parent is int p && ids.Contains(p)).ToLookup(v => v.Parent!.Value);
            TreeNode Node(SceneVerlet v)
            {
                var inner = children[v.Id].Select(Node).ToList();
                return new TreeNode
                {
                    Type = v.Body switch { SceneBodyKind.Inner => InnerBodyType, SceneBodyKind.Outer => OuterBodyType, _ => VerletType },
                    Id = v.Id, X = v.X, Y = v.Y, Z = v.Z, Radius = v.Radius, Mass = v.Mass, Color = v.Color,
                    Heavy = v.Heavy, Transparent = v.Transparent, Enclosing = v.Enclosing,
                    Verlets = inner.Count > 0 ? inner : null
                };
            }
            var file = new TreeFile
            {
                Version = TreeVersion,
                // En Verlet vars Parent inte finns hamnar på översta nivån, så att den inte försvinner ur filen.
                Verlets = Verlets.Where(v => v.Parent is not int p || !ids.Contains(p)).Select(Node).ToList(),
                Constraints = Constraints
            };
            return JsonSerializer.Serialize(file, JsonOptions);
        }

        /// <summary>Sparar scenen som en hierarki, se <see cref="ToTreeJson"/>.</summary>
        public void SaveTree(string path) => File.WriteAllText(path, ToTreeJson());

        /// <summary>Läser en scenfil i version 4, se <see cref="ToTreeJson"/>, till en scen med Parent och Body satta.</summary>
        private static Scene FromTreeJson(string json)
        {
            var file = JsonSerializer.Deserialize<TreeFile>(json, JsonOptions) ?? throw new InvalidDataException("Filen innehåller ingen scen.");
            var scene = new Scene { Constraints = file.Constraints ?? new() };
            void Add(TreeNode node, int? parent)
            {
                scene.Verlets.Add(new SceneVerlet
                {
                    Id = node.Id, X = node.X, Y = node.Y, Z = node.Z, Radius = node.Radius, Mass = node.Mass, Color = node.Color,
                    Heavy = node.Heavy, Transparent = node.Transparent, Enclosing = node.Enclosing, Parent = parent,
                    Body = node.Type switch
                    {
                        InnerBodyType => SceneBodyKind.Inner,
                        OuterBodyType => SceneBodyKind.Outer,
                        VerletType or null => null,
                        _ => throw new InvalidDataException($"Verlet {node.Id} har en okänd typ, \"{node.Type}\". Typen ska vara {InnerBodyType}, {OuterBodyType} eller {VerletType}.")
                    }
                });
                foreach (var inner in node.Verlets ?? []) Add(inner, node.Id);
            }
            foreach (var node in file.Verlets ?? []) Add(node, null);
            return scene;
        }

        /// <summary>Scenfilen i version 4: Verlets på översta nivån, med sina inre inuti sig, och constraints.</summary>
        private sealed class TreeFile
        {
            public int Version { get; set; }
            public List<TreeNode>? Verlets { get; set; }
            public List<SceneConstraint>? Constraints { get; set; }
        }

        /// <summary>En Verlet i scenfilen i version 4, med sin typ och de Verlets den innehåller.</summary>
        private sealed class TreeNode
        {
            /// <summary>InnerBody, OuterBody eller Verlet.</summary>
            public string? Type { get; set; }
            public int Id { get; set; }
            public float X { get; set; }
            public float Y { get; set; }
            public float Z { get; set; }
            public float Radius { get; set; } = 0.4f;
            public float Mass { get; set; } = 3f;
            public Color Color { get; set; } = DefaultVerletColor;
            public bool Heavy { get; set; }
            public bool Transparent { get; set; }

            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
            public bool Enclosing { get; set; }

            /// <summary>De Verlets som ligger i den här, med sina inre inuti sig. Skrivs bara när den har några.</summary>
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public List<TreeNode>? Verlets { get; set; }
        }
    }
}

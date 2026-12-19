namespace VerletEditor
{
    // Trädet under egenskapsfönstret: Verlet-hierarkin i scenen, med de inre Verlets i en sammansatt Verlet som undernoder,
    // och alla constraints, med sitt typnamn, under den Verlet de hör till.
    public partial class EditorForm
    {
        // Trädets nod för varje Verlet, efter id.
        private readonly Dictionary<int, TreeNode> _treeNodes = [];

        // Trädets nod för varje constraint.
        private readonly Dictionary<SceneConstraint, TreeNode> _constraintNodes = new(ReferenceEqualityComparer.Instance);

        // Varje Verlet, dess id, förälder och text när trädet byggdes senast, så att det bara byggs om när hierarkin har ändrats.
        private List<(SceneVerlet Verlet, int Id, int? Parent, string Text)> _treeShape = [];

        // Varje constraint, Verleten den ligger under (null överst) och dess text när trädet byggdes senast.
        private List<(SceneConstraint Constraint, int? Owner, string Text)> _treeConstraints = [];

        // Sant medan trädets markering sätts från koden, så att den inte skickas tillbaka till scenen.
        private bool _updatingTree;

        // Scenen som trädet byggdes ur senast.
        private Scene? _treeScene;

        // Bakgrundsfärg för det markerade i trädet som inte är trädets egen markerade nod.
        private static readonly Color TreeSelectedBackColor = Color.FromArgb(204, 228, 247);

        // Textfärg för constraints i trädet, och för en rörelse.
        private static readonly Color TreeConstraintColor = Color.FromArgb(90, 90, 90);
        private static readonly Color TreeMotionColor = Color.FromArgb(0, 120, 150);

        private void InitVerletTree()
        {
            // Ett klick markerar nodens Verlet eller constraint i bilden, även ett klick på noden som redan är markerad i
            // trädet, t.ex. när flera är markerade och bara den ska vara det.
            verletTree.NodeMouseClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left) SelectFromTree(e.Node);
            };
            verletTree.AfterSelect += (_, e) =>
            {
                if (!_updatingTree && e.Action == TreeViewAction.ByKeyboard) SelectFromTree(e.Node);
            };
        }

        /// <summary>
        /// Markerar nodens Verlet eller constraint i bilden, och bara den; egenskapsfönstret visar då dess egenskaper. Det
        /// gäller även en constraint inuti en sammansatt Verlet, som inte kan klickas på i bilden.
        /// </summary>
        private void SelectFromTree(TreeNode? node)
        {
            if (_updatingTree) return;
            switch (node?.Tag)
            {
                case SceneConstraint constraint:
                    if (!ReferenceEquals(sceneView.Selected, constraint) || sceneView.SelectedConstraints.Count != 1 || sceneView.SelectedVerlets.Count > 0)
                        sceneView.Selected = constraint;
                    break;
                case SceneVerlet verlet:
                    if (!ReferenceEquals(sceneView.Selected, verlet) || sceneView.SelectedVerlets.Count != 1 || sceneView.SelectedConstraints.Count > 0)
                        sceneView.Selected = verlet;
                    break;
            }
        }

        /// <summary>
        /// Uppdaterar trädet efter scenen: bygger om det om en Verlet eller constraint har lagts till, tagits bort, flyttats
        /// till en annan förälder eller fått en annan text, och markerar sedan det som är markerat i bilden.
        /// </summary>
        private void UpdateVerletTree()
        {
            var names = JointNames();
            var shape = _scene.Verlets.Select(v => (v, v.Id, v.Parent, TreeText(v, names))).ToList();
            var parents = _scene.Verlets.GroupBy(v => v.Id).ToDictionary(g => g.Key, g => g.First().Parent);
            var constraints = _scene.Constraints.Select(c => (c, OwnerOf(c, parents), ConstraintText(c, names))).ToList();
            if (!shape.SequenceEqual(_treeShape) || !constraints.SequenceEqual(_treeConstraints)) RebuildVerletTree(shape, constraints);
            ShowSelectionInTree();
        }

        /// <summary>Ledernas namn i kropparnas rörelser, efter Verletens id.</summary>
        private Dictionary<int, string> JointNames()
        {
            var names = new Dictionary<int, string>();
            foreach (var motion in MotionConstraints.In(_scene))
                foreach (var (name, id) in motion.Joints ?? [])
                    if (!string.IsNullOrEmpty(name)) names[id] = name;
            return names;
        }

        /// <summary>Nodens text: ledens namn och id, annars "Verlet" och id, och om den omsluter en kropp.</summary>
        private static string TreeText(SceneVerlet verlet, Dictionary<int, string> names)
        {
            string text = NameOf(verlet.Id, names);
            return verlet.Enclosing ? $"{text}, omslutande" : text;
        }

        /// <summary>En Verlets namn i trädet: ledens namn och id, annars "Verlet" och id.</summary>
        private static string NameOf(int id, Dictionary<int, string> names) =>
            names.TryGetValue(id, out var name) ? $"{name} ({id})" : $"Verlet {id}";

        /// <summary>
        /// En constraints text i trädet: typnamnet, som i egenskapsfönstret, och vilka Verlets den gäller. En rörelse
        /// visar i stället rörelsefilens namn, eller viloställning.
        /// </summary>
        private static string ConstraintText(SceneConstraint c, Dictionary<int, string> names)
        {
            string a = NameOf(c.A, names), b = NameOf(c.B, names);
            return c.Type switch
            {
                SceneConstraintType.Motion => $"Motion: {MotionFileOf(c)}",
                SceneConstraintType.Inside => $"Inside: {a} i {b}",
                SceneConstraintType.Angle when c.Joint is int joint => $"Angle: {a} – {NameOf(joint, names)} – {b}",
                _ => $"{c.Type}: {a} – {b}"
            };
        }

        /// <summary>Rörelsefilens namn i en rörelse, eller viloställning om den inte har någon.</summary>
        private static string MotionFileOf(SceneConstraint motion)
        {
            string file = "";
            try { file = MotionConstraints.MotionOf(motion)?.MotionFile ?? ""; }
            catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException) { }
            return string.IsNullOrEmpty(file) ? "viloställning" : Path.GetFileName(file);
        }

        /// <summary>
        /// Verleten som en constraint hör till i trädet, eller null om den ligger överst: en rörelse hör till kroppens
        /// omslutande Verlet (A), en constraint inuti till den yttre (B), och andra till den närmaste Verlet som rymmer
        /// alla Verlets de gäller, i hierarkin av föräldrar; en av dem själva om den rymmer de andra. Till exempel
        /// hamnar ett ben mellan två leder under kroppens omslutande Verlet.
        /// </summary>
        private static int? OwnerOf(SceneConstraint c, Dictionary<int, int?> parents)
        {
            if (c.Type == SceneConstraintType.Motion) return parents.ContainsKey(c.A) ? c.A : null;
            if (c.Type == SceneConstraintType.Inside) return parents.ContainsKey(c.B) ? c.B : null;

            // Varje Verlets kedja av föräldrar, från den själv och utåt; en ring av föräldrar bryts.
            List<int> Chain(int id)
            {
                var chain = new List<int>();
                for (int? at = id; at is int v && parents.ContainsKey(v) && !chain.Contains(v); at = parents[v]) chain.Add(v);
                return chain;
            }
            var ids = new List<int> { c.A, c.B };
            if (c.Joint is int joint) ids.Add(joint);
            var common = Chain(ids[0]);
            foreach (var id in ids.Skip(1))
            {
                var chain = Chain(id).ToHashSet();
                common.RemoveAll(v => !chain.Contains(v));
            }
            return common.Count > 0 ? common[0] : null;
        }

        private void RebuildVerletTree(List<(SceneVerlet Verlet, int Id, int? Parent, string Text)> shape,
                                       List<(SceneConstraint Constraint, int? Owner, string Text)> constraints)
        {
            // Utfällda noder förblir utfällda, och trädet står kvar där det var rullat.
            var expanded = _treeNodes.Where(kv => kv.Value.IsExpanded).Select(kv => kv.Key).ToHashSet();
            var topTag = verletTree.TopNode?.Tag;
            bool first = !ReferenceEquals(_treeScene, _scene); // en ny eller öppnad scen visas med översta nivån utfälld

            _updatingTree = true;
            verletTree.BeginUpdate();
            try
            {
                verletTree.Nodes.Clear();
                _treeNodes.Clear();
                _constraintNodes.Clear();
                var texts = shape.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First().Text);
                foreach (var verlet in _scene.Verlets)
                    _treeNodes[verlet.Id] = new TreeNode(texts[verlet.Id]) { Tag = verlet };

                TreeNodeCollection NodesOf(int? owner) =>
                    owner is int id && _treeNodes.TryGetValue(id, out var ownerNode) ? ownerNode.Nodes : verletTree.Nodes;

                // En rörelse först under kroppens omslutande Verlet, före lederna.
                foreach (var (constraint, owner, text) in constraints.Where(c => c.Constraint.Type == SceneConstraintType.Motion))
                    NodesOf(owner).Add(_constraintNodes[constraint] = new TreeNode(text) { Tag = constraint, ForeColor = TreeMotionColor });

                // En Verlet vars förälder inte finns, eller som skulle hamna i en ring av föräldrar, läggs överst.
                foreach (var verlet in _scene.Verlets.OrderBy(v => v.Id))
                {
                    var node = _treeNodes[verlet.Id];
                    if (verlet.Parent is int parent && _treeNodes.TryGetValue(parent, out var parentNode) && !IsInside(parentNode, verlet.Id))
                        parentNode.Nodes.Add(node);
                    else
                        verletTree.Nodes.Add(node);
                }

                // De andra constraints efter Verletarna under samma Verlet, i scenens ordning.
                foreach (var (constraint, owner, text) in constraints.Where(c => c.Constraint.Type != SceneConstraintType.Motion))
                    NodesOf(owner).Add(_constraintNodes[constraint] = new TreeNode(text) { Tag = constraint, ForeColor = TreeConstraintColor });

                foreach (var (id, node) in _treeNodes)
                    if (expanded.Contains(id) || (first && node.Parent == null)) node.Expand();
                var topNode = topTag switch
                {
                    SceneVerlet v when _treeNodes.TryGetValue(v.Id, out var n) => n,
                    SceneConstraint c when _constraintNodes.TryGetValue(c, out var n) => n,
                    _ => null
                };
                if (topNode != null) verletTree.TopNode = topNode;
            }
            finally
            {
                verletTree.EndUpdate();
                _updatingTree = false;
            }
            _treeShape = shape;
            _treeConstraints = constraints;
            _treeScene = _scene;

            // Sant om noden, eller någon av dess föräldrar i trädet, är Verleten med id.
            bool IsInside(TreeNode node, int id)
            {
                for (var n = node; n != null; n = n.Parent)
                    if (n.Tag is SceneVerlet v && v.Id == id) return true;
                return false;
            }
        }

        /// <summary>
        /// Markerar i trädet det som är markerat i bilden: det senast markerade, en Verlet eller en constraint, blir trädets
        /// markerade nod, och trädet rullas så att den syns; de andra markerade får en ljus bakgrund.
        /// </summary>
        private void ShowSelectionInTree()
        {
            _updatingTree = true;
            try
            {
                var primary = sceneView.Selected ?? sceneView.SelectedVerlet;
                var selectedSet = sceneView.SelectedVerlets.Cast<object>().Concat(sceneView.SelectedConstraints)
                    .ToHashSet(ReferenceEqualityComparer.Instance);
                foreach (var node in _treeNodes.Values.Concat(_constraintNodes.Values))
                {
                    bool marked = node.Tag != null && selectedSet.Contains(node.Tag) && !ReferenceEquals(node.Tag, primary);
                    var color = marked ? TreeSelectedBackColor : Color.Empty;
                    if (node.BackColor != color) node.BackColor = color;
                }
                var selected = primary switch
                {
                    SceneVerlet v when _treeNodes.TryGetValue(v.Id, out var n) => n,
                    SceneConstraint c when _constraintNodes.TryGetValue(c, out var n) => n,
                    _ => null
                };
                if (!ReferenceEquals(verletTree.SelectedNode, selected)) verletTree.SelectedNode = selected;
            }
            finally
            {
                _updatingTree = false;
            }
        }
    }
}

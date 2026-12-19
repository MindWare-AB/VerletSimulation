namespace VerletEditor
{
    // Trädet under egenskapsfönstret: Verlet-hierarkin i scenen, med de inre Verlets i en sammansatt Verlet som undernoder.
    public partial class EditorForm
    {
        // Trädets nod för varje Verlet, efter id.
        private readonly Dictionary<int, TreeNode> _treeNodes = [];

        // Varje Verlet, dess id, förälder och text när trädet byggdes senast, så att det bara byggs om när hierarkin har ändrats.
        private List<(SceneVerlet Verlet, int Id, int? Parent, string Text)> _treeShape = [];

        // Sant medan trädets markering sätts från koden, så att den inte skickas tillbaka till scenen.
        private bool _updatingTree;

        // Trädets nod för varje rörelse, en constraint av typen Motion, under kroppens omslutande Verlet.
        private readonly Dictionary<SceneConstraint, TreeNode> _motionNodes = new(ReferenceEqualityComparer.Instance);

        // Rörelserna och deras omslutande Verlet när trädet byggdes senast.
        private List<(SceneConstraint Motion, int Ring, string Text)> _treeMotions = [];

        // Scenen som trädet byggdes ur senast.
        private Scene? _treeScene;

        // Bakgrundsfärg för de markerade Verlets i trädet som inte är trädets egen markerade nod.
        private static readonly Color TreeSelectedBackColor = Color.FromArgb(204, 228, 247);

        private void InitVerletTree()
        {
            // Ett klick markerar Verleten i bilden, även ett klick på noden som redan är markerad i trädet,
            // t.ex. när flera Verlets är markerade och bara den ska vara det.
            verletTree.NodeMouseClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left) SelectFromTree(e.Node);
            };
            verletTree.AfterSelect += (_, e) =>
            {
                if (!_updatingTree && e.Action == TreeViewAction.ByKeyboard) SelectFromTree(e.Node);
            };
        }

        /// <summary>Markerar nodens Verlet, eller rörelse, i bilden, och bara den.</summary>
        private void SelectFromTree(TreeNode? node)
        {
            if (_updatingTree) return;
            if (node?.Tag is SceneConstraint motion)
            {
                if (!ReferenceEquals(sceneView.Selected, motion) || sceneView.SelectedConstraints.Count != 1 || sceneView.SelectedVerlets.Count > 0)
                    sceneView.Selected = motion;
                return;
            }
            if (node?.Tag is not SceneVerlet verlet) return;
            if (!ReferenceEquals(sceneView.Selected, verlet) || sceneView.SelectedVerlets.Count != 1 || sceneView.SelectedConstraints.Count > 0)
                sceneView.Selected = verlet;
        }

        /// <summary>
        /// Uppdaterar trädet efter scenen: bygger om det om en Verlet har lagts till, tagits bort, flyttats till en annan
        /// förälder eller fått ett annat namn, och markerar sedan det som är markerat i bilden.
        /// </summary>
        private void UpdateVerletTree()
        {
            var verlets = _scene.Verlets;
            var names = JointNames();
            var shape = verlets.Select(v => (v, v.Id, v.Parent, TreeText(v, names))).ToList();
            var motions = MotionConstraints.In(_scene).Select(c => (c, c.A, MotionText(c))).ToList();
            if (!shape.SequenceEqual(_treeShape) || !motions.SequenceEqual(_treeMotions)) RebuildVerletTree(shape, motions);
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
            string text = names.TryGetValue(verlet.Id, out var name) ? $"{name} ({verlet.Id})" : $"Verlet {verlet.Id}";
            return verlet.Enclosing ? $"{text}, omslutande" : text;
        }

        /// <summary>Texten för en rörelses nod: rörelsefilens namn, eller viloställning.</summary>
        private static string MotionText(SceneConstraint motion)
        {
            string file = "";
            try { file = MotionConstraints.MotionOf(motion)?.MotionFile ?? ""; }
            catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException) { }
            file = string.IsNullOrEmpty(file) ? "viloställning" : Path.GetFileName(file);
            return $"Rörelse: {file}";
        }

        private void RebuildVerletTree(List<(SceneVerlet Verlet, int Id, int? Parent, string Text)> shape,
                                       List<(SceneConstraint Motion, int Ring, string Text)> motions)
        {
            // Utfällda noder förblir utfällda, och trädet står kvar där det var rullat.
            var expanded = _treeNodes.Where(kv => kv.Value.IsExpanded).Select(kv => kv.Key).ToHashSet();
            int? topId = (verletTree.TopNode?.Tag as SceneVerlet)?.Id;
            bool first = !ReferenceEquals(_treeScene, _scene); // en ny eller öppnad scen visas med översta nivån utfälld

            _updatingTree = true;
            verletTree.BeginUpdate();
            try
            {
                verletTree.Nodes.Clear();
                _treeNodes.Clear();
                var texts = shape.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First().Text);
                foreach (var verlet in _scene.Verlets)
                    _treeNodes[verlet.Id] = new TreeNode(texts[verlet.Id]) { Tag = verlet };

                // En Verlet vars förälder inte finns, eller som skulle hamna i en ring av föräldrar, läggs överst.
                foreach (var verlet in _scene.Verlets.OrderBy(v => v.Id))
                {
                    var node = _treeNodes[verlet.Id];
                    if (verlet.Parent is int parent && _treeNodes.TryGetValue(parent, out var parentNode) && !IsInside(parentNode, verlet.Id))
                        parentNode.Nodes.Add(node);
                    else
                        verletTree.Nodes.Add(node);
                }

                // Varje rörelse som en nod först under kroppens omslutande Verlet.
                _motionNodes.Clear();
                foreach (var (motion, ring, text) in motions)
                {
                    var node = new TreeNode(text) { Tag = motion, ForeColor = Color.FromArgb(0, 120, 150) };
                    _motionNodes[motion] = node;
                    if (_treeNodes.TryGetValue(ring, out var ringNode)) ringNode.Nodes.Insert(0, node); else verletTree.Nodes.Add(node);
                }

                foreach (var (id, node) in _treeNodes)
                    if (expanded.Contains(id) || (first && node.Parent == null)) node.Expand();
                if (topId is int top && _treeNodes.TryGetValue(top, out var topNode)) verletTree.TopNode = topNode;
            }
            finally
            {
                verletTree.EndUpdate();
                _updatingTree = false;
            }
            _treeShape = shape;
            _treeMotions = motions;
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
        /// Markerar i trädet det som är markerat i bilden: den senast markerade Verleten blir trädets markerade nod, och
        /// trädet rullas så att den syns; de andra markerade Verlets får en ljus bakgrund.
        /// </summary>
        private void ShowSelectionInTree()
        {
            _updatingTree = true;
            try
            {
                var primary = sceneView.SelectedVerlet;
                var selectedSet = sceneView.SelectedVerlets.ToHashSet(ReferenceEqualityComparer.Instance);
                foreach (var node in _treeNodes.Values)
                {
                    bool marked = node.Tag is SceneVerlet v && selectedSet.Contains(v) && !ReferenceEquals(v, primary);
                    var color = marked ? TreeSelectedBackColor : Color.Empty;
                    if (node.BackColor != color) node.BackColor = color;
                }
                var selectedMotion = sceneView.Selected as SceneConstraint;
                var selected = primary != null && _treeNodes.TryGetValue(primary.Id, out var n) ? n
                             : selectedMotion != null && _motionNodes.TryGetValue(selectedMotion, out var m) ? m : null;
                if (!ReferenceEquals(verletTree.SelectedNode, selected)) verletTree.SelectedNode = selected;
            }
            finally
            {
                _updatingTree = false;
            }
        }
    }
}

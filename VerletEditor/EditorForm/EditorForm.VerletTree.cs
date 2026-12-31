namespace VerletEditor
{
    // Trädet under egenskapsfönstret: Verlet-hierarkin i scenen, med de inre Verlets i en sammansatt Verlet som undernoder,
    // och alla constraints, med sitt typnamn, och sidor under den Verlet de hör till.
    public partial class EditorForm
    {
        // Noden för Root, scenens översta nivå, som allt annat ligger under. Den finns alltid, även i en tom scen.
        private TreeNode? _rootNode;

        // Trädets nod för varje Verlet, efter id.
        private readonly Dictionary<int, TreeNode> _treeNodes = [];

        // Trädets nod för varje constraint.
        private readonly Dictionary<SceneConstraint, TreeNode> _constraintNodes = new(ReferenceEqualityComparer.Instance);

        // Trädets nod för varje sida.
        private readonly Dictionary<SceneSide, TreeNode> _sideNodes = new(ReferenceEqualityComparer.Instance);

        // Varje Verlet, dess id, förälder och text när trädet byggdes senast, så att det bara byggs om när hierarkin har ändrats.
        private List<(SceneVerlet Verlet, int Id, int? Parent, string Text)> _treeShape = [];

        // Varje constraint, Verleten den ligger under (null överst) och dess text när trädet byggdes senast.
        private List<(SceneConstraint Constraint, int? Owner, string Text)> _treeConstraints = [];

        // Detsamma för varje sida.
        private List<(SceneSide Side, int? Owner, string Text)> _treeSides = [];

        // Sant medan trädets markering sätts från koden, så att den inte skickas tillbaka till scenen.
        private bool _updatingTree;

        // Scenen som trädet byggdes ur senast.
        private Scene? _treeScene;

        // Det som är markerat i bilden, och som därför ritas som markerat i trädet; se DrawTreeNode.
        private readonly HashSet<object> _treeSelection = new(ReferenceEqualityComparer.Instance);

        // Sant medan ett val i trädet förs över till bilden. Då rullas trädet inte, eftersom man redan ser det man klickar på.
        private bool _selectingFromTree;

        // Verleten eller constrainten som Shift-klick i trädet markerar från: den som klickades senast utan Shift.
        private object? _treeAnchor;

        // Textfärg för constraints i trädet, och för en rörelse.
        private static readonly Color TreeConstraintColor = Color.FromArgb(90, 90, 90);
        private static readonly Color TreeMotionColor = Color.FromArgb(0, 120, 150);
        private static readonly Color TreeSideColor = Color.FromArgb(170, 90, 0);

        private void InitVerletTree()
        {
            // Ett klick markerar nodens Verlet eller constraint i bilden, även ett klick på noden som redan är markerad i
            // trädet, t.ex. när flera är markerade och bara den ska vara det. Ctrl och Shift markerar flera.
            verletTree.NodeMouseClick += (_, e) =>
            {
                // Plustecknet fäller bara ut noden.
                if (e.Button == MouseButtons.Left && verletTree.HitTest(e.Location).Location != TreeViewHitTestLocations.PlusMinus)
                    ClickInTree(e.Node, (ModifierKeys & Keys.Control) != 0, (ModifierKeys & Keys.Shift) != 0);
            };
            // Ett klick under den sista noden avmarkerar allt, som på en tom plats i bilden.
            verletTree.MouseDown += (_, e) =>
            {
                if (e.Button == MouseButtons.Left && (ModifierKeys & (Keys.Control | Keys.Shift)) == 0 && verletTree.GetNodeAt(e.Location) == null)
                    sceneView.ClearSelection();
            };
            verletTree.DrawMode = TreeViewDrawMode.OwnerDrawText;
            verletTree.DrawNode += DrawTreeNode;
            verletTree.AfterSelect += (_, e) =>
            {
                if (!_updatingTree && e.Action == TreeViewAction.ByKeyboard) ClickInTree(e.Node, false, false);
            };

            // Delete, Esc, Ctrl+A och Ctrl+X, C och V gör samma sak i trädet som i bilden, eftersom markeringen är densamma.
            verletTree.KeyDown += (_, e) =>
            {
                sceneView.Input.KeyDown(e);
                if (e.Handled) e.SuppressKeyPress = true; // annars söker trädet efter en nod som börjar på bokstaven, och piper
            };

            // Dra och släpp: en Verlet som släpps på en annan läggs in i den, se TreeDragOver och TreeDragDrop.
            verletTree.AllowDrop = true;
            verletTree.ItemDrag += (_, e) =>
            {
                if (e.Button == MouseButtons.Left && e.Item is TreeNode { Tag: SceneVerlet } node)
                    verletTree.DoDragDrop(node, DragDropEffects.Move);
                ClearDropTarget();
            };
            verletTree.DragOver += TreeDragOver;
            verletTree.DragDrop += TreeDragDrop;
            verletTree.DragLeave += (_, _) => ClearDropTarget();
        }

        // ---- Dra och släpp ----

        // Noden som en dragen Verlet just nu skulle släppas på, och som visas framhävd, eller null.
        private TreeNode? _dropTarget;

        // Bakgrundsfärg för noden som en dragen Verlet kan släppas på.
        private static readonly Color TreeDropBackColor = Color.FromArgb(255, 230, 150);

        // Hur nära trädets över- eller underkant, i pixlar, som en dragen Verlet får trädet att rulla.
        private const int TreeDragScrollMargin = 16;

        /// <summary>Den dragna Verleten och Verleten under muspekaren, om båda finns.</summary>
        private (SceneVerlet Dragged, TreeNode? TargetNode, SceneVerlet? Target)? DragInfo(DragEventArgs e)
        {
            if (e.Data?.GetData(typeof(TreeNode)) is not TreeNode { Tag: SceneVerlet dragged }) return null;
            var node = verletTree.GetNodeAt(verletTree.PointToClient(new Point(e.X, e.Y)));
            return (dragged, node, node?.Tag as SceneVerlet);
        }

        /// <summary>
        /// Medan en Verlet dras i trädet: den kan släppas på Root, eller på en annan Verlet som kan ta emot den, se
        /// <see cref="SceneView.MoveIntoProblem"/>, och den noden framhävs. På sig själv, på en av sina egna inre Verlets
        /// eller på något annat visas att den inte kan släppas, och statusraden säger varför. Trädet rullar när pekaren
        /// är nära över- eller underkanten.
        /// </summary>
        private void TreeDragOver(object? sender, DragEventArgs e)
        {
            if (DragInfo(e) is not (var dragged, var node, var target))
            {
                e.Effect = DragDropEffects.None;
                return;
            }

            var point = verletTree.PointToClient(new Point(e.X, e.Y));
            if (point.Y < TreeDragScrollMargin && verletTree.TopNode?.PrevVisibleNode is { } up)
                verletTree.TopNode = up;
            else if (point.Y > verletTree.ClientSize.Height - TreeDragScrollMargin && verletTree.TopNode?.NextVisibleNode is { } down)
                verletTree.TopNode = down;

            bool onNode = target != null || (node != null && ReferenceEquals(node, _rootNode));
            string? problem = onNode ? sceneView.MoveIntoProblem(dragged, target) : null;
            bool ok = onNode && problem == null;
            e.Effect = ok ? DragDropEffects.Move : DragDropEffects.None;
            SetDropTarget(ok ? node : null);
            if (problem != null && sceneView.StatusMessage != problem) sceneView.SetStatusMessage(problem);
        }

        /// <summary>Släpper en dragen Verlet på en annan Verlet, eller på Root, i trädet: den läggs in i den, med allt den innehåller.</summary>
        private void TreeDragDrop(object? sender, DragEventArgs e)
        {
            ClearDropTarget();
            if (DragInfo(e) is not (var dragged, var node, var target) || node == null || (target == null && !ReferenceEquals(node, _rootNode))) return;
            if (sceneView.MoveInto(dragged, target) is { } problem)
                MessageBox.Show(this, problem, "Flytta Verlet", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        /// <summary>Framhäver noden som den dragna Verleten skulle släppas på, och tar bort framhävningen från den förra.</summary>
        private void SetDropTarget(TreeNode? node)
        {
            if (ReferenceEquals(node, _dropTarget)) return;
            ClearDropTarget();
            _dropTarget = node;
            verletTree.Invalidate();
        }

        /// <summary>Tar bort framhävningen av noden som en dragen Verlet skulle släppas på.</summary>
        private void ClearDropTarget()
        {
            if (_dropTarget == null) return;
            _dropTarget = null;
            verletTree.Invalidate();
        }

        /// <summary>
        /// Ett klick på en nod markerar dess Verlet eller constraint i bilden, och bara den; egenskapsfönstret visar då dess
        /// egenskaper. Det gäller även en constraint inuti en sammansatt Verlet, som inte kan klickas på i bilden. Med Ctrl
        /// läggs den till i markeringen eller tas bort ur den, som i bilden, och med Shift markeras alla synliga noder från den
        /// som klickades senast.
        /// </summary>
        private void ClickInTree(TreeNode? node, bool ctrl, bool shift)
        {
            if (_updatingTree || node?.Tag is not { } item) return;
            _selectingFromTree = true;
            try
            {
                // Root markeras alltid ensam.
                if (ReferenceEquals(item, SceneSelection.Root))
                {
                    _treeAnchor = null;
                    sceneView.Selected = item;
                    return;
                }
                if (shift && NodeRange(_treeAnchor ?? sceneView.Selected, item) is { } range)
                {
                    sceneView.RestoreSelection([.. range.OfType<SceneVerlet>()], [.. range.OfType<SceneConstraint>()], [.. range.OfType<SceneSide>()], item);
                    return;
                }
                _treeAnchor = item;
                if (ctrl) sceneView.ToggleSelected(item);
                else sceneView.Selected = item;
            }
            finally
            {
                _selectingFromTree = false;
            }
        }

        /// <summary>Det som de synliga noderna från <paramref name="from"/> till <paramref name="to"/> visar, eller null om en av dem inte syns.</summary>
        private List<object>? NodeRange(object? from, object to)
        {
            if (from == null) return null;
            var visible = new List<object>();
            for (var node = verletTree.Nodes.Count > 0 ? verletTree.Nodes[0] : null; node != null; node = node.NextVisibleNode)
                if (node.Tag != null) visible.Add(node.Tag);
            int a = visible.FindIndex(o => ReferenceEquals(o, from)), b = visible.FindIndex(o => ReferenceEquals(o, to));
            return a < 0 || b < 0 ? null : visible.GetRange(Math.Min(a, b), Math.Abs(a - b) + 1);
        }

        /// <summary>
        /// Ritar en nods text. En TreeView kan själv bara visa en markerad nod, så här ritas alla som är markerade i bilden
        /// likadant, och trädets egen markerade nod bara om den är markerad i bilden. Då visar trädet alltid samma sak som bilden.
        /// </summary>
        private void DrawTreeNode(object? sender, DrawTreeNodeEventArgs e)
        {
            if (e.Node is not { } node || e.Bounds.IsEmpty) return;
            bool marked = node.Tag != null && _treeSelection.Contains(node.Tag);
            var back = ReferenceEquals(node, _dropTarget) ? TreeDropBackColor : marked ? SystemColors.Highlight : verletTree.BackColor;
            var fore = ReferenceEquals(node, _dropTarget) ? verletTree.ForeColor
                : marked ? SystemColors.HighlightText : node.ForeColor.IsEmpty ? verletTree.ForeColor : node.ForeColor;
            using var brush = new SolidBrush(back);
            e.Graphics.FillRectangle(brush, e.Bounds);
            TextRenderer.DrawText(e.Graphics, node.Text, node.NodeFont ?? verletTree.Font, e.Bounds, fore, back,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix
                                  | TextFormatFlags.SingleLine | TextFormatFlags.NoClipping);
        }

        /// <summary>
        /// Uppdaterar trädet efter scenen: bygger om det om en Verlet eller constraint har lagts till, tagits bort, flyttats
        /// till en annan förälder eller fått en annan text, och markerar sedan det som är markerat i bilden.
        /// </summary>
        private void UpdateVerletTree()
        {
            _scene.NumberConstraints(); // en rörelse läggs till efter kroppen, när panelen redan är uppdaterad
            var names = JointNames();
            var shape = _scene.Verlets.Select(v => (v, v.Id, v.Parent, TreeText(v, names))).ToList();
            var parents = _scene.Verlets.GroupBy(v => v.Id).ToDictionary(g => g.Key, g => g.First().Parent);
            _scene.NumberSides();
            var constraints = _scene.Constraints.Select(c => (c, OwnerOf(c, parents), c.Type == SceneConstraintType.Plane
                ? $"Plane {c.Id}: {NameOf(c.A, names)} – Side {_scene.Sides.FirstOrDefault(s => s.Connects(c.Corners!))?.Id}" : ConstraintText(c, names))).ToList();
            var sides = _scene.Sides.Select(s => (s, NearestAround(s.Corners, parents), $"Side {s.Id}: {string.Join(" – ", s.Corners.Select(id => NameOf(id, names)))}")).ToList();
            if (_rootNode == null || !shape.SequenceEqual(_treeShape) || !constraints.SequenceEqual(_treeConstraints) || !sides.SequenceEqual(_treeSides))
                RebuildVerletTree(shape, constraints, sides);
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
        /// En constraints text i trädet: typnamnet, numret och vilka Verlets den gäller. En rörelse
        /// visar i stället rörelsefilens namn, eller viloställning. Ett låst fast avstånd har en stjärna sist.
        /// </summary>
        private static string ConstraintText(SceneConstraint c, Dictionary<int, string> names)
        {
            string a = NameOf(c.A, names), b = NameOf(c.B, names);
            return c.Type switch
            {
                SceneConstraintType.Motion => $"Motion {c.Id}: {MotionFileOf(c)}",
                SceneConstraintType.Inside => $"Inside {c.Id}: {a} i {b}",
                SceneConstraintType.Angle when c.Joint is int joint => $"Angle {c.Id}: {a} – {NameOf(joint, names)} – {b}",
                SceneConstraintType.Distance when !c.Unlocked => $"Distance {c.Id}: {a} – {b} *",
                _ => $"{c.Type} {c.Id}: {a} – {b}"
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
            var ids = new List<int> { c.A, c.B };
            if (c.Joint is int joint) ids.Add(joint);
            ids.AddRange(c.Corners ?? []);
            return NearestAround(ids, parents);
        }

        /// <summary>Den närmaste Verlet som rymmer alla i <paramref name="ids"/>, eller är en av dem, eller null om det inte finns någon.</summary>
        private static int? NearestAround(List<int> ids, Dictionary<int, int?> parents)
        {
            // Varje Verlets kedja av föräldrar, från den själv och utåt; en ring av föräldrar bryts.
            List<int> Chain(int id)
            {
                var chain = new List<int>();
                for (int? at = id; at is int v && parents.ContainsKey(v) && !chain.Contains(v); at = parents[v]) chain.Add(v);
                return chain;
            }
            var common = Chain(ids[0]);
            foreach (var id in ids.Skip(1))
            {
                var chain = Chain(id).ToHashSet();
                common.RemoveAll(v => !chain.Contains(v));
            }
            return common.Count > 0 ? common[0] : null;
        }

        private void RebuildVerletTree(List<(SceneVerlet Verlet, int Id, int? Parent, string Text)> shape,
                                       List<(SceneConstraint Constraint, int? Owner, string Text)> constraints,
                                       List<(SceneSide Side, int? Owner, string Text)> sides)
        {
            // Utfällda noder förblir utfällda, och trädet står kvar där det var rullat.
            // Efter Verletarnas id nu, som kan vara nya efter Verlet > Renumber.
            var expanded = _treeNodes.Values.Where(n => n.IsExpanded).Select(n => ((SceneVerlet)n.Tag!).Id).ToHashSet();
            var topTag = verletTree.TopNode?.Tag;
            bool first = !ReferenceEquals(_treeScene, _scene); // en ny eller öppnad scen visas med översta nivån utfälld
            bool rootClosed = !first && _rootNode is { IsExpanded: false, Nodes.Count: > 0 };

            _updatingTree = true;
            verletTree.BeginUpdate();
            try
            {
                verletTree.Nodes.Clear();
                verletTree.Nodes.Add(_rootNode = new TreeNode("Root") { Tag = SceneSelection.Root });
                _treeNodes.Clear();
                _constraintNodes.Clear();
                _sideNodes.Clear();
                var texts = shape.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First().Text);
                foreach (var verlet in _scene.Verlets)
                    _treeNodes[verlet.Id] = new TreeNode(texts[verlet.Id]) { Tag = verlet };

                TreeNodeCollection NodesOf(int? owner) =>
                    owner is int id && _treeNodes.TryGetValue(id, out var ownerNode) ? ownerNode.Nodes : _rootNode.Nodes;

                // En rörelse först under kroppens omslutande Verlet, före lederna.
                foreach (var (constraint, owner, text) in constraints.Where(c => c.Constraint.Type == SceneConstraintType.Motion))
                    NodesOf(owner).Add(_constraintNodes[constraint] = new TreeNode(text) { Tag = constraint, ForeColor = TreeMotionColor });

                // En Verlet vars förälder inte finns, eller som skulle hamna i en ring av föräldrar, läggs direkt i Root.
                foreach (var verlet in _scene.Verlets.OrderBy(v => v.Id))
                {
                    var node = _treeNodes[verlet.Id];
                    if (verlet.Parent is int parent && _treeNodes.TryGetValue(parent, out var parentNode) && !IsInside(parentNode, verlet.Id))
                        parentNode.Nodes.Add(node);
                    else
                        _rootNode.Nodes.Add(node);
                }

                // Sidorna efter Verletarna under samma Verlet.
                foreach (var (side, owner, text) in sides)
                    NodesOf(owner).Add(_sideNodes[side] = new TreeNode(text) { Tag = side, ForeColor = TreeSideColor });

                // De andra constraints efter Verletarna under samma Verlet, i scenens ordning.
                foreach (var (constraint, owner, text) in constraints.Where(c => c.Constraint.Type != SceneConstraintType.Motion))
                    NodesOf(owner).Add(_constraintNodes[constraint] = new TreeNode(text) { Tag = constraint, ForeColor = TreeConstraintColor });

                foreach (var (id, node) in _treeNodes)
                    if (expanded.Contains(id) || (first && ReferenceEquals(node.Parent, _rootNode))) node.Expand();
                if (!rootClosed) _rootNode.Expand();
                var topNode = topTag switch
                {
                    SceneVerlet v when _treeNodes.TryGetValue(v.Id, out var n) => n,
                    SceneConstraint c when _constraintNodes.TryGetValue(c, out var n) => n,
                    SceneSide s when _sideNodes.TryGetValue(s, out var n) => n,
                    _ => first || ReferenceEquals(topTag, SceneSelection.Root) ? _rootNode : null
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
            _treeSides = sides;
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
        /// Markerar i trädet precis det som är markerat i bilden. Har markeringen ändrats, och inte i trädet, fälls föräldrarna
        /// till det markerade ut, så att allt syns, och trädet rullas till det senast markerade.
        /// </summary>
        private void ShowSelectionInTree()
        {
            var selection = sceneView.SelectedVerlets.Cast<object>().Concat(sceneView.SelectedConstraints).Concat(sceneView.SelectedSides).ToList();
            if (sceneView.Selection.RootSelected) selection.Add(SceneSelection.Root);
            bool changed = !_treeSelection.SetEquals(selection);
            if (changed)
            {
                _treeSelection.Clear();
                _treeSelection.UnionWith(selection);
                verletTree.Invalidate();
            }
            if (_selectingFromTree) return;

            _updatingTree = true;
            try
            {
                if (changed)
                    foreach (var parent in selection.Select(o => NodeOf(o)?.Parent).OfType<TreeNode>().Distinct().ToList())
                        for (var node = parent; node != null; node = node.Parent)
                            if (!node.IsExpanded) node.Expand();
                var selected = NodeOf(sceneView.Selected);
                if (!ReferenceEquals(verletTree.SelectedNode, selected)) verletTree.SelectedNode = selected;
            }
            finally
            {
                _updatingTree = false;
            }

            TreeNode? NodeOf(object? item) => item switch
            {
                SceneVerlet v => _treeNodes.GetValueOrDefault(v.Id),
                SceneConstraint c => _constraintNodes.GetValueOrDefault(c),
                SceneSide s => _sideNodes.GetValueOrDefault(s),
                _ => ReferenceEquals(item, SceneSelection.Root) ? _rootNode : null
            };
        }
    }
}

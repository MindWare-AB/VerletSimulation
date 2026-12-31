using System.Numerics;

namespace VerletCore
{
    /// <summary>
    /// Läser en scenfil från VerletEditor, så att editorn och VerletSimulation får samma scen ur den: scenens egen Verlet tas
    /// bort (<see cref="SceneRoot.Detach"/>), och en fil från en äldre version görs om till dagens form. En fil som VerletSimulation
    /// har sparat blir en vanlig scen, se <see cref="FromSimulation"/>.
    /// </summary>
    public static class EditorSceneFile
    {
        /// <summary>
        /// Scenen i filen, och vad som gjordes om i en äldre fil: rörelsen ur fältet "motion", hur många grader den och kroppen
        /// vreds, den nya omslutande Verleten runt kroppen, och rörelse-constrainten som rörelsen blev. Null för det som inte behövdes.
        /// FromSimulation säger om filen är sparad av VerletSimulation.
        /// </summary>
        public sealed record Opened(Scene Scene, SceneMotion? OldMotion, float? Turned, SceneVerlet? NewRing, SceneConstraint? Converted,
                                    bool FromSimulation = false);

        /// <summary>Läser filen. Kastar som <see cref="Scene.Load"/> om den inte är en giltig scen.</summary>
        public static Opened Load(string path)
        {
            var opened = Read(path);
            SharedVerlets.Update(opened.Scene); // fotbollen är som i sin egen fil
            return opened;
        }

        private static Opened Read(string path)
        {
            if (IsFromSimulation(path)) return new Opened(FromSimulation(path), null, null, null, null, true);
            var scene = Scene.Load(path);
            // En fil som sparades innan rörelsen blev en constraint, före 19 december, har rörelsen i fältet "motion".
            var motion = MotionConstraints.In(scene).Any() ? null : SceneMotion.ReadFrom(path);
            SceneRoot.Detach(scene);
            var turned = AlignOpenedBody(scene, motion);
            var ring = AddMissingEnclosing(scene, motion);
            // Den gamla rörelsen blir en rörelse-constraint på kroppens omslutande Verlet.
            var converted = motion == null ? null
                : MotionConstraints.AddTo(scene, motion, motion.Joints.GroupBy(j => j.Name).ToDictionary(g => g.Key, g => g.First().Verlet));
            return new Opened(scene, motion, turned, ring, converted);
        }

        private static bool IsFromSimulation(string path)
        {
            try { return SavedSceneFile.IsSaved(path); }
            catch (System.Text.Json.JsonException) { return false; } // Scene.Load säger vad som är fel
        }

        /// <summary>
        /// Scenen i en fil som VerletSimulation har sparat, med varje Verlet där den var i simuleringen och varje kropps rörelse som
        /// en rörelse-constraint, som i en scen från editorn. Farterna, tiden och bildrutan följer inte med, så testet börjar från
        /// vila i rörelsens början. Kastar InvalidDataException om filen inte stämmer.
        /// </summary>
        private static Scene FromSimulation(string path)
        {
            try
            {
                var saved = SavedSceneFile.Load(path);
                var scene = Scene.FromJson(saved.Scene!.ToJsonString());
                if (saved.Verlets.Count != scene.Verlets.Count || saved.Verlets.Any(v => v.Position is not { Length: 3 } p || !p.All(float.IsFinite)))
                    throw new InvalidDataException("Verletarna i simuleringen stämmer inte med scenen.");
                // Simuleringens Verlets är sparade i scenens ordning.
                for (int i = 0; i < scene.Verlets.Count; i++)
                    scene.Verlets[i].Position = new Vector3(saved.Verlets[i].Position[0], saved.Verlets[i].Position[1], saved.Verlets[i].Position[2]);
                scene.Camera = null; // vyn i scenen är från innan kropparna rörde sig, så hela scenen visas
                foreach (var body in saved.Bodies)
                {
                    // En kropp från editorn har redan sin rörelse i scenen; en från Body > Add har den bara i filen.
                    if (MotionConstraints.In(scene).Any(c => c.A == body.Ring)) continue;
                    if (body.Motion == null || body.Joints.Values.Any(id => scene.Find(id) == null) || MotionConstraints.AddTo(scene, body.Motion, body.Joints) == null)
                        throw new InvalidDataException("En kropp stämmer inte med scenen.");
                }
                scene.Validate();
                return scene;
            }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or ArgumentException or InvalidOperationException or FormatException
                                           or NullReferenceException or NotSupportedException)
            {
                throw new InvalidDataException(ex.Message, ex);
            }
        }

        /// <summary>
        /// En fil som sparades innan Import Motion vred rörelsen till x-led, före 19 december, har kroppen i rörelsefilens
        /// egen riktning, ofta längs z, så att den går rakt mot betraktaren i editorns 2D-vy. Då vrids rörelsen som vid
        /// Import Motion, med <see cref="SceneMotion.AlignWalkWithX"/>, och kroppens leder lika mycket kring rot-Verleten,
        /// och alla läggs i z = 0. Returnerar vridningen i grader, eller null om rörelsen redan ligger i planet eller
        /// inte alla leder finns.
        /// </summary>
        private static float? AlignOpenedBody(Scene scene, SceneMotion? motion)
        {
            if (motion is not { Planar: false, Joints.Count: > 0 }) return null;
            var root = motion.Joints.FirstOrDefault(j => j.Name == SceneMotion.RootName) is { } r ? scene.Find(r.Verlet) : null;
            var verlets = motion.Joints.Select(j => scene.Find(j.Verlet)).ToList();
            if (root == null || verlets.Any(v => v == null)) return null;

            // Kroppen byggs om som vid Import Motion, ur första bildrutan i den vridna, platta rörelsen: varje led på
            // sin plats räknat från roten, som står kvar där den stod men i z = 0. Fasta avstånd mellan lederna får
            // de nya längderna och vinklarna nya gränser, ur rörelsens alla bildrutor i planet; de gamla kom från
            // ställningen i 3D och skulle annars dra kroppen ur form.
            motion.AlignWalkWithX(planar: true);
            var ids = motion.Joints.GroupBy(j => j.Name).ToDictionary(g => g.Key, g => g.First().Verlet);
            var pose = motion.JointPositions(0);
            if (!pose.TryGetValue(SceneMotion.RootName, out var poseRoot)) return null;
            float scale = (float)motion.Scale;
            var rootAt = new Vector3(root.X, root.Y, 0f);
            foreach (var (name, id) in ids)
                if (pose.TryGetValue(name, out var p) && scene.Find(id) is { } v)
                    v.Position = rootAt + (p - poseRoot) * scale;

            var body = ids.Values.ToHashSet();
            foreach (var c in scene.Constraints.Where(c => c.Type == SceneConstraintType.Distance && body.Contains(c.A) && body.Contains(c.B)))
                c.Distance = MathF.Max(0.001f, Vector3.Distance(scene.Find(c.A)!.Position, scene.Find(c.B)!.Position));
            scene.Constraints.RemoveAll(c => c.Type == SceneConstraintType.Angle && c.Joint is int j && body.Contains(j));
            TestScene.AddAnglesTo(scene, motion.JointAngles().Where(a => ids.ContainsKey(a.A) && ids.ContainsKey(a.Joint) && ids.ContainsKey(a.B)
                                                                       && (a.Twist is not { } t || (ids.ContainsKey(t.Origin) && ids.ContainsKey(t.Left) && ids.ContainsKey(t.Right)))).ToList(), ids);
            return (float)(motion.Heading * 180.0 / Math.PI);
        }

        /// <summary>
        /// En fil som sparades innan File > Import Motion lade kroppen i en omslutande Verlet, före 15 december, har
        /// kroppens leder lösa på översta nivån; den ring som omslöt dem i filen var scenens egen, som
        /// <see cref="SceneRoot.Detach"/> just har tagit bort. Då läggs lederna i en ny omslutande Verlet, som vid Import
        /// Motion: den minsta ringen runt dem, med kroppens massa, som var och en har en constraint inuti mot och som hålls
        /// så liten som möjligt. Lederna är de Verlets som rörelsens leder pekar på. Det görs bara när alla finns och
        /// ingen av dem redan ligger i en annan Verlet. Returnerar den nya Verleten, eller null om inget behövdes.
        /// </summary>
        private static SceneVerlet? AddMissingEnclosing(Scene scene, SceneMotion? motion)
        {
            if (motion?.Joints is not { Count: > 0 } joints) return null;
            var ids = joints.Select(j => j.Verlet).Distinct().ToList();
            var verlets = ids.Select(scene.Find).ToList();
            if (verlets.Any(v => v == null || v.Parent != null || v.Enclosing)) return null;
            return TestScene.AddEnclosing(scene, ids, MotionBody.TotalMass);
        }
    }
}

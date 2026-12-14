namespace VerletEditor
{
    public partial class EditorForm
    {
        /// <summary>En kropp ur en rörelse, i ställningen i första bildrutan: lederna, benen och vinklarna vid lederna.</summary>
        private sealed record MotionBody(SceneMotion Motion,
                                         List<(string name, System.Numerics.Vector3 position, Color color)> Joints,
                                         List<(string a, string b)> Bones,
                                         List<MotionAngle> Angles)
        {
            /// <summary>Massan för varje led, så att hela kroppen väger <see cref="MotionTotalMass"/>.</summary>
            public float JointMass => MotionTotalMass / Joints.Count;
        }
    }
}

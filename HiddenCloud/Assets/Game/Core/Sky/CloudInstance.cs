namespace Game.Core.Sky
{
    public enum CloudKind
    {
        /// <summary>Ordinary cloud, no shape.</summary>
        Plain = 0,
        /// <summary>Forms one of the level's target shapes.</summary>
        Pattern = 1,
        /// <summary>Forms a recognisable shape that is not a target.</summary>
        Decoy = 2,
    }

    public enum CloudState
    {
        Approaching = 0,
        Found = 1,
        Passed = 2,
    }

    /// <summary>One cloud in the field. X/Y are lateral offsets; Depth is distance in front of the camera.</summary>
    public sealed class CloudInstance
    {
        public int Id;
        public CloudKind Kind;
        /// <summary>Shape for Pattern and Decoy clouds; null for Plain.</summary>
        public string ShapeId;
        public float X;
        public float Y;
        public float Depth;
        public float Scale = 1f;
        /// <summary>Per-cloud seed so a renderer can build the same puffs every time.</summary>
        public int Seed;
        public CloudState State;

        public bool HasShape => Kind != CloudKind.Plain;
    }
}

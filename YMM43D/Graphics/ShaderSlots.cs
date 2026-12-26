namespace YMM43D.Graphics
{
    public static class ShaderSlots
    {
        public const int Texture = 0;
        public const int Lights = 1;
        public const int ShadowMaps = 2;
        public const int Bones = 3;
        public const int Morphs = 4;
        public const int Bump = 5;
        public const int Glow = 6;
        public const int Feel = 7;
        public const int Shade = 8;
        public const int Mirror = 9;
        public const int Occlusion = 10;
        public const int Instances = 11;
        public const int Sphere = 12;

        public const int TextureSampler = 0;
        public const int ShadowSampler = 1;
        public const int OcclusionSampler = 2;
        public const int SphereSampler = 3;

        public const int SceneConstants = 0;
        public const int OwnConstants = 1;
        public const int InstanceConstants = 3;
    }
}

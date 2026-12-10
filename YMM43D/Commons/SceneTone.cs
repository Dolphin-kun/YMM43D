namespace YMM43D.Commons
{
    public readonly record struct SceneTone(float Exposure, float Compress, float Bloom, float Spread)
    {
        private const float WidestGlow = 0.1f;

        public static SceneTone None { get; } = new(1f, 0f, 0f, 0.5f);

        public bool IsNeutral => Exposure == 1f && Compress <= 0f && Bloom <= 0f;

        public float GlowReach(float screenHeight) => Bloom > 0f ? Math.Clamp(Spread, 0.01f, 1f) * WidestGlow * screenHeight : 0f;
    }
}

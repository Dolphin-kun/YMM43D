namespace YMM43D.Commons
{
    public readonly record struct SceneOcclusion(float Strength, float Reach)
    {
        public static SceneOcclusion None { get; } = new(0f, 0f);

        public bool IsOn => Strength > 0f && Reach > 0f;
    }
}

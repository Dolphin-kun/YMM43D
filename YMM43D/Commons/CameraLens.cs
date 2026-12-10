namespace YMM43D.Commons
{
    public readonly record struct CameraLens(float Focus, float Blur)
    {
        private const float NearReach = 2f;

        public bool Blurs => Blur > 0f && Focus > 0f;

        public float Reach => Blurs ? Blur * NearReach : 0f;
    }
}

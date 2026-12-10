namespace YMM43D.Commons
{
    public readonly record struct SceneMirror(string Image, float Ambient, float Turn, float Strength)
    {
        public static SceneMirror None => new(string.Empty, 0f, 0f, 1f);

        public string Path => Image ?? string.Empty;

        public bool HasImage => !string.IsNullOrEmpty(Image);
    }
}

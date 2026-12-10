using Vortice.Direct3D11;

namespace YMM43D.Graphics
{
    public static class SceneImages
    {
        private static readonly DeviceResourceCache<ImageTextures> shared = new(device => new ImageTextures(device));

        public static (ID3D11ShaderResourceView? View, float Levels) Get(ID3D11Device device, ID3D11DeviceContext context, string path)
        {
            if (!shared.TryGet(device, out var images))
                return (null, 0f);

            lock (images)
                return images.Get(context, path);
        }
    }
}

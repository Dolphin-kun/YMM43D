using Vortice.Direct3D11;

namespace YMM43D.Graphics.Models
{
    internal sealed class SharedTextures(ID3D11Device device) : IDisposable
    {
        private const byte FaintLeast = 127;
        private const byte FaintMost = 250;

        private static readonly DeviceResourceCache<SharedTextures> shared = new(device => new SharedTextures(device));

        private readonly Lock gate = new();
        private readonly Dictionary<ModelImage, Texture> kept = [with(ReferenceEqualityComparer.Instance)];

        public static SharedTextures For(ID3D11Device device) => shared.Get(device);

        public Texture? Take(ID3D11DeviceContext context, ModelImage image)
        {
            lock (gate)
            {
                if (kept.TryGetValue(image, out var known))
                    return known.Shared();

                if (ModelTexture.Create(device, context, image) is not { } made)
                    return null;

                return kept[image] = new Texture(this, image, made.Texture, made.View);
            }
        }

        public void Dispose()
        {
            lock (gate)
                kept.Clear();
        }

        private static bool HasFaint(ModelImage image)
        {
            for (var i = 3; i < image.Pixels.Length; i += 4)
            {
                if (image.Pixels[i] is > FaintLeast and < FaintMost)
                    return true;
            }

            return false;
        }

        public sealed class Texture(SharedTextures owner, ModelImage image, ID3D11Texture2D texture, ID3D11ShaderResourceView view) : IDisposable
        {
            private int users = 1;

            public ID3D11ShaderResourceView View { get; } = view;

            public bool IsFaint { get; } = HasFaint(image);

            public Texture Shared()
            {
                users++;

                return this;
            }

            public void Dispose()
            {
                lock (owner.gate)
                {
                    if (--users > 0)
                        return;

                    if (owner.kept.GetValueOrDefault(image) == this)
                        owner.kept.Remove(image);

                    View.Dispose();
                    texture.Dispose();
                }
            }
        }
    }
}

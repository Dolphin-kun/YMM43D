using Vortice.Direct3D11;
using Vortice.DXGI;

namespace YMM43D.Graphics
{
    public sealed class FloatLayer : IDisposable
    {
        private readonly ID3D11Texture2D texture;

        public FloatLayer(ID3D11Device device, int width, int height, Format format = Format.R16G16B16A16_Float)
        {
            Device = device;
            Width = width;
            Height = height;

            texture = device.CreateTexture2D(new Texture2DDescription
            {
                Width = width,
                Height = height,
                MipLevels = 1,
                ArraySize = 1,
                Format = format,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
            });

            Target = device.CreateRenderTargetView(texture);
            View = device.CreateShaderResourceView(texture);
        }

        public ID3D11Device Device { get; }

        public int Width { get; }

        public int Height { get; }

        public ID3D11RenderTargetView Target { get; }

        public ID3D11ShaderResourceView View { get; }

        public void Dispose()
        {
            View.Dispose();
            Target.Dispose();
            texture.Dispose();
        }
    }
}

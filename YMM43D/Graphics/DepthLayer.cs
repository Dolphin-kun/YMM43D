using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace YMM43D.Graphics
{
    internal sealed class DepthLayer : IDisposable
    {
        private readonly ID3D11Texture2D texture;

        public DepthLayer(ID3D11Device device, int width, int height)
        {
            texture = device.CreateTexture2D(new Texture2DDescription
            {
                Width = width,
                Height = height,
                MipLevels = 1,
                ArraySize = 1,
                Format = Format.R24G8_Typeless,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.DepthStencil | BindFlags.ShaderResource,
            });

            Target = device.CreateDepthStencilView(texture, new DepthStencilViewDescription(texture, DepthStencilViewDimension.Texture2D, Format.D24_UNorm_S8_UInt));
            View = device.CreateShaderResourceView(texture, new ShaderResourceViewDescription(texture, ShaderResourceViewDimension.Texture2D, Format.R24_UNorm_X8_Typeless));
        }

        public ID3D11DepthStencilView Target { get; }

        public ID3D11ShaderResourceView View { get; }

        public void Dispose()
        {
            View.Dispose();
            Target.Dispose();
            texture.Dispose();
        }
    }
}

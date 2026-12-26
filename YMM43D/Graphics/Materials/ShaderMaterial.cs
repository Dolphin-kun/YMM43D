using System.Reflection;
using Vortice.Direct3D11;
using YMM43D.Commons;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Graphics.Materials
{
    public class ShaderMaterial : IMaterial
    {
        private readonly DisposeCollector disposer = new();

        public ID3D11VertexShader VertexShader { get; }

        public ID3D11PixelShader PixelShader { get; }

        public ID3D11PixelShader DepthShader { get; }

        public byte[] VertexShaderBytecode { get; }

        public ShaderMaterial(ID3D11Device device, Assembly assembly, string vertexShader, string pixelShader, string? depthShader = null)
        {
            VertexShaderBytecode = ShaderLibrary.Load(assembly, vertexShader);
            VertexShader = disposer.CollectEx(device.CreateVertexShader(VertexShaderBytecode));
            PixelShader = disposer.CollectEx(device.CreatePixelShader(ShaderLibrary.Load(assembly, pixelShader)));
            DepthShader = depthShader is null ? PixelShader : disposer.CollectEx(device.CreatePixelShader(ShaderLibrary.Load(assembly, depthShader)));
        }

        public void Dispose()
        {
            disposer.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}

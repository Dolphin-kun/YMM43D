using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
using YMM43D.Commons;

namespace YMM43D.Graphics
{
    public sealed class AmbientOcclusion : IDisposable
    {
        public const int Slot = 10;
        public const int SamplerSlot = 2;

        private const string Shader = "Occlusion.hlsl";

        private static readonly DeviceResourceCache<Shaders> shared = new(device => new Shaders(device));
        private static readonly ID3D11ShaderResourceView[] Unbound = [null!, null!];

        private Layers? layers;

        public ID3D11DepthStencilView? Depth => layers?.DepthTarget;

        public bool Prepare(ID3D11Device device, int width, int height)
        {
            if (width <= 0 || height <= 0)
                return false;

            if (layers is { } held && held.Device == device && held.Width == width && held.Height == height)
                return true;

            layers?.Dispose();
            layers = new Layers(device, width, height);

            return true;
        }

        public ID3D11ShaderResourceView? Gather(ID3D11DeviceContext context, int usedWidth, int usedHeight, in Matrix4x4 projection, in SceneOcclusion occlusion)
        {
            if (!occlusion.IsOn || layers is not { } held || !shared.TryGet(held.Device, out var shaders))
                return null;

            if (!Matrix4x4.Invert(projection, out var unproject))
                return null;

            var halfWidth = Math.Min(held.Raw.Width, (usedWidth + 1) / 2);
            var halfHeight = Math.Min(held.Raw.Height, (usedHeight + 1) / 2);

            var constants = new OcclusionConstants
            {
                Unproject = Matrix4x4.Transpose(unproject),
                Look = new Vector4(occlusion.Reach, MathF.Abs(projection.M22) * usedHeight * 0.5f, projection.M34 != 0f ? 1f : 0f, 0f),
                Full = new Vector4(usedWidth, usedHeight, halfWidth, halfHeight),
            };

            context.UpdateSubresource(in constants, shaders.Constants);
            context.IASetInputLayout(null);
            context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            context.VSSetShader(shaders.Vertex);
            context.RSSetState(null);
            context.OMSetDepthStencilState(null);
            context.OMSetBlendState(null);
            context.PSSetConstantBuffer(0, shaders.Constants);

            Pass(context, shaders.Gather, held.Raw.Target, halfWidth, halfHeight, [held.DepthView]);
            Pass(context, shaders.Smooth, held.Smooth.Target, halfWidth, halfHeight, [held.DepthView, held.Raw.View]);

            context.PSSetShaderResources(0, Unbound);

            return held.Smooth.View;
        }

        public void Dispose()
        {
            layers?.Dispose();
            layers = null;
        }

        private static void Pass(
            ID3D11DeviceContext context,
            ID3D11PixelShader pixel,
            ID3D11RenderTargetView target,
            int width,
            int height,
            ID3D11ShaderResourceView[] sources)
        {
            context.PSSetShaderResources(0, Unbound);
            context.OMSetRenderTargets(target, null);
            context.RSSetViewport(new Viewport(0, 0, width, height));
            context.PSSetShader(pixel);
            context.PSSetShaderResources(0, sources);
            context.Draw(3, 0);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct OcclusionConstants
        {
            public Matrix4x4 Unproject;
            public Vector4 Look;
            public Vector4 Full;
        }

        private sealed class Layers : IDisposable
        {
            private readonly ID3D11Texture2D depth;

            public Layers(ID3D11Device device, int width, int height)
            {
                Device = device;
                Width = width;
                Height = height;

                depth = device.CreateTexture2D(new Texture2DDescription
                {
                    Width = width,
                    Height = height,
                    MipLevels = 1,
                    ArraySize = 1,
                    Format = Format.R32_Typeless,
                    SampleDescription = new SampleDescription(1, 0),
                    Usage = ResourceUsage.Default,
                    BindFlags = BindFlags.DepthStencil | BindFlags.ShaderResource,
                });

                DepthTarget = device.CreateDepthStencilView(depth, new DepthStencilViewDescription(DepthStencilViewDimension.Texture2D, Format.D32_Float));
                DepthView = device.CreateShaderResourceView(depth, new ShaderResourceViewDescription(ShaderResourceViewDimension.Texture2D, Format.R32_Float, 0, 1));
                Raw = new FloatLayer(device, (width + 1) / 2, (height + 1) / 2, Format.R8_UNorm);
                Smooth = new FloatLayer(device, Raw.Width, Raw.Height, Format.R8_UNorm);
            }

            public ID3D11Device Device { get; }

            public int Width { get; }

            public int Height { get; }

            public ID3D11DepthStencilView DepthTarget { get; }

            public ID3D11ShaderResourceView DepthView { get; }

            public FloatLayer Raw { get; }

            public FloatLayer Smooth { get; }

            public void Dispose()
            {
                Smooth.Dispose();
                Raw.Dispose();
                DepthView.Dispose();
                DepthTarget.Dispose();
                depth.Dispose();
            }
        }

        private sealed class Shaders : IDisposable
        {
            public Shaders(ID3D11Device device)
            {
                var assembly = typeof(AmbientOcclusion).Assembly;

                Vertex = device.CreateVertexShader(ShaderLibrary.Compile(assembly, Shader, "VSMain", "vs_5_0"));
                Gather = device.CreatePixelShader(ShaderLibrary.Compile(assembly, Shader, "PSGather", "ps_5_0"));
                Smooth = device.CreatePixelShader(ShaderLibrary.Compile(assembly, Shader, "PSSmooth", "ps_5_0"));
                Constants = D3D11Buffers.CreateConstantBuffer<OcclusionConstants>(device);
            }

            public ID3D11VertexShader Vertex { get; }

            public ID3D11PixelShader Gather { get; }

            public ID3D11PixelShader Smooth { get; }

            public ID3D11Buffer Constants { get; }

            public void Dispose()
            {
                Constants.Dispose();
                Smooth.Dispose();
                Gather.Dispose();
                Vertex.Dispose();
            }
        }
    }
}

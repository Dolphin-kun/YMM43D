using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
using YMM43D.Commons;

namespace YMM43D.Graphics
{
    public sealed class FocusBlur : IDisposable
    {
        private const int TileSize = 8;
        private const float MostRadius = 200f;

        private static readonly DeviceResourceCache<Shaders> shared = new(device => new Shaders(device));
        private static readonly ID3D11ShaderResourceView[] Unbound = [null!, null!, null!, null!, null!];

        private Layers? layers;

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

        public ID3D11ShaderResourceView? Apply(
            ID3D11DeviceContext context,
            ID3D11ShaderResourceView scene,
            ID3D11ShaderResourceView depth,
            int usedWidth,
            int usedHeight,
            in Matrix4x4 projection,
            in CameraLens lens,
            float scale)
        {
            if (!lens.Blurs || layers is not { } held || !shared.TryGet(held.Device, out var shaders))
                return null;

            var halfWidth = Math.Min(held.Color.Width, (usedWidth + 1) / 2);
            var halfHeight = Math.Min(held.Color.Height, (usedHeight + 1) / 2);
            var tileWidth = Math.Min(held.Tiles.Width, (halfWidth + TileSize - 1) / TileSize);
            var tileHeight = Math.Min(held.Tiles.Height, (halfHeight + TileSize - 1) / TileSize);

            var constants = new FocusConstants
            {
                Depth = new Vector4(projection.M33, projection.M43, projection.M34, projection.M44),
                Lens = new Vector4(lens.Focus, lens.Blur * scale, MathF.Min(lens.Reach * scale, MostRadius), 0f),
                Full = new Vector4(usedWidth, usedHeight, held.Width, held.Height),
                Half = new Vector4(halfWidth, halfHeight, held.Color.Width, held.Color.Height),
            };

            context.UpdateSubresource(in constants, shaders.Constants);
            context.IASetInputLayout(null);
            context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            context.VSSetShader(shaders.Vertex);
            context.RSSetState(null);
            context.OMSetDepthStencilState(null);
            context.OMSetBlendState(null);
            context.PSSetSampler(0, RenderStates.For(held.Device).LinearSampler);
            context.PSSetConstantBuffer(0, shaders.Constants);

            Pass(context, shaders.Prepare, [held.Color.Target, held.Info.Target], halfWidth, halfHeight, [scene, depth]);
            Pass(context, shaders.Tiles, [held.Tiles.Target], tileWidth, tileHeight, [held.Info.View, held.Color.View]);
            Pass(context, shaders.Dilate, [held.Reach.Target], tileWidth, tileHeight, [held.Tiles.View]);
            Pass(context, shaders.Gather, [held.Soft.Target, held.Front.Target, held.Share.Target], halfWidth, halfHeight, [held.Color.View, held.Info.View, held.Reach.View]);
            Pass(context, shaders.Combine, [held.Focused.Target], usedWidth, usedHeight, [scene, depth, held.Soft.View, held.Front.View, held.Share.View]);

            context.PSSetShaderResources(0, Unbound);

            return held.Focused.View;
        }

        public void Dispose()
        {
            layers?.Dispose();
            layers = null;
        }

        private static void Pass(
            ID3D11DeviceContext context,
            ID3D11PixelShader pixel,
            ID3D11RenderTargetView[] targets,
            int width,
            int height,
            ID3D11ShaderResourceView[] sources)
        {
            context.PSSetShaderResources(0, Unbound);
            context.OMSetRenderTargets(targets, null);
            context.RSSetViewport(new Viewport(0, 0, width, height));
            context.PSSetShader(pixel);
            context.PSSetShaderResources(0, sources);
            context.Draw(3, 0);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FocusConstants
        {
            public Vector4 Depth;
            public Vector4 Lens;
            public Vector4 Full;
            public Vector4 Half;
        }

        private sealed class Layers : IDisposable
        {
            public Layers(ID3D11Device device, int width, int height)
            {
                var halfWidth = (width + 1) / 2;
                var halfHeight = (height + 1) / 2;

                Device = device;
                Width = width;
                Height = height;
                Focused = new FloatLayer(device, width, height);
                Color = new FloatLayer(device, halfWidth, halfHeight);
                Info = new FloatLayer(device, halfWidth, halfHeight, Format.R32G32_Float);
                Soft = new FloatLayer(device, halfWidth, halfHeight);
                Front = new FloatLayer(device, halfWidth, halfHeight);
                Share = new FloatLayer(device, halfWidth, halfHeight, Format.R16G16_Float);
                Tiles = new FloatLayer(device, (halfWidth + TileSize - 1) / TileSize, (halfHeight + TileSize - 1) / TileSize, Format.R16G16_Float);
                Reach = new FloatLayer(device, Tiles.Width, Tiles.Height, Format.R16_Float);
            }

            public ID3D11Device Device { get; }

            public int Width { get; }

            public int Height { get; }

            public FloatLayer Focused { get; }

            public FloatLayer Color { get; }

            public FloatLayer Info { get; }

            public FloatLayer Soft { get; }

            public FloatLayer Front { get; }

            public FloatLayer Share { get; }

            public FloatLayer Tiles { get; }

            public FloatLayer Reach { get; }

            public void Dispose()
            {
                Reach.Dispose();
                Tiles.Dispose();
                Share.Dispose();
                Front.Dispose();
                Soft.Dispose();
                Info.Dispose();
                Color.Dispose();
                Focused.Dispose();
            }
        }

        private sealed class Shaders : IDisposable
        {
            public Shaders(ID3D11Device device)
            {
                var assembly = typeof(FocusBlur).Assembly;

                Vertex = device.CreateVertexShader(ShaderLibrary.Load(assembly, "ScreenVertex"));
                Prepare = device.CreatePixelShader(ShaderLibrary.Load(assembly, "FocusPrepare"));
                Tiles = device.CreatePixelShader(ShaderLibrary.Load(assembly, "FocusTiles"));
                Dilate = device.CreatePixelShader(ShaderLibrary.Load(assembly, "FocusDilate"));
                Gather = device.CreatePixelShader(ShaderLibrary.Load(assembly, "FocusGather"));
                Combine = device.CreatePixelShader(ShaderLibrary.Load(assembly, "FocusCombine"));
                Constants = D3D11Buffers.CreateConstantBuffer<FocusConstants>(device);
            }

            public ID3D11VertexShader Vertex { get; }

            public ID3D11PixelShader Prepare { get; }

            public ID3D11PixelShader Tiles { get; }

            public ID3D11PixelShader Dilate { get; }

            public ID3D11PixelShader Gather { get; }

            public ID3D11PixelShader Combine { get; }

            public ID3D11Buffer Constants { get; }

            public void Dispose()
            {
                Constants.Dispose();
                Combine.Dispose();
                Gather.Dispose();
                Dilate.Dispose();
                Tiles.Dispose();
                Prepare.Dispose();
                Vertex.Dispose();
            }
        }
    }
}

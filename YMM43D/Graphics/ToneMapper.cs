using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.Mathematics;
using YMM43D.Commons;

namespace YMM43D.Graphics
{
    public sealed class ToneMapper : IDisposable
    {
        private const string Shader = "Tone.hlsl";
        private const int MaxLevels = 8;
        private const int LeastMip = 2;

        private static readonly DeviceResourceCache<Shaders> shared = new(device => new Shaders(device));

        private readonly List<FloatLayer> mips = [];

        private FloatLayer? scene;

        public ID3D11RenderTargetView? Target => scene?.Target;

        public ID3D11ShaderResourceView? Scene => scene?.View;

        public bool Prepare(ID3D11Device device, int width, int height)
        {
            if (width <= 0 || height <= 0)
                return false;

            if (scene is { } held && held.Device == device && held.Width == width && held.Height == height)
                return true;

            Release();

            scene = new FloatLayer(device, width, height);

            for (var level = 1; level <= MaxLevels; level++)
            {
                var wide = (width + (1 << level) - 1) >> level;
                var tall = (height + (1 << level) - 1) >> level;

                if (wide < LeastMip || tall < LeastMip)
                    break;

                mips.Add(new FloatLayer(device, wide, tall));
            }

            return true;
        }

        public void Finish(ID3D11DeviceContext context, ID3D11RenderTargetView output, int usedWidth, int usedHeight, in SceneTone tone, float glowReach, ID3D11ShaderResourceView? focused = null, bool over = false)
        {
            if (scene is not { } source || !shared.TryGet(source.Device, out var shaders))
                return;

            var states = RenderStates.For(source.Device);
            var sourceView = focused ?? source.View;
            var levels = Levels(tone, glowReach, usedWidth, usedHeight);
            var look = new Vector4(tone.Exposure, tone.Compress, levels > 0 ? tone.Bloom : 0f, levels);

            context.IASetInputLayout(null);
            context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            context.VSSetShader(shaders.Vertex);
            context.RSSetState(null);
            context.OMSetDepthStencilState(null);
            context.PSSetSampler(0, states.LinearSampler);
            context.PSSetConstantBuffer(0, shaders.Constants);

            if (levels > 0)
            {
                Pass(context, shaders, shaders.Pick, null, mips[0], Used(mips[0], usedWidth, usedHeight, 1), sourceView, Area(source, usedWidth, usedHeight), look);

                for (var i = 1; i < levels; i++)
                    Pass(context, shaders, shaders.Shrink, null, mips[i], Used(mips[i], usedWidth, usedHeight, i + 1), mips[i - 1].View, Area(mips[i - 1], Used(mips[i - 1], usedWidth, usedHeight, i)), look);

                for (var i = levels - 1; i > 0; i--)
                    Pass(context, shaders, shaders.Spread, states.GetBlend(BlendMode.Accumulate), mips[i - 1], Used(mips[i - 1], usedWidth, usedHeight, i), mips[i].View, Area(mips[i], Used(mips[i], usedWidth, usedHeight, i + 1)), look);
            }

            context.PSSetShaderResources(0, [null!, null!]);
            context.OMSetRenderTargets(output, null);
            context.OMSetBlendState(over ? shaders.Over : null);
            context.RSSetViewport(new Viewport(0, 0, usedWidth, usedHeight));

            var glow = levels > 0 ? mips[0] : source;

            Write(context, shaders, Area(source, usedWidth, usedHeight), Area(glow, levels > 0 ? Used(glow, usedWidth, usedHeight, 1) : (usedWidth, usedHeight)), look);

            context.PSSetShader(shaders.Finish);
            context.PSSetShaderResources(0, [sourceView, glow.View]);
            context.Draw(3, 0);
            context.PSSetShaderResources(0, [null!, null!]);
        }

        public void Dispose() => Release();

        private int Levels(in SceneTone tone, float glowReach, int usedWidth, int usedHeight)
        {
            if (tone.Bloom <= 0f || mips.Count == 0)
                return 0;

            var wanted = Math.Clamp((int)MathF.Round(MathF.Log2(MathF.Max(glowReach, 2f))) - 1, 1, mips.Count);

            while (wanted > 1 && Used(mips[wanted - 1], usedWidth, usedHeight, wanted) is var (wide, tall) && (wide < LeastMip || tall < LeastMip))
                wanted--;

            return wanted;
        }

        private static (int Width, int Height) Used(FloatLayer layer, int usedWidth, int usedHeight, int level)
            => (Math.Min(layer.Width, Math.Max(1, (usedWidth + (1 << level) - 1) >> level)), Math.Min(layer.Height, Math.Max(1, (usedHeight + (1 << level) - 1) >> level)));

        private static Vector4 Area(FloatLayer layer, int usedWidth, int usedHeight) => Area(layer, (usedWidth, usedHeight));

        private static Vector4 Area(FloatLayer layer, (int Width, int Height) used)
            => new(1f / layer.Width, 1f / layer.Height, used.Width / (float)layer.Width, used.Height / (float)layer.Height);

        private static void Pass(
            ID3D11DeviceContext context,
            Shaders shaders,
            ID3D11PixelShader pixel,
            ID3D11BlendState? blend,
            FloatLayer target,
            (int Width, int Height) targetUsed,
            ID3D11ShaderResourceView source,
            Vector4 sourceArea,
            Vector4 look)
        {
            context.PSSetShaderResources(0, [null!, null!]);
            context.OMSetRenderTargets(target.Target, null);
            context.OMSetBlendState(blend);
            context.RSSetViewport(new Viewport(0, 0, targetUsed.Width, targetUsed.Height));

            Write(context, shaders, sourceArea, Vector4.Zero, look);

            context.PSSetShader(pixel);
            context.PSSetShaderResource(0, source);
            context.Draw(3, 0);
        }

        private static void Write(ID3D11DeviceContext context, Shaders shaders, Vector4 source, Vector4 second, Vector4 look)
        {
            var constants = new ToneConstants { Source = source, Second = second, Look = look };

            context.UpdateSubresource(in constants, shaders.Constants);
        }

        private void Release()
        {
            foreach (var mip in mips)
                mip.Dispose();

            mips.Clear();
            scene?.Dispose();
            scene = null;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ToneConstants
        {
            public Vector4 Source;
            public Vector4 Second;
            public Vector4 Look;
        }

        private sealed class Shaders : IDisposable
        {
            public Shaders(ID3D11Device device)
            {
                var assembly = typeof(ToneMapper).Assembly;

                Vertex = device.CreateVertexShader(ShaderLibrary.Compile(assembly, Shader, "VSMain", "vs_5_0"));
                Pick = device.CreatePixelShader(ShaderLibrary.Compile(assembly, Shader, "PSPick", "ps_5_0"));
                Shrink = device.CreatePixelShader(ShaderLibrary.Compile(assembly, Shader, "PSShrink", "ps_5_0"));
                Spread = device.CreatePixelShader(ShaderLibrary.Compile(assembly, Shader, "PSSpread", "ps_5_0"));
                Finish = device.CreatePixelShader(ShaderLibrary.Compile(assembly, Shader, "PSFinish", "ps_5_0"));
                Constants = D3D11Buffers.CreateConstantBuffer<ToneConstants>(device);

                var blend = new BlendDescription();

                blend.RenderTarget[0] = new RenderTargetBlendDescription
                {
                    IsBlendEnabled = true,
                    SourceBlend = Blend.One,
                    DestinationBlend = Blend.InverseSourceAlpha,
                    BlendOperation = BlendOperation.Add,
                    SourceBlendAlpha = Blend.One,
                    DestinationBlendAlpha = Blend.InverseSourceAlpha,
                    BlendOperationAlpha = BlendOperation.Add,
                    RenderTargetWriteMask = ColorWriteEnable.All,
                };

                Over = device.CreateBlendState(blend);
            }

            public ID3D11BlendState Over { get; }

            public ID3D11VertexShader Vertex { get; }

            public ID3D11PixelShader Pick { get; }

            public ID3D11PixelShader Shrink { get; }

            public ID3D11PixelShader Spread { get; }

            public ID3D11PixelShader Finish { get; }

            public ID3D11Buffer Constants { get; }

            public void Dispose()
            {
                Over.Dispose();
                Constants.Dispose();
                Finish.Dispose();
                Spread.Dispose();
                Shrink.Dispose();
                Pick.Dispose();
                Vertex.Dispose();
            }
        }
    }
}

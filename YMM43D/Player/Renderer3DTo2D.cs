using System.Numerics;
using SharpGen.Runtime;
using Vortice;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
using YMM43D.Commons;
using YMM43D.Graphics;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Player
{
    public sealed class Renderer3DTo2D : IDisposable
    {
        private const int CommandListRetention = 3;

        private readonly RenderSurface3D[] surfaces = [new(), new()];
        private readonly PrivateD2DContext privateContext = new();
        private readonly ID2D1CommandList?[] commandLists = new ID2D1CommandList?[CommandListRetention];
        private readonly ID3D11RenderTargetView?[] previousTargets = new ID3D11RenderTargetView?[1];

        private int commandListIndex;
        private int surfaceIndex;
        private Viewport[] previousViewports = new Viewport[8];
        private Shot? last;

        public ID2D1Image RenderEmpty(IGraphicsDevicesAndContext ymmDevices) => BuildEmpty(ymmDevices, Vector2.Zero);

        public ID2D1Image Render(
            IGraphicsDevicesAndContext ymmDevices,
            RenderArea area,
            Matrix4x4 view,
            Matrix4x4 projection,
            SceneLighting? lighting,
            IReadOnlyList<SceneDepthCollector.Occluder> shadowCasters,
            Color4 background,
            Action<Render3DContext> draw,
            float glowReach = 0f,
            CameraLens lens = default,
            bool blursItself = false,
            bool isAtmosphere = false)
        {
            if (area.Width <= 0 || area.Height <= 0)
                return BuildEmpty(ymmDevices, area.Origin);

            using var lease = GraphicsDevicePool.Acquire();
            var context = lease.Context;

            lock (D2DGate.Sync)
            lock (lease.Device)
            {
                last = null;

                if (GraphicsDevicePool.IsDeviceLost(out _))
                    return BuildEmpty(ymmDevices, area.Origin);

                var d2dContext = privateContext.For(ymmDevices);
                var surface = surfaces[surfaceIndex];

                surfaceIndex = (surfaceIndex + 1) % surfaces.Length;
                surface.Resize(ymmDevices, d2dContext, area.Width, area.Height, (CommandListRetention + surfaces.Length - 1) / surfaces.Length - 1);

                if (surface.RenderTargetView is null)
                    return BuildEmpty(ymmDevices, area.Origin);

                if (!surface.BeginWrite())
                    return BuildEmpty(ymmDevices, area.Origin);

                var shot = new Shot(surface, area, view, projection, background, glowReach, lens, blursItself, isAtmosphere);
                bool isPainted;

                try
                {
                    isPainted = Paint(shot, surface.RenderTargetView, lease.Device, context, ymmDevices, lighting, shadowCasters, draw);
                }
                finally
                {
                    surface.EndWrite();
                }

                if (!isPainted || surface.Bitmap is not { } bitmap)
                    return BuildEmpty(ymmDevices, area.Origin);

                last = shot;

                return BuildPacked(ymmDevices, bitmap, area);
            }
        }

        internal void Repaint(IGraphicsDevicesAndContext ymmDevices, SceneLighting lighting, IReadOnlyList<SceneDepthCollector.Occluder> shadowCasters, Action<Render3DContext> draw)
        {
            using var lease = GraphicsDevicePool.Acquire();

            lock (D2DGate.Sync)
            lock (lease.Device)
            {
                if (last is not { } shot || GraphicsDevicePool.IsDeviceLost(out _))
                    return;

                using var painted = lease.Device.CreateTexture2D(new Texture2DDescription
                {
                    Width = shot.Surface.Size.Width,
                    Height = shot.Surface.Size.Height,
                    MipLevels = 1,
                    ArraySize = 1,
                    Format = Format.B8G8R8A8_UNorm,
                    SampleDescription = new SampleDescription(1, 0),
                    Usage = ResourceUsage.Default,
                    BindFlags = BindFlags.RenderTarget,
                });

                using var target = lease.Device.CreateRenderTargetView(painted);

                if (Paint(shot, target, lease.Device, lease.Context, ymmDevices, lighting, shadowCasters, draw))
                    shot.Surface.Overwrite(ymmDevices, lease.Context, painted);
            }
        }

        public void Dispose()
        {
            lock (D2DGate.Sync)
                last = null;

            foreach (var surface in surfaces)
                surface.Dispose();

            lock (D2DGate.Sync)
            {
                for (var i = 0; i < commandLists.Length; i++)
                {
                    commandLists[i]?.Dispose();
                    commandLists[i] = null;
                }
            }

            privateContext.Dispose();
        }

        private bool Paint(
            Shot shot,
            ID3D11RenderTargetView output,
            ID3D11Device device,
            ID3D11DeviceContext context,
            IGraphicsDevicesAndContext ymmDevices,
            SceneLighting? lighting,
            IReadOnlyList<SceneDepthCollector.Occluder> shadowCasters,
            Action<Render3DContext> draw)
        {
            var (surface, area, view, projection, background, glowReach, lens, blursItself, isAtmosphere) = shot;
            var (width, height, _, density) = area;

            context.OMGetRenderTargets(1, previousTargets!, out var previousDepth);
            var previousTarget = previousTargets[0];
            previousTargets[0] = null;

            var viewportCount = context.RSGetViewports();

            if (viewportCount > previousViewports.Length)
                previousViewports = new Viewport[viewportCount];

            if (viewportCount > 0)
                context.RSGetViewports(previousViewports.AsSpan(0, viewportCount));

            var canvases = RenderCanvasPool.For(device);
            var canvas = canvases.Take(surface.Size.Width, surface.Size.Height);

            try
            {
                var lit = SceneShadows.Build(device, context, lighting ?? SceneLighting.Default, shadowCasters, this, view, ymmDevices);
                var tone = lit.Tone;
                var focuses = lens.Blurs && !blursItself;
                var bright = !tone.IsNeutral || focuses;
                var target = bright ? canvas.ToneMapper.Target! : output;
                var depth = (bright ? canvas.Depth : surface.Depth)!;
                var shade = isAtmosphere ? null : Occlude(device, context, canvas, view, projection, lit, shadowCasters, ymmDevices, width, height);

                context.OMSetRenderTargets(target, depth.Target);
                context.ClearRenderTargetView(target, background);
                context.ClearDepthStencilView(depth.Target, DepthStencilClearFlags.Depth, 1f, 0);
                context.RSSetViewport(new Viewport(0, 0, width, height));

                if (shade is not null)
                {
                    context.PSSetShaderResource(ShaderSlots.Occlusion, shade);
                    context.PSSetSampler(ShaderSlots.OcclusionSampler, RenderStates.For(device).LinearSampler);
                }

                draw(new Render3DContext(device, context, view, projection, lit)
                {
                    Scene = shadowCasters,
                    SourceDevices = ymmDevices,
                    IsOutput = true,
                    SceneDepth = depth.View,
                    IsFocusing = focuses,
                    FarBlur = blursItself && lens.Blurs ? lens.Blur * density : 0f,
                    Occlusion = shade is null ? 0f : lit.Occlusion.Strength,
                }.BindLights());

                if (shade is not null)
                    context.PSSetShaderResource(ShaderSlots.Occlusion, null!);

                if (bright)
                {
                    var focused = focuses ? canvas.FocusBlur.Apply(context, canvas.ToneMapper.Scene!, depth.View, width, height, projection, lens, density) : null;

                    canvas.ToneMapper.Finish(context, output, width, height, tone, glowReach * density, focused);
                }

                context.Flush();

                return true;
            }
            catch (SharpGenException) when (GraphicsDevicePool.IsDeviceLost(out _))
            {
                return false;
            }
            finally
            {
                canvases.Return(canvas);
                context.OMSetRenderTargets(previousTarget!, previousDepth);
                previousTarget?.Dispose();
                previousDepth?.Dispose();

                if (viewportCount > 0)
                    context.RSSetViewports(previousViewports.AsSpan(0, viewportCount));
            }
        }

        private ID3D11ShaderResourceView? Occlude(
            ID3D11Device device,
            ID3D11DeviceContext context,
            RenderCanvas canvas,
            in Matrix4x4 view,
            in Matrix4x4 projection,
            SceneLighting lit,
            IReadOnlyList<SceneDepthCollector.Occluder> casters,
            IGraphicsDevicesAndContext ymmDevices,
            int width,
            int height)
        {
            if (!lit.Occlusion.IsOn || casters.Count == 0 || canvas.AmbientOcclusion is not { Depth: { } depth } ambientOcclusion)
                return null;

            context.OMSetRenderTargets([], depth);
            context.ClearDepthStencilView(depth, DepthStencilClearFlags.Depth, 1f, 0);
            context.RSSetViewport(new Viewport(0, 0, width, height));

            var render = new Render3DContext(device, context, view, projection, lit)
            {
                Scene = casters,
                SourceDevices = ymmDevices,
                IsOutput = true,
            };

            SceneDepthCollector.DrawDepths(render.BindLights(), casters);

            return ambientOcclusion.Gather(context, width, height, projection, lit.Occlusion);
        }

        private ID2D1CommandList BuildEmpty(IGraphicsDevicesAndContext ymmDevices, Vector2 offset)
        {
            lock (D2DGate.Sync)
            {
                var deviceContext = OpenList(ymmDevices, out var commandList);

                using var clear = deviceContext.CreateSolidColorBrush(new Color4(0f, 0f, 0f, 0f));

                deviceContext.FillRectangle(new RawRectF(offset.X, offset.Y, offset.X + 1f, offset.Y + 1f), clear);

                return CloseList(deviceContext, commandList);
            }
        }

        private ID2D1CommandList BuildPacked(IGraphicsDevicesAndContext ymmDevices, ID2D1Bitmap1 bitmap, in RenderArea area)
        {
            lock (D2DGate.Sync)
            {
                var deviceContext = OpenList(ymmDevices, out var commandList);
                var far = area.Origin + area.Span;
                var destination = new RawRectF(area.Origin.X, area.Origin.Y, far.X, far.Y);

                deviceContext.DrawBitmap(bitmap, destination, 1f, InterpolationMode.Linear, new RawRectF(0, 0, area.Width, area.Height), null);

                return CloseList(deviceContext, commandList);
            }
        }

        private ID2D1DeviceContext6 OpenList(IGraphicsDevicesAndContext ymmDevices, out ID2D1CommandList commandList)
        {
            var deviceContext = privateContext.For(ymmDevices);

            commandListIndex = (commandListIndex + 1) % commandLists.Length;
            commandLists[commandListIndex]?.Dispose();

            commandList = commandLists[commandListIndex] = deviceContext.CreateCommandList();

            deviceContext.Target = commandList;
            deviceContext.BeginDraw();
            deviceContext.Clear(null);

            return deviceContext;
        }

        private static ID2D1CommandList CloseList(ID2D1DeviceContext deviceContext, ID2D1CommandList commandList)
        {
            deviceContext.EndDraw();
            deviceContext.Target = null;

            commandList.Close();

            return commandList;
        }

        private sealed record Shot(
            RenderSurface3D Surface,
            RenderArea Area,
            Matrix4x4 View,
            Matrix4x4 Projection,
            Color4 Background,
            float GlowReach,
            CameraLens Lens,
            bool BlursItself,
            bool IsAtmosphere);
    }
}

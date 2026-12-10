using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using YMM43D.Commons;
using YMM43D.Graphics;
using YMM43D.Graphics.Materials;
using YMM43D.Graphics.Meshes;
using YMM43D.Plugin;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Project.Sky
{
    internal sealed class SkyboxSource(IGraphicsDevicesAndContext devices, SkyboxParameter parameter) : Shape3DSourceBase(devices), I3DBackdrop, I3DAtmosphere
    {
        private const string Shader = "Sky.hlsl";

        private readonly DeviceResourceCache<Resources> resources = new(device => new Resources(device));

        public override void Draw(in Render3DContext render, DrawContext3D item)
        {
            if (item.DepthOnly || render.IsShadowPass || !parameter.IsShown)
                return;

            var time = item.Time;

            if (parameter.GetSky(time) is not { HasImage: true } sky || !resources.TryGet(render.Device, out var shared))
                return;

            var (view, levels) = SceneImages.Get(render.Device, render.Context, sky.Path);

            if (view is null || !Matrix4x4.Invert(render.ViewProjection, out var unproject))
                return;
            var constants = new SkyConstants
            {
                Unproject = Matrix4x4.Transpose(unproject),
                Look = new Vector4(
                    sky.Strength,
                    parameter.Blur.GetFloat(time) / 100f * MathF.Max(levels - 1f, 0f),
                    sky.Turn,
                    item.Opacity),
                Spread = new Vector4(render.FarBlur * 2f, 0f, 0f, 0f),
            };

            var settings = new DrawSettings
            {
                Culling = FaceCulling.None,
                SkipDepthWrite = true,
                Texture = view,
                Sampler = RenderStates.For(render.Device).LinearWrapSampler,
            };

            shared.Pipeline.Draw(render.Context, render.CreateConstants(Matrix4x4.Identity, item.Opacity, unlit: true), constants, settings);
        }

        public bool IsShown => parameter.IsShown;

        protected override WorldBounds GetWorldBounds(in FrameContext itemTime) => parameter.IsShown ? WorldBounds.FromCube(1f) : WorldBounds.Empty;

        public override void Dispose()
        {
            resources.Dispose();
            base.Dispose();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SkyConstants
        {
            public Matrix4x4 Unproject;
            public Vector4 Look;
            public Vector4 Spread;
        }

        private sealed class Resources(ID3D11Device device) : IDisposable
        {
            public RenderPipeline<TransformConstants> Pipeline { get; } = new(device, new PlaneMesh(device), new ShaderMaterial(device, typeof(SkyboxSource).Assembly, Shader));

            public void Dispose() => Pipeline.Dispose();
        }
    }
}

using System.Numerics;
using Vortice.Mathematics;
using YMM43D.Graphics;
using YMM43D.Graphics.Meshes;
using YMM43D.Graphics.Models;
using YMM43D.Plugin;
using YMM43D.Commons;
using YukkuriMovieMaker.Commons;

namespace Extrusion3D
{
    internal sealed class Extrusion3DProcessor(Extrusion3DEffect effect, IGraphicsDevicesAndContext devices) : VideoEffect3DProcessorBase(effect, devices), I3DGeometrySource
    {
        private static readonly Color4 Plain = new(1f, 1f, 1f, 1f);

        private readonly Extrusion3DEffect effect = effect;

        private Built? built;
        private readonly DeviceResourceCache<RenderPipeline<TransformConstants>> pipelines = new(device => new RenderPipeline<TransformConstants>(device, BoxMesh.CreateExtrusionBox(device), new ExtrusionMaterial(device)));

        protected override bool KeepsGroupMemberSolid => true;

        public override void Draw(in Render3DContext render, DrawContext3D item)
        {
            if (TryDrawGroupMemberSolid(render, item))
                return;

            var texture = item.Texture ?? GetTexture(render.Device);

            if (texture is null)
                return;

            var time = item.Time;
            var thickness = GetThickness(time);

            if (thickness <= 0)
                return;

            if (!pipelines.TryGet(render.Device, out var pipeline))
                return;

            var world = Matrix4x4.CreateScale(1f, 1f, thickness) * item.World;

            Matrix4x4.Invert(world, out var inverseWorld);

            var scene = render.CreateConstants(world, item, effect.IsUnlit, effect.GetGloss(time));
            var constants = new ExtrusionConstants { SideColor = effect.SideColor.ToVector4(), CameraLocalPos = Vector3.Transform(render.GetCameraPosition(), inverseWorld), ExtrusionType = (int)effect.ExtrusionType };
            var settings = item.ToDrawSettings(FaceCulling.Front, texture) with { Blend = BlendMode.Normal };

            pipeline.Draw(render.Context, scene, constants, settings);
        }

        private float GetThickness(in FrameContext time) => WorldScale.ToWorld(effect.Thickness.GetFloat(time));

        public bool TryGetGeometry(in FrameContext itemTime, out SurfaceGeometry geometry, out IReadOnlyList<Color4> colors, out Matrix4x4 local)
        {
            local = Matrix4x4.Identity;

            var depth = GetThickness(itemTime);
            var paintsSides = effect.ExtrusionType == ExtrusionType.Image;
            var side = effect.SideColor.ToColor4();

            if (built is not { } known || known.Version != InputVersion || known.Depth != depth || known.PaintsSides != paintsSides || known.Side != side)
            {
                if (depth <= 0f || ReadInput() is not { } image)
                {
                    geometry = new SurfaceGeometry([], [], [], 0);
                    colors = [];
                    return false;
                }

                var shape = built is { } last && last.Depth == depth && last.PaintsSides == paintsSides && last.Image.Width == image.Width && last.Image.Pixels.AsSpan().SequenceEqual(image.Pixels)
                    ? last.Geometry
                    : ExtrusionShape.Build(image, depth, paintsSides);

                built = known = new Built(InputVersion, image, depth, paintsSides, side, shape, [Plain, paintsSides ? Plain : side]);
            }

            geometry = known.Geometry;
            colors = known.Colors;

            return geometry.Faces.Length > 0;
        }

        private sealed record Built(int Version, ModelImage Image, float Depth, bool PaintsSides, Color4 Side, SurfaceGeometry Geometry, Color4[] Colors);

        protected override WorldBounds GetLocalBounds(in FrameContext itemTime)
        {
            var thickness = GetThickness(itemTime);

            return thickness <= 0 ? WorldBounds.Empty : new WorldBounds(new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, thickness));
        }

        public override void Dispose()
        {
            pipelines.Dispose();
            base.Dispose();
        }
    }
}

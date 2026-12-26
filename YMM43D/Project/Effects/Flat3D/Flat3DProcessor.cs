using System.Numerics;
using Vortice.Direct3D11;
using Vortice.Mathematics;
using YMM43D.Graphics;
using YMM43D.Graphics.Materials;
using YMM43D.Graphics.Meshes;
using YMM43D.Plugin;
using YMM43D.Commons;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Project.Effects.Flat3D
{
    internal sealed class Flat3DProcessor(Flat3DEffect effect, IGraphicsDevicesAndContext devices) : VideoEffect3DProcessorBase(effect, devices), I3DFlatSource, I3DGeometrySource
    {
        private static readonly Vector3[] Corners =
        [
            new(-0.5f, -0.5f, 0f),
            new(0.5f, -0.5f, 0f),
            new(-0.5f, 0.5f, 0f),
            new(0.5f, 0.5f, 0f),
        ];

        private readonly DeviceResourceCache<RenderPipeline<TransformConstants>> pipelines
            = new(device => new RenderPipeline<TransformConstants>(device, new PlaneMesh(device), new TextureMaterial(device)));

        public override bool ScalesToInputSize => false;

        protected override bool KeepsGroupMemberSolid => true;

        protected override bool UsesGroupMemberBounds => false;

        protected override bool ParentsGroupMembers => true;

        protected override bool PlacesGroupMember => IsChainedEffect;

        protected override Matrix4x4 GetGroupParentMatrix(in FrameContext time) => GetRotation(time);

        protected internal override Vector3 GetPivot(in FrameContext time) => GroupMemberSolid is null ? GetLocalMatrix(time).Translation : base.GetPivot(time);

        public override void Draw(in Render3DContext render, DrawContext3D item)
        {
            if (TryDrawGroupMemberSolid(render, item with { World = GetMemberMatrix(item.Time) * item.World }))
                return;

            var texture = item.Texture ?? GetTexture(render.Device);
            if (texture is null || !pipelines.TryGet(render.Device, out var pipeline))
                return;

            var time = item.Time;

            var world = GetLocalMatrix(time) * item.World;

            var constants = render.CreateConstants(world, item.Opacity, effect.IsUnlit, item.AlphaCutoff, effect.GetGloss(time));

            var settings = item.ToDrawSettings(FaceCulling.None, texture) with { SkipDepthWrite = !effect.WritesDepth && !render.IsFocusing };

            pipeline.Draw(render.Context, constants, settings);
        }

        public bool TryGetGeometry(in FrameContext itemTime, out SurfaceGeometry geometry, out IReadOnlyList<Color4> colors, out Matrix4x4 local)
        {
            if (GroupMemberSolid is I3DGeometrySource source && source.TryGetGeometry(itemTime, out geometry, out colors, out local))
            {
                local *= GetMemberMatrix(itemTime);
                return true;
            }

            geometry = new SurfaceGeometry([], [], [], 0);
            colors = [];
            local = Matrix4x4.Identity;

            return false;
        }

        public bool TryGetFlat(in FrameContext itemTime, ID3D11Device device, out Matrix4x4 local, out ID3D11ShaderResourceView? texture)
        {
            var placed = GetFlatLocal(itemTime);

            local = placed ?? Matrix4x4.Identity;
            texture = placed is null ? null : GetTexture(device);

            return texture is not null;
        }

        public Matrix4x4? GetFlatLocal(in FrameContext itemTime) => GroupMemberSolid switch
        {
            null => GetLocalMatrix(itemTime),
            I3DFlatSource flat => flat.GetFlatLocal(itemTime) * GetMemberMatrix(itemTime),
            _ => null,
        };

        private Matrix4x4 GetMemberMatrix(in FrameContext time)
        {
            if (!IsChainedEffect || GroupMemberProcessor is not { } member)
                return Matrix4x4.Identity;

            var pivot = GetPivot(time);

            return GetSolidMatrix(member) * Matrix4x4.CreateTranslation(-pivot) * GetRotation(time) * Matrix4x4.CreateTranslation(pivot);
        }

        private Matrix4x4 GetRotation(in FrameContext time)
            => Rotation3D.ForObject(-effect.RotationX.GetFloat(time), -effect.RotationY.GetFloat(time), -effect.RotationZ.GetFloat(time));

        private Matrix4x4 GetLocalMatrix(in FrameContext time)
        {
            var rotation = IsGroupEffect ? Matrix4x4.Identity : GetRotation(time);

            if (!TryGetSize(out var size, out var offset))
                return rotation;

            return WorldScale.CreateSizeMatrix(size, offset + size / 2f, rotation);
        }

        protected override WorldBounds GetLocalBounds(in FrameContext itemTime)
            => GroupMemberSolid is I3DBounds bounded
                ? bounded.GetLocalBounds(itemTime).Transform(GetMemberMatrix(itemTime))
                : WorldBounds.FromPoints(Corners, GetLocalMatrix(itemTime));

        public override void Dispose()
        {
            pipelines.Dispose();
            base.Dispose();
        }
    }
}

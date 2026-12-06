using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Direct2D1.Effects;
using Vortice.Direct3D11;
using Vortice.Mathematics;
using YMM43D.Commons;
using YMM43D.Graphics;
using YMM43D.Graphics.Materials;
using YMM43D.Graphics.Meshes;
using YMM43D.Player;
using YMM43D.Plugin;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Plugin.Effects;
using BlendMode = YMM43D.Graphics.BlendMode;

namespace Afterimage3D
{
    internal sealed class Afterimage3DProcessor(Afterimage3DEffect effect, IGraphicsDevicesAndContext devices) : VideoEffect3DProcessorBase(effect, devices), I3DFlatSource, I3DGeometrySource
    {
        private static readonly WorldBounds UnitPlane = new(new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f));

        private readonly Afterimage3DEffect effect = effect;
        private readonly Output3DRenderer ghostRenderer = new();
        private readonly List<(IVideoEffect Effect, IVideoEffectProcessor Processor)> chain = [];
        private readonly DeviceResourceCache<RenderPipeline<TransformConstants>> pipelines
            = new(device => new RenderPipeline<TransformConstants>(device, new PlaneMesh(device), new TextureMaterial(device)));

        private Composite? composite;

        protected override bool KeepsGroupMemberSolid => true;

        protected override bool UsesGroupMemberBounds => false;

        protected override bool AcceptsOwnSolid(I3DProvider solid, in FrameContext itemTime) => true;

        public bool TryGetGeometry(in FrameContext itemTime, out SurfaceGeometry geometry, out IReadOnlyList<Color4> colors, out Matrix4x4 local)
        {
            if (GroupMemberSolid is I3DGeometrySource source)
                return source.TryGetGeometry(itemTime, out geometry, out colors, out local);

            geometry = new SurfaceGeometry([], [], [], 0);
            colors = [];
            local = Matrix4x4.Identity;

            return false;
        }

        public bool TryGetFlat(in FrameContext itemTime, ID3D11Device device, out Matrix4x4 local, out ID3D11ShaderResourceView? texture)
        {
            if (GroupMemberSolid is I3DFlatSource flat)
                return flat.TryGetFlat(itemTime, device, out local, out texture);

            local = Matrix4x4.Identity;
            texture = GroupMemberSolid is null ? base.GetTexture(device) : null;

            return texture is not null;
        }

        public Matrix4x4 GetFlatLocal(in FrameContext itemTime)
            => GroupMemberSolid is I3DFlatSource flat ? flat.GetFlatLocal(itemTime) : Matrix4x4.Identity;

        public override ID3D11ShaderResourceView? GetTexture(ID3D11Device device)
            => GroupMemberSolid is I3DTextureProvider member and (I3DFlatSource or I3DGeometrySource) ? member.GetTexture(device) : base.GetTexture(device);

        public override bool HasTexture(ID3D11Device device)
            => GroupMemberSolid is I3DTextureProvider member and (I3DFlatSource or I3DGeometrySource) ? member.HasTexture(device) : base.HasTexture(device);

        public override void Draw(in Render3DContext render, DrawContext3D item)
        {
            var shows = effect.Position is not AfterimagePosition.AfterimageOnly;

            if (item.DepthOnly)
            {
                if (shows)
                    DrawOne(render, item);

                return;
            }

            if (shows && effect.Position is AfterimagePosition.Front)
                DrawOne(render, item);

            DrawGhosts(render, item);

            if (shows && effect.Position is AfterimagePosition.Back)
                DrawOne(render, item);
        }

        protected override void DrawOutput(in Render3DContext render, DrawContext3D item)
        {
            if (effect.Position is not AfterimagePosition.AfterimageOnly)
                DrawOne(render, item);
        }

        protected override ID2D1Image Compose(ID2D1Image rendered, EffectDescription effectDescription, Func<Output3DRenderer, Draw3DCallback, ID2D1Image> renderAgain)
        {
            var ghosts = renderAgain(ghostRenderer, DrawGhosts);

            foreach (var (child, processor) in Chain())
            {
                if (!child.IsEnabled || child is VideoEffect3DBase)
                    continue;

                processor.SetInput(ghosts);
                processor.Update(effectDescription);
                ghosts = processor.Output;
            }

            if (effect.Position is AfterimagePosition.AfterimageOnly)
                return ghosts;

            composite ??= new Composite(Devices.DeviceContext);
            composite.Mode = effect.IsAdditive ? CompositeMode.Plus : CompositeMode.SourceOver;

            var (below, above) = effect.Position is AfterimagePosition.Back ? (ghosts, rendered) : (rendered, ghosts);

            composite.SetInput(0, below, true);
            composite.SetInput(1, above, true);

            return composite.Output;
        }

        protected override WorldBounds GetLocalBounds(in FrameContext itemTime)
        {
            var own = GroupMemberSolid is I3DBounds bounded ? bounded.GetLocalBounds(itemTime) : UnitPlane;
            var all = own;

            foreach (var ghost in Ghosts())
            {
                var moved = own.Transform(ghost.Shift);

                all = new WorldBounds(Vector3.Min(all.Min, moved.Min), Vector3.Max(all.Max, moved.Max));
            }

            return all;
        }

        private void DrawGhosts(in Render3DContext render, DrawContext3D item)
        {
            foreach (var ghost in Ghosts())
            {
                var world = ghost.Shift * item.World;

                DrawOne(render, new DrawContext3D
                {
                    World = world,
                    Opacity = 1f,
                    IsAlwaysOnTop = item.IsAlwaysOnTop,
                    DepthOnly = true,
                    Time = ghost.Time,
                    Texture = item.Texture,
                });

                DrawOne(render, new DrawContext3D
                {
                    World = world,
                    Opacity = item.Opacity * ghost.Opacity,
                    Blend = effect.IsAdditive ? BlendMode.Add : item.Blend,
                    IsAlwaysOnTop = item.IsAlwaysOnTop,
                    Time = ghost.Time,
                    Texture = item.Texture,
                });
            }
        }

        private void DrawOne(in Render3DContext render, DrawContext3D item)
        {
            if (TryDrawGroupMemberSolid(render, item))
                return;

            if ((item.Texture ?? GetTexture(render.Device)) is not { } texture || !pipelines.TryGet(render.Device, out var pipeline))
                return;

            var constants = render.CreateConstants(item.World, item.Opacity, true, item.AlphaCutoff, SurfaceGloss.None);

            pipeline.Draw(render.Context, constants, item.ToDrawSettings(FaceCulling.None, texture));
        }

        private List<Ghost> Ghosts()
        {
            var ghosts = new List<Ghost>();

            if (EffectDescription is not { } description
                || SceneDepthCollector.FindOwner(description) is not { } owner
                || !Matrix4x4.Invert(ItemPlacement.GetWorldMatrix(owner, FrameContext.FromItem(description)), out var back))
            {
                return ghosts;
            }

            var now = FrameContext.FromItem(description);
            var local = TryGetLocalMatrix(out var found) ? found : Matrix4x4.Identity;

            if (!Matrix4x4.Invert(local, out var unlocal))
                return ghosts;

            var count = effect.Count;
            var interval = Math.Max(1, (int)MathF.Round(effect.Interval.GetFloat(now) * now.Fps));
            var strength = Math.Clamp(effect.Strength.GetFloat(now) / 100f, 0f, 1f);
            var keeps = 1f - Math.Clamp(effect.Decay.GetFloat(now) / 100f, 0f, 1f);

            for (var k = count; k >= 1; k--)
            {
                var frame = now.Frame - k * interval;

                if (frame < 0)
                    continue;

                var then = now with { Frame = frame };
                var shift = local * ItemPlacement.GetWorldMatrix(owner, then) * back * unlocal;

                ghosts.Add(new Ghost(shift, then, strength * MathF.Pow(keeps, k - 1)));
            }

            return ghosts;
        }

        private List<(IVideoEffect Effect, IVideoEffectProcessor Processor)> Chain()
        {
            var wanted = effect.Effects;

            for (var i = chain.Count - 1; i >= 0; i--)
            {
                if (wanted.Contains(chain[i].Effect))
                    continue;

                chain[i].Processor.Dispose();
                chain.RemoveAt(i);
            }

            var ordered = wanted
                .Select(child => chain.FirstOrDefault(link => ReferenceEquals(link.Effect, child)) is { Processor: not null } kept ? kept : (child, child.CreateVideoEffect(Devices)))
                .ToList();

            chain.Clear();
            chain.AddRange(ordered);

            return chain;
        }

        public override void Dispose()
        {
            foreach (var (_, processor) in chain)
                processor.Dispose();

            chain.Clear();
            composite?.Dispose();
            ghostRenderer.Dispose();
            pipelines.Dispose();
            base.Dispose();
        }

        private readonly record struct Ghost(Matrix4x4 Shift, FrameContext Time, float Opacity);
    }
}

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
        private readonly Output3DRenderer emptyRenderer = new();
        private readonly List<Slot> previewSlots = [];
        private readonly D2DTextureBridge bridge = new();

        private ID3D11Device? previewDevice;
        private Dictionary<int, Dressing> dressings = [];
        private readonly List<Slot> slots = [];
        private readonly DeviceResourceCache<RenderPipeline<TransformConstants>> pipelines
            = new(device => new RenderPipeline<TransformConstants>(device, new PlaneMesh(device), new TextureMaterial(device)));

        private Composite? composite;
        private Composite? stack;

        protected override bool KeepsGroupMemberSolid => true;

        protected override bool UsesGroupMemberBounds => false;

        protected override bool AcceptsOwnSolid(I3DProvider solid, in FrameContext itemTime) => true;

        protected override void OnUpdating(EffectDescription effectDescription)
        {
            base.OnUpdating(effectDescription);

            var now = FrameContext.FromItem(effectDescription);

            effect.History.Record(now.Frame, ItemPlacement.GetWorldMatrix(effectDescription.DrawDescription), effect.Count * Spacing(now));
        }

        private int Spacing(in FrameContext now) => Math.Max(1, (int)MathF.Round(effect.Interval.GetFloat(now)));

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

        protected override ID2D1Image Compose(ID2D1Image rendered, EffectDescription effectDescription, Func<Output3DRenderer, Draw3DCallback, WorldBounds, ID2D1Image> renderAgain)
        {
            var ghosts = Stack(effectDescription, renderAgain);

            Dress(effectDescription);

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
            var own = OwnBounds(itemTime);
            var all = own;

            foreach (var ghost in Ghosts())
            {
                var moved = own.Transform(ghost.Shift);

                all = new WorldBounds(Vector3.Min(all.Min, moved.Min), Vector3.Max(all.Max, moved.Max));
            }

            return all;
        }

        private ID2D1Image Stack(EffectDescription effectDescription, Func<Output3DRenderer, Draw3DCallback, WorldBounds, ID2D1Image> renderAgain)
        {
            var ghosts = Ghosts();
            var itemTime = FrameContext.FromItem(effectDescription);
            var own = OwnBounds(itemTime);

            if (ghosts.Count == 0)
                return renderAgain(emptyRenderer, (in Render3DContext _, DrawContext3D _) => { }, own);

            var wanted = effect.Effects;

            while (slots.Count < effect.Count)
                slots.Add(new Slot());

            while (slots.Count > effect.Count)
            {
                slots[^1].Dispose();
                slots.RemoveAt(slots.Count - 1);
            }

            stack ??= new Composite(Devices.DeviceContext);
            stack.Mode = effect.IsAdditive ? CompositeMode.Plus : CompositeMode.SourceOver;
            stack.InputCount = ghosts.Count;

            for (var i = 0; i < ghosts.Count; i++)
            {
                var ghost = ghosts[i];
                var slot = slots[ghost.Order - 1];
                var image = renderAgain(slot.Renderer, (in Render3DContext render, DrawContext3D item) => DrawGhost(render, item, ghost), own.Transform(ghost.Shift));

                foreach (var (child, processor) in slot.Sync(wanted, Devices))
                {
                    if (!child.IsEnabled || child is VideoEffect3DBase)
                        continue;

                    processor.SetInput(image);
                    processor.Update(effectDescription);
                    image = processor.Output;
                }

                stack.SetInput(i, image, true);
            }

            return stack.Output;
        }

        private WorldBounds OwnBounds(in FrameContext itemTime)
            => GroupMemberSolid is I3DBounds bounded ? bounded.GetLocalBounds(itemTime) : UnitPlane;

        private void DrawGhosts(in Render3DContext render, DrawContext3D item)
        {
            if (!item.DepthOnly)
                Volatile.Write(ref previewDevice, render.Device);

            var ready = Volatile.Read(ref dressings);

            foreach (var ghost in Ghosts(item.Time.Frame, item.World))
            {
                if (GroupMemberSolid is null && !item.DepthOnly && ready.TryGetValue(ghost.Order, out var dressing))
                    DrawGhost(render, item, ghost, dressing.Adjust, dressing.Texture);
                else
                    DrawGhost(render, item, ghost);
            }
        }

        private void Dress(EffectDescription description)
        {
            var made = new Dictionary<int, Dressing>();

            if (Volatile.Read(ref previewDevice) is { } device
                && GroupMemberSolid is null
                && Input is { } input
                && TryGetSize(out var size, out var offset)
                && effect.Effects.Any(child => child.IsEnabled && child is not VideoEffect3DBase))
            {
                while (previewSlots.Count < effect.Count)
                    previewSlots.Add(new Slot());

                while (previewSlots.Count > effect.Count)
                {
                    previewSlots[^1].Dispose();
                    previewSlots.RemoveAt(previewSlots.Count - 1);
                }

                for (var order = 1; order <= effect.Count; order++)
                {
                    var slot = previewSlots[order - 1];
                    var image = input;

                    foreach (var (child, processor) in slot.Sync(effect.Effects, Devices))
                    {
                        if (!child.IsEnabled || child is VideoEffect3DBase)
                            continue;

                        processor.SetInput(image);
                        processor.Update(description);
                        image = processor.Output;
                    }

                    if (bridge.GetTexture(device, Devices, image, slot, out var bounds) is not { } texture)
                        continue;

                    var adjust = Matrix4x4.CreateScale((bounds.Right - bounds.Left) / size.X, (bounds.Bottom - bounds.Top) / size.Y, 1f)
                        * Matrix4x4.CreateTranslation(
                            ((bounds.Left + bounds.Right) / 2f - (offset.X + size.X / 2f)) / size.X,
                            -((bounds.Top + bounds.Bottom) / 2f - (offset.Y + size.Y / 2f)) / size.Y,
                            0f);

                    made[order] = new Dressing(adjust, texture);
                }
            }

            Volatile.Write(ref dressings, made);
        }

        private void DrawGhost(in Render3DContext render, DrawContext3D item, Ghost ghost, Matrix4x4? adjust = null, ID3D11ShaderResourceView? texture = null)
        {
            var world = (adjust ?? Matrix4x4.Identity) * ghost.Shift * item.World;

            DrawOne(render, new DrawContext3D
            {
                World = world,
                Opacity = 1f,
                IsAlwaysOnTop = item.IsAlwaysOnTop,
                DepthOnly = true,
                Time = ghost.Time,
                Texture = texture ?? item.Texture,
            });

            DrawOne(render, new DrawContext3D
            {
                World = world,
                Opacity = item.Opacity * ghost.Opacity,
                Blend = effect.IsAdditive ? BlendMode.Add : item.Blend,
                IsAlwaysOnTop = item.IsAlwaysOnTop,
                Time = ghost.Time,
                Texture = texture ?? item.Texture,
            });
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

        private static bool TryRecall(Dictionary<int, Matrix4x4> placed, int frame, int latest, out Matrix4x4 world)
        {
            if (placed.TryGetValue(frame, out world))
                return true;

            var before = placed.Keys.Where(key => key < frame).DefaultIfEmpty(int.MinValue).Max();
            var after = placed.Keys.Where(key => key > frame && key <= latest).DefaultIfEmpty(int.MaxValue).Min();

            if (before == int.MinValue && after == int.MaxValue)
                return false;

            if (before == int.MinValue || after == int.MaxValue)
            {
                world = placed[before == int.MinValue ? after : before];
                return true;
            }

            world = Matrix4x4.Lerp(placed[before], placed[after], (float)(frame - before) / (after - before));
            return true;
        }

        private List<Ghost> Ghosts(int? anchor = null, Matrix4x4? body = null)
        {
            var ghosts = new List<Ghost>();

            if (EffectDescription is not { } description)
                return ghosts;

            var latest = FrameContext.FromItem(description);
            var now = anchor is { } anchored ? latest with { Frame = anchored } : latest;

            if (SceneDepthCollector.FindOwner(description) is not { } owner
                || !Matrix4x4.Invert(ItemPlacement.GetWorldMatrix(owner, now), out var back))
            {
                return ghosts;
            }

            var local = TryGetLocalMatrix(out var found) ? found : Matrix4x4.Identity;

            if (!Matrix4x4.Invert(local, out var unlocal))
                return ghosts;

            var count = effect.Count;
            var interval = Spacing(now);
            var strength = Math.Clamp(effect.Strength.GetFloat(now) / 100f, 0f, 1f);
            var keeps = 1f - Math.Clamp(effect.Decay.GetFloat(now) / 100f, 0f, 1f);

            var placed = effect.History.Snapshot();

            var seenBack = Matrix4x4.Identity;
            var seesNow = body is { } drawn
                ? Matrix4x4.Invert(unlocal * drawn, out seenBack)
                : placed.TryGetValue(now.Frame, out var current) && Matrix4x4.Invert(current, out seenBack);

            for (var k = count; k >= 1; k--)
            {
                var frame = now.Frame - k * interval;

                if (frame < 0)
                    continue;

                var then = now with { Frame = frame };
                var past = Matrix4x4.Identity;
                var shift = seesNow && TryRecall(placed, frame, now.Frame, out past)
                    ? local * past * seenBack * unlocal
                    : local * ItemPlacement.GetWorldMatrix(owner, then) * back * unlocal;

                ghosts.Add(new Ghost(k, shift, then, strength * MathF.Pow(keeps, k - 1)));
            }

            return ghosts;
        }

        public override void Dispose()
        {
            foreach (var slot in slots)
                slot.Dispose();

            slots.Clear();

            foreach (var slot in previewSlots)
                slot.Dispose();

            previewSlots.Clear();
            bridge.Dispose();
            composite?.Dispose();
            stack?.Dispose();
            emptyRenderer.Dispose();
            pipelines.Dispose();
            base.Dispose();
        }

        private readonly record struct Ghost(int Order, Matrix4x4 Shift, FrameContext Time, float Opacity);

        private readonly record struct Dressing(Matrix4x4 Adjust, ID3D11ShaderResourceView Texture);

        private sealed class Slot : IDisposable
        {
            private readonly List<(IVideoEffect Effect, IVideoEffectProcessor Processor)> chain = [];

            public Output3DRenderer Renderer { get; } = new();

            public List<(IVideoEffect Effect, IVideoEffectProcessor Processor)> Sync(IReadOnlyList<IVideoEffect> wanted, IGraphicsDevicesAndContext devices)
            {
                for (var i = chain.Count - 1; i >= 0; i--)
                {
                    if (wanted.Contains(chain[i].Effect))
                        continue;

                    chain[i].Processor.Dispose();
                    chain.RemoveAt(i);
                }

                var ordered = wanted
                    .Select(child => chain.FirstOrDefault(link => ReferenceEquals(link.Effect, child)) is { Processor: not null } kept ? kept : (child, child.CreateVideoEffect(devices)))
                    .ToList();

                chain.Clear();
                chain.AddRange(ordered);

                return chain;
            }

            public void Dispose()
            {
                foreach (var (_, processor) in chain)
                    processor.Dispose();

                chain.Clear();
                Renderer.Dispose();
            }
        }
    }
}

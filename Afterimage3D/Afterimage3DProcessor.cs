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
using YukkuriMovieMaker.Project.Items;
using BlendMode = YMM43D.Graphics.BlendMode;

namespace Afterimage3D
{
    internal sealed class Afterimage3DProcessor(Afterimage3DEffect effect, IGraphicsDevicesAndContext devices) : VideoEffect3DProcessorBase(effect, devices), I3DFlatSource, I3DGeometrySource
    {
        private static readonly WorldBounds UnitPlane = new(new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f));

        private readonly Afterimage3DEffect effect = effect;
        private readonly Output3DRenderer emptyRenderer = new();
        private readonly List<Slot> dressingSlots = [];
        private readonly D2DTextureBridge bridge = new();

        private ID3D11Device? previewDevice;
        private Dictionary<int, Dressing> dressings = [];
        private readonly List<Slot> slots = [];
        private readonly DeviceResourceCache<RenderPipeline<TransformConstants>> pipelines
            = new(device => new RenderPipeline<TransformConstants>(device, new PlaneMesh(device), new TextureMaterial(device)));

        private Layers? composite;
        private Layers? stack;

        protected override bool KeepsGroupMemberSolid => true;

        protected override bool UsesGroupMemberBounds => false;

        protected override bool AcceptsOwnSolid(I3DProvider solid, in FrameContext itemTime) => true;

        protected override void OnUpdating(EffectDescription effectDescription)
        {
            base.OnUpdating(effectDescription);

            var now = FrameContext.FromItem(effectDescription);

            if (SceneDepthCollector.FindOwner(effectDescription) is not { } owner)
                return;

            var placed = TryInheritTransform(out _, out var inherited) ? inherited : ItemPlacement.GetWorldMatrix(effectDescription.DrawDescription);

            effect.HistoryOf(effectDescription).Record(now.Frame, new Placement(placed, Carried(effectDescription, owner, now)), effect.Count * Spacing(now));

            Dress(effectDescription, owner, now);
        }

        private static Matrix4x4 Carried(EffectDescription description, IVideoItem owner, in FrameContext time)
            => GroupLookup.Build(TimelineLookup.Find(description), owner.Frame + time.Frame, time.Fps).GetTransform(owner);

        private static Placement PlacedAt(EffectDescription description, IVideoItem owner, in FrameContext time)
            => new(ItemPlacement.GetWorldMatrix(owner, time), Carried(description, owner, time));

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
            texture = GroupMemberSolid is null ? GetTexture(device) : null;

            return texture is not null;
        }

        public Matrix4x4? GetFlatLocal(in FrameContext itemTime) => GroupMemberSolid switch
        {
            null => Matrix4x4.Identity,
            I3DFlatSource flat => flat.GetFlatLocal(itemTime),
            _ => null,
        };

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

            if (effect.Position is AfterimagePosition.AfterimageOnly)
                return ghosts;

            composite ??= new Layers(Devices.DeviceContext);
            composite.Effect.Mode = effect.IsAdditive ? CompositeMode.Plus : CompositeMode.SourceOver;

            var (below, above) = effect.Position is AfterimagePosition.Back ? (ghosts, rendered) : (rendered, ghosts);

            composite.Effect.SetInput(0, below, true);
            composite.Effect.SetInput(1, above, true);

            return composite.Output;
        }

        protected override WorldBounds GetLocalBounds(in FrameContext itemTime)
        {
            var own = OwnBounds(itemTime);
            var all = own;

            foreach (var ghost in Ghosts())
            {
                var moved = OwnBounds(ghost.Time).Transform(ghost.Shift);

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
                return renderAgain(emptyRenderer, (in _, _) => { }, own);

            var wanted = effect.Effects;

            Slot.Fit(slots, effect.Count);

            stack ??= new Layers(Devices.DeviceContext);
            stack.Effect.Mode = effect.IsAdditive ? CompositeMode.Plus : CompositeMode.SourceOver;
            stack.Effect.InputCount = ghosts.Count;

            for (var i = 0; i < ghosts.Count; i++)
            {
                var ghost = ghosts[i];
                var slot = slots[ghost.Order - 1];
                var image = renderAgain(slot.Renderer, (in render, item) => DrawGhost(render, item, ghost), OwnBounds(ghost.Time).Transform(ghost.Shift));

                stack.Effect.SetInput(i, slot.Apply(wanted, image, At(effectDescription, ghost.Time, ghost.Order), Devices).Image, true);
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
                if (!item.DepthOnly && ready.GetValueOrDefault(ghost.Order) is { Texture: { } texture } dressing)
                    DrawGhost(render, item, ghost, dressing.Adjust, texture);
                else
                    DrawGhost(render, item, ghost);
            }
        }

        private void Dress(EffectDescription description, IVideoItem owner, in FrameContext now)
        {
            var made = new Dictionary<int, Dressing>();
            var wanted = effect.Effects;

            if (Input is { } input && wanted.Any(Slot.Takes))
            {
                var history = effect.HistoryOf(description);
                var device = GroupMemberSolid is null ? Volatile.Read(ref previewDevice) : null;

                Slot.Fit(dressingSlots, effect.Count);

                for (var order = 1; order <= effect.Count; order++)
                {
                    var then = now with { Frame = now.Frame - order * Spacing(now) };

                    if (then.Frame < 0)
                        break;

                    var past = history.TryRecall(then.Frame, now.Frame, out var recalled) ? recalled : PlacedAt(description, owner, then);
                    var slot = dressingSlots[order - 1];

                    var before = description.DrawDescription with
                    {
                        Draw = WorldScale.ToPixelOffset(past.Placed.Translation),
                        Camera = Matrix4x4.Identity,
                        Opacity = 1,
                        Invert = false,
                    };

                    var (image, after) = slot.Apply(wanted, input, At(description, then, order) with { DrawDescription = before }, Devices);

                    if (!Matrix4x4.Invert(Pose(before), out var undo))
                        continue;

                    var dressing = new Dressing(Pose(after) * undo, WorldScale.ToWorldPosition(after.Draw.X, after.Draw.Y, after.Draw.Z) - past.Placed.Translation, (float)after.Opacity);

                    if (device is not null
                        && TryGetSize(out var size, out var offset)
                        && bridge.GetTexture(device, Devices, image, slot, out var bounds) is { } texture)
                    {
                        var adjust = Matrix4x4.CreateScale((bounds.Right - bounds.Left) / size.X, (bounds.Bottom - bounds.Top) / size.Y, 1f)
                            * Matrix4x4.CreateTranslation(
                                ((bounds.Left + bounds.Right) / 2f - (offset.X + size.X / 2f)) / size.X,
                                -((bounds.Top + bounds.Bottom) / 2f - (offset.Y + size.Y / 2f)) / size.Y,
                                0f);

                        dressing = dressing with { Adjust = adjust, Texture = texture };
                    }

                    made[order] = dressing;
                }
            }
            else
            {
                Slot.Fit(dressingSlots, 0);
            }

            Volatile.Write(ref dressings, made);
        }

        private EffectDescription At(EffectDescription description, in FrameContext time, int order)
        {
            var frame = effect.Timing is AfterimageTiming.Age ? (int)MathF.Round((order - 1f) / Math.Max(effect.Count - 1, 1) * time.Length) : time.Frame;

            return description with { ItemPosition = new YukkuriMovieMaker.Player.Video.FrameTime(frame, description.FPS) };
        }

        private static Matrix4x4 Pose(DrawDescription draw)
            => ItemPlacement.WithCamera(Matrix4x4.Identity, draw.Camera) * ItemPlacement.GetWorldMatrix(draw with { Draw = Vector3.Zero });

        private void DrawGhost(in Render3DContext render, DrawContext3D item, Ghost ghost, Matrix4x4? adjust = null, ID3D11ShaderResourceView? texture = null)
        {
            var world = (adjust ?? Matrix4x4.Identity) * ghost.Shift * item.World;

            var placed = item with { World = world, Time = ghost.Time, Texture = texture ?? item.Texture };

            DrawOne(render, placed with { Opacity = 1f, Blend = BlendMode.Normal, DepthOnly = true });
            DrawOne(render, placed with { Opacity = item.Opacity * ghost.Opacity, Blend = effect.IsAdditive ? BlendMode.Add : item.Blend, DepthOnly = false });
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

        private List<Ghost> Ghosts(int? anchor = null, Matrix4x4? body = null)
        {
            var ghosts = new List<Ghost>();

            if (EffectDescription is not { } description)
                return ghosts;

            var latest = FrameContext.FromItem(description);
            var now = anchor is { } anchored ? latest with { Frame = anchored } : latest;

            if (SceneDepthCollector.FindOwner(description) is not { } owner
                || !Matrix4x4.Invert(PlacedAt(description, owner, now).World, out var back))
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

            var history = effect.HistoryOf(description);
            var ready = Volatile.Read(ref dressings);

            var seenBack = Matrix4x4.Identity;
            var seesNow = body is { } drawn
                ? Matrix4x4.Invert(unlocal * drawn, out seenBack)
                : history.TryFind(now.Frame, out var current) && Matrix4x4.Invert(current.World, out seenBack);

            for (var k = count; k >= 1; k--)
            {
                var frame = now.Frame - k * interval;

                if (frame < 0)
                    continue;

                var then = now with { Frame = frame };
                var isRecalled = history.TryRecall(frame, now.Frame, out var past) && seesNow;
                var dressing = ready.GetValueOrDefault(k);
                var world = (isRecalled ? past : PlacedAt(description, owner, then)).Dressed(dressing?.Move ?? Matrix4x4.Identity, dressing?.Offset ?? Vector3.Zero);

                ghosts.Add(new Ghost(k, local * world * (isRecalled ? seenBack : back) * unlocal, then, strength * MathF.Pow(keeps, k - 1) * (dressing?.Opacity ?? 1f)));
            }

            return ghosts;
        }

        public override void Dispose()
        {
            Slot.Fit(slots, 0);
            Slot.Fit(dressingSlots, 0);
            bridge.Dispose();
            composite?.Dispose();
            stack?.Dispose();
            emptyRenderer.Dispose();
            pipelines.Dispose();
            base.Dispose();
        }

        private readonly record struct Ghost(int Order, Matrix4x4 Shift, FrameContext Time, float Opacity);

        private sealed record Dressing(Matrix4x4 Move, Vector3 Offset, float Opacity)
        {
            public Matrix4x4 Adjust { get; init; } = Matrix4x4.Identity;

            public ID3D11ShaderResourceView? Texture { get; init; }
        }

        private sealed class Layers : IDisposable
        {
            private readonly DisposeCollector disposer = new();

            public Composite Effect { get; }

            public ID2D1Image Output { get; }

            public Layers(ID2D1DeviceContext deviceContext)
            {
                Effect = disposer.CollectEx(new Composite(deviceContext));
                Output = disposer.CollectEx(Effect.Output);
            }

            public void Dispose() => disposer.Dispose();
        }

        private sealed class Slot : IDisposable
        {
            private readonly List<(IVideoEffect Effect, IVideoEffectProcessor Processor)> chain = [];

            public Output3DRenderer Renderer { get; } = new();

            public static bool Takes(IVideoEffect child) => child.IsEnabled && child is not VideoEffect3DBase;

            public static void Fit(List<Slot> slots, int count)
            {
                while (slots.Count < count)
                    slots.Add(new Slot());

                while (slots.Count > count)
                {
                    slots[^1].Dispose();
                    slots.RemoveAt(slots.Count - 1);
                }
            }

            public (ID2D1Image Image, DrawDescription Draw) Apply(IReadOnlyList<IVideoEffect> wanted, ID2D1Image image, EffectDescription description, IGraphicsDevicesAndContext devices)
            {
                foreach (var (child, processor) in Sync(wanted, devices))
                {
                    if (!Takes(child))
                        continue;

                    processor.SetInput(image);
                    description = description with { DrawDescription = processor.Update(description) };
                    image = processor.Output;
                }

                return (image, description.DrawDescription);
            }

            private List<(IVideoEffect Effect, IVideoEffectProcessor Processor)> Sync(IReadOnlyList<IVideoEffect> wanted, IGraphicsDevicesAndContext devices)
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

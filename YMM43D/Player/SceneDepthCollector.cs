using System.Numerics;
using YMM43D.Commons;
using YMM43D.Plugin;
using YMM43D.Project.Tachie;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Plugin.Effects;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Player
{
    public static class SceneDepthCollector
    {
        public readonly record struct Occluder(I3DProvider Provider, Matrix4x4 World, FrameContext Time)
        {
            internal bool IsAwaited { get; init; }

            public void Draw(in Render3DContext render, bool depthOnly = false)
            {
                try
                {
                    Provider.Draw(render, new DrawContext3D { World = World, Opacity = 1f, Time = Time, DepthOnly = depthOnly });
                }
                catch (Exception error)
                {
                    FaultLog.Once("ほかのアイテムを描けませんでした。", error);
                }
            }
        }

        public readonly record struct SceneView(
            IVideoItem? Owner,
            FrameContext OwnerTime,
            Matrix4x4 OwnerPlacement,
            ScreenPlacement OwnerScreenPlacement,
            IReadOnlyList<Occluder> Occluders,
            IReadOnlyList<Occluder> Casters)
        {
            public static SceneView None => new(null, default, Matrix4x4.Identity, ScreenPlacement.None, [], []);

            public Matrix4x4 OwnerGroupTransform { get; init; } = Matrix4x4.Identity;

            public ScreenPlacement OwnerGroupScreen { get; init; } = ScreenPlacement.None;

            internal IReadOnlyList<Func<bool>> Awaited { get; init; } = [];

            internal bool IsLast { get; init; }
        }

        public static void DrawDepths(in Render3DContext render, IReadOnlyList<Occluder> occluders)
        {
            foreach (var occluder in occluders)
            {
                if (occluder.Provider is I3DBounds bounded
                    && render.IsOutside(bounded.GetLocalBounds(occluder.Time), occluder.World))
                {
                    continue;
                }

                occluder.Draw(render, true);
            }
        }

        public static SceneView Collect(TimelineItemSourceDescription description, Timeline? timeline, in GroupLookup groups, I3DProvider? self, IGraphicsDevicesAndContext? devices = null)
        {
            if (self is null || GroupEffectProbe.IsEvaluating)
                return SceneView.None;

            if (timeline?.Items is not { } items)
                return SceneView.None;

            var frame = description.TimelinePosition.Frame;
            var fps = description.FPS;

            var flattening = new GroupFlattening(groups, devices, description, frame);

            if (FindOwner(timeline, description.Layer, frame) is not { } owner)
                return SceneView.None;

            var ownerTime = FrameContext.ForItem(owner, frame, fps);

            var casters = new List<Occluder>();
            var below = new List<Occluder>();
            var found = new List<I3DProvider>();
            var awaited = new List<Func<bool>>();
            var enclosing = groups;

            foreach (var item in items)
            {
                if (item is not IVideoItem video
                    || !LayerVisibility.IsShown(timeline, video)
                    || !FrameContext.IsAlive(video, frame)
                    || flattening.Flattens(video)
                    || Composes(owner, video)
                    || Composes(video, owner))
                {
                    continue;
                }

                var isAwaited = devices is not null && !HasArrived(video, groups, devices);

                if (isAwaited)
                    awaited.Add(() => HasArrived(video, enclosing, devices!));

                found.Clear();
                FindProviders(video, found, groups, devices);

                if (found.Count == 0)
                    continue;

                var itemTime = FrameContext.ForItem(video, frame, fps);
                var groupTransform = groups.GetTransform(video);
                Matrix4x4? placement = null;

                foreach (var provider in found)
                {
                    var world = provider is I3DPlacedInstance placed
                        && IsPlacedAt(provider, frame)
                        && placed.TryGetPlacement(out var own)
                        ? GetLocalMatrix(provider) * own * groupTransform
                        : GetLocalMatrix(provider) * (placement ??= ItemPlacement.GetWorldMatrix(video, itemTime) * groupTransform);

                    var occluder = new Occluder(provider, world, itemTime) { IsAwaited = isAwaited };

                    casters.Add(occluder);

                    if (video.Layer < owner.Layer && video.IsAlwaysOnTop == owner.IsAlwaysOnTop)
                        below.Add(occluder);
                }
            }

            var flattened = flattening.Flattens(owner);
            var occluders = new List<Occluder>(below.Count);

            if (!flattened && IsPlacedIn3D(owner, self) && !IsOverriddenByGroup(owner, self, groups, devices))
            {
                found.Clear();
                FindProviders(owner, found, groups, devices);

                foreach (var occluder in below)
                {
                    if (found.Contains(occluder.Provider))
                        continue;

                    occluders.Add(occluder.Provider is I3DSnapshot snapshot
                        ? occluder with { Provider = snapshot.Snapshot(occluder.Time) }
                        : occluder);
                }
            }

            var ownerPlacement = ItemPlacement.GetWorldMatrix(owner, ownerTime);
            var ownerScreen = ItemPlacement.GetScreenPlacement(owner, ownerTime);

            return new SceneView(owner, ownerTime, ownerPlacement, ownerScreen, occluders, casters)
            {
                OwnerGroupTransform = flattened ? Matrix4x4.Identity : groups.GetTransform(owner),
                OwnerGroupScreen = flattened ? ScreenPlacement.None : GetGroupScreen(groups, owner, frame, fps),
                Awaited = awaited,
                IsLast = SceneReach.IsLast(description, timeline, groups, owner, self),
            };
        }

        public static IVideoItem? FindOwner(TimelineItemSourceDescription description)
            => TimelineLookup.Find(description) is { } timeline
                ? FindOwner(timeline, description.Layer, description.TimelinePosition.Frame)
                : null;

        public static bool IsPlacedIn3D(IVideoItem item, I3DProvider provider)
        {
            var effects = item.VideoEffects;

            if (effects is null)
                return true;

            var at = -1;
            var last = -1;

            for (var i = 0; i < effects.Count; i++)
            {
                if (IsActive(effects[i]))
                    last = i;

                if (ReferenceEquals(effects[i], provider))
                    at = i;
            }

            return at < 0 || at == last;
        }

        public static bool IsSolid(IVideoItem item)
            => item is I3DProvider or ShapeItem { ShapeParameter: ShapeParameter3DBase } or TachieItem { Character.TachieCharacterParameter: Model3DCharacterParameter };

        public static bool IsActive(IVideoEffect effect) => effect.IsEnabled && effect is not IFlatOnly { StaysFlat: true };

        public static bool StaysFlat(IVideoItem item) => item.VideoEffects?.Any(effect => effect.IsEnabled && effect is IFlatOnly { StaysFlat: true }) == true;

        internal static bool IsTakenAsSolid(TimelineItemSourceDescription description, I3DProvider source, IGraphicsDevicesAndContext devices)
            => FindOwner(description) is { } owner
                && owner.VideoEffects?.FirstOrDefault(IsActive) is I3DIgnoresSourceImage ignoring
                && ignoring.IgnoresImageOf(source)
                && FindSources(owner, devices).Any();

        public static bool HasSolidEffect(IVideoItem item) => LastEnabled<I3DProvider>(item.VideoEffects) is not null;

        public static IEnumerable<I3DProvider> FindSources(IVideoItem item, IGraphicsDevicesAndContext? devices = null)
        {
            var sources = new List<I3DProvider>();

            AddSources(item, sources, devices);

            return sources;
        }

        public static IReadOnlyList<I3DProvider> FindGroupSolids(IVideoItem item, in GroupLookup groups, IGraphicsDevicesAndContext? devices = null)
            => FindGroupEffect(item, groups)?.GetInstancesAt(item.Layer, devices) ?? [];

        public static IReadOnlyList<I3DProvider> Instances(I3DProvider provider, IGraphicsDevicesAndContext? devices = null) => provider switch
        {
            VideoEffect3DBase effect => effect.GetInstances(devices),
            I3DInstances instances => instances.GetInstances(),
            _ => [provider],
        };

        public static bool Composes(IVideoItem composer, IVideoItem composed)
        {
            if (ReferenceEquals(composer, composed))
                return false;

            return composer switch
            {
                GroupItem { IsComposite: true } group =>
                    composed.Layer > group.Layer
                    && composed.Layer <= group.Layer + group.GroupRange
                    && (!group.IsGroupOnly || group.Group == composed.Group),
                FrameBufferItem or EffectItem => composed.Layer < composer.Layer,
                _ => false,
            };
        }

        private static ScreenPlacement GetGroupScreen(in GroupLookup groups, IVideoItem owner, int frame, int fps)
        {
            var screen = ScreenPlacement.None;

            foreach (var group in groups.GetGroups(owner))
                screen = screen.Then(ItemPlacement.GetScreenPlacement(group, FrameContext.ForItem(group, frame, fps)));

            return screen;
        }

        private static IVideoItem? FindOwner(Timeline timeline, int layer, int frame)
        {
            foreach (var item in timeline.Items ?? [])
            {
                if (item is IVideoItem video
                    && video.Layer == layer
                    && LayerVisibility.IsShown(timeline, video)
                    && FrameContext.IsAlive(video, frame))
                {
                    return video;
                }
            }

            return null;
        }

        private static void AddSources(IVideoItem item, List<I3DProvider> into, IGraphicsDevicesAndContext? devices)
        {
            if (item is I3DProvider itemProvider && !into.Contains(itemProvider))
                into.Add(itemProvider);

            if (item is ShapeItem shape
                && Provider3DRegistry.Find(shape.ShapeParameter, devices) is { } shapeProvider
                && !into.Contains(shapeProvider))
            {
                into.Add(shapeProvider);
            }

            if (item is TachieItem tachie
                && Provider3DRegistry.Find(tachie.TachieItemParameter, devices) is { } standing
                && !into.Contains(standing))
            {
                into.Add(standing);
            }
        }

        private static bool IsOverriddenByGroup(IVideoItem owner, I3DProvider self, in GroupLookup groups, IGraphicsDevicesAndContext? devices)
            => (owner.VideoEffects ?? []).Any(effect => ReferenceEquals(effect, self)) && FindGroupSolids(owner, groups, devices).Count > 0;

        private static bool HasArrived(IVideoItem item, in GroupLookup groups, IGraphicsDevicesAndContext devices)
        {
            if (item is GroupItem { IsComposite: false })
                return true;

            if (FindGroupEffect(item, groups) is { } shared)
                return shared.HasArrived(devices, item.Layer);

            if (LastEnabled<I3DProvider>(item.VideoEffects) is { } placed)
                return placed is not VideoEffect3DBase effect || effect.HasArrived(devices);

            return item switch
            {
                ShapeItem { ShapeParameter: ShapeParameter3DBase shape } => Provider3DRegistry.HasArrived(shape, devices),
                TachieItem { Character.TachieCharacterParameter: Model3DCharacterParameter { File.Length: > 0 } } standing => Provider3DRegistry.HasArrived(standing.TachieItemParameter, devices),
                _ => true,
            };
        }

        private static VideoEffect3DBase? FindGroupEffect(IVideoItem item, in GroupLookup groups)
        {
            var enclosing = groups.GetGroups(item);

            for (var i = enclosing.Count - 1; i >= 0; i--)
            {
                if (LastEnabled<VideoEffect3DBase>(enclosing[i].VideoEffects) is { } effect)
                    return effect;
            }

            return null;
        }

        private static void FindProviders(IVideoItem item, List<I3DProvider> into, in GroupLookup groups, IGraphicsDevicesAndContext? devices)
        {
            if (item is GroupItem { IsComposite: false })
                return;

            if (FindGroupSolids(item, groups, devices) is { Count: > 0 } solids)
            {
                into.AddRange(solids);
                return;
            }

            if (LastEnabled<I3DProvider>(item.VideoEffects) is not { } placed)
            {
                AddSources(item, into, devices);
                return;
            }

            foreach (var instance in Instances(placed, devices))
            {
                if (!into.Contains(instance))
                    into.Add(instance);
            }
        }

        private static T? LastEnabled<T>(IEnumerable<IVideoEffect>? effects) where T : class
        {
            T? found = null;

            foreach (var effect in effects ?? [])
            {
                if (IsActive(effect) && effect is T solid)
                    found = solid;
            }

            return found;
        }

        private static bool IsPlacedAt(I3DProvider provider, int frame) => provider is not VideoEffect3DProcessorBase processor || processor.PlacedFrame == frame;

        private static Matrix4x4 GetLocalMatrix(I3DProvider provider)
        {
            if (provider is I3DLocalTransform transform && transform.TryGetLocalMatrix(out var matrix))
                return matrix;

            if (provider is I3DSizeProvider sizeProvider
                && sizeProvider.ScalesToInputSize
                && sizeProvider.TryGetSize(out var size, out var offset))
            {
                return WorldScale.CreateSizeMatrix(size, offset + size / 2f);
            }

            return Matrix4x4.Identity;
        }
    }
}

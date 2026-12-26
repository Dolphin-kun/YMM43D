using System.Numerics;
using Vortice.Mathematics;
using Vortice.Direct2D1;
using YMM43D.Commons;
using YMM43D.Player;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Plugin
{
    public sealed class Output3DRenderer : IDisposable
    {
        private const int MaxRenderSize = 4096;
        private const float VisibleMargin = 0.5f;
        private const float EdgeMargin = 2f;
        private const float LeastDensity = 1f / 64f;
        private const float MaxDensity = 32f;
        private const float GlowMargin = 2f;

        private readonly Renderer3DTo2D renderer = new();

        public SceneSetup? Setup { get; private set; }

        public ID2D1Image RenderEmpty(IGraphicsDevicesAndContext devices) => renderer.RenderEmpty(devices);

        public ID2D1Image Render(
            IGraphicsDevicesAndContext devices,
            TimelineItemSourceDescription description,
            WorldBounds bounds,
            Matrix4x4 world,
            Draw3DCallback draw,
            out float imageReach,
            I3DProvider? self = null,
            bool hostAppliesPlacement = false,
            Matrix4x4? placement = null,
            SceneSetup? setup = null,
            IReadOnlyList<Func<bool>>? repaints = null,
            Action? refresh = null)
        {
            imageReach = 0f;

            var itemTime = FrameContext.FromItem(description);

            Setup = setup ?? Prepare(description, self, devices);

            var (camera, scene, lighting) = Setup;
            var view = camera.GetPose().ViewMatrix;
            var pixelsPerTangent = SceneProjection.GetPixelsPerTangent(camera, description.ScreenSize.Height);

            var placed = (placement ?? scene.OwnerPlacement) * scene.OwnerGroupTransform;
            var placedWorld = world * placed;
            var screenPlacement = (hostAppliesPlacement ? scene.OwnerScreenPlacement : ScreenPlacement.None).Then(scene.OwnerGroupScreen);
            var tangentToImage = ImageProjection.TangentToImage(pixelsPerTangent, screenPlacement);
            var glow = lighting.Tone.GlowReach(description.ScreenSize.Height);
            var margin = MathF.Max(glow * GlowMargin, camera.Lens.Reach);
            var shrink = Shrink(screenPlacement.HostScale);
            var maxSize = (int)(MaxRenderSize / shrink);
            var visible = margin > 0f || scene.IsLast
                ? ImageArea.ForScreen(ScreenSize(description), screenPlacement, 0f).Grown(MathF.Max(margin, EdgeMargin / shrink))
                : ImageArea.ForScreen(ScreenSize(description), screenPlacement, VisibleMargin);
            var fillsScreen = CoversScreen(scene.Owner) || self is I3DBackdrop { IsShown: true };
            var area = fillsScreen
                ? ScreenArea(description, screenPlacement, maxSize)
                : Widen(RenderArea.Measure(bounds, placedWorld, view, tangentToImage, visible, SceneProjection.NearPlane, maxSize), margin, visible, maxSize);

            if (area is not { } wanted)
                return renderer.RenderEmpty(devices);

            var home = fillsScreen ? wanted.Origin : ImageProjection.Project(placed.Translation, view, tangentToImage);
            var target = wanted.ToGrid(home, visible, Density(screenPlacement.HostScale, wanted, ScreenSize(description)));

            imageReach = scene.OwnerGroupScreen.Depth == 0f ? target.Reach : 0f;

            var item = new DrawContext3D { World = placedWorld, Opacity = 1f, Time = itemTime };
            var projection = ImageProjection.Compose(tangentToImage, target);

            var image = renderer.Render(
                devices,
                target,
                view,
                projection,
                lighting,
                scene.Casters,
                CoversScreen(scene.Owner) ? new Color4(0f, 0f, 0f, 1f) : new Color4(0f, 0f, 0f, 0f),
                Paint(scene.Occluders),
                glow,
                camera.Lens,
                self is I3DBackdrop,
                self is I3DAtmosphere);

            SceneWaitlist.Wait(this, devices, description, [.. scene.Awaited, .. repaints ?? []], () =>
            {
                if (repaints is { Count: > 0 })
                    refresh?.Invoke();

                var late = Prepare(description, self, devices);

                renderer.Repaint(devices, late.Lighting, late.Scene.Casters, Paint(late.Scene.Occluders));
            });

            return image;

            Action<Render3DContext> Paint(IReadOnlyList<SceneDepthCollector.Occluder> occluders) => render =>
            {
                SceneDepthCollector.DrawDepths(render, occluders);
                draw(render, item);
            };
        }

        public void Dispose()
        {
            SceneWaitlist.Leave(this);
            Setup = null;
            renderer.Dispose();
        }

        private static SceneSetup Prepare(TimelineItemSourceDescription description, I3DProvider? self, IGraphicsDevicesAndContext devices)
        {
            var timeline = TimelineLookup.Find(description);
            var frame = description.TimelinePosition.Frame;
            var fps = description.FPS;
            var groups = GroupLookup.Build(timeline, frame, fps);

            return new SceneSetup(
                SceneCameraResolver.Resolve(timeline, frame, fps),
                SceneDepthCollector.Collect(description, timeline, groups, self, devices),
                SceneLightingResolver.Resolve(timeline, frame, fps, groups));
        }

        private static float Shrink(float hostScale) => float.IsFinite(hostScale) ? Math.Clamp(hostScale, LeastDensity, 1f) : 1f;

        private static float Density(float hostScale, in RenderArea area, Vector2 screen)
        {
            var longest = Math.Max(area.Width, area.Height);

            if (longest <= 0 || !float.IsFinite(hostScale))
                return 1f;

            var most = MaxRenderSize / (float)longest;

            if (hostScale > 1f)
                return Math.Clamp(MathF.Min(hostScale, most), 1f, MaxDensity);

            var affordable = MathF.Sqrt(screen.X * screen.Y / ((float)area.Width * area.Height));

            return MathF.Min(Math.Clamp(affordable, Shrink(hostScale), 1f), most);
        }

        private static bool CoversScreen(IVideoItem? owner) => owner is EffectItem;

        private static RenderArea? Widen(RenderArea? area, float margin, in ImageArea visible, int maxSize)
        {
            if (area is not { } found || margin <= 0f)
                return area;

            var min = Vector2.Max(found.Origin - new Vector2(margin), visible.Min);
            var max = Vector2.Min(found.Origin + new Vector2(found.Width, found.Height) + new Vector2(margin), visible.Max);
            var width = Math.Min((int)MathF.Ceiling(max.X - min.X), maxSize);
            var height = Math.Min((int)MathF.Ceiling(max.Y - min.Y), maxSize);

            return width > 0 && height > 0 ? new RenderArea(width, height, min) : null;
        }

        private static Vector2 ScreenSize(TimelineItemSourceDescription description)
            => new(description.ScreenSize.Width, description.ScreenSize.Height);

        private static RenderArea? ScreenArea(TimelineItemSourceDescription description, in ScreenPlacement screenPlacement, int maxSize)
        {
            var screen = ImageArea.ForScreen(ScreenSize(description), screenPlacement, 0f);

            var width = Math.Min((int)MathF.Ceiling(screen.Max.X - screen.Min.X), maxSize);
            var height = Math.Min((int)MathF.Ceiling(screen.Max.Y - screen.Min.Y), maxSize);

            return width > 0 && height > 0 ? new RenderArea(width, height, screen.Min) : null;
        }
    }
}

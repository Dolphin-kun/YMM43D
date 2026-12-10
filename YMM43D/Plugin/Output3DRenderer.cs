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
            SceneSetup? setup = null)
        {
            imageReach = 0f;

            var itemTime = FrameContext.FromItem(description);

            Setup = setup ?? Prepare(description, self, devices);

            var (camera, scene, lighting) = Setup;
            var view = camera.GetPose().ViewMatrix;
            var pixelsPerTangent = SceneProjection.GetPixelsPerTangent(camera, description.ScreenSize.Height);

            var placedWorld = world * (placement ?? scene.OwnerPlacement) * scene.OwnerGroupTransform;
            var screenPlacement = (hostAppliesPlacement ? scene.OwnerScreenPlacement : ScreenPlacement.None).Then(scene.OwnerGroupScreen);
            var tangentToImage = ImageProjection.TangentToImage(pixelsPerTangent, screenPlacement);
            var glow = lighting.Tone.GlowReach(description.ScreenSize.Height);
            var margin = MathF.Max(glow * GlowMargin, camera.Lens.Reach);
            var visible = margin > 0f
                ? ImageArea.ForScreen(ScreenSize(description), screenPlacement, 0f).Grown(margin)
                : ImageArea.ForScreen(ScreenSize(description), screenPlacement, VisibleMargin);
            var area = CoversScreen(scene.Owner) || self is I3DBackdrop { IsShown: true }
                ? ScreenArea(description, screenPlacement)
                : Widen(RenderArea.Measure(bounds, placedWorld, view, tangentToImage, visible, SceneProjection.NearPlane, MaxRenderSize), margin, visible);

            if (area is not { } target)
                return renderer.RenderEmpty(devices);

            imageReach = scene.OwnerGroupScreen.Depth == 0f ? target.Reach : 0f;

            var item = new DrawContext3D { World = placedWorld, Opacity = 1f, Time = itemTime };
            var projection = ImageProjection.Compose(tangentToImage, target.Origin, target.Width, target.Height);

            return renderer.Render(
                devices,
                target.Width,
                target.Height,
                view,
                projection,
                target.Origin,
                lighting,
                scene.Casters,
                CoversScreen(scene.Owner) ? new Color4(0f, 0f, 0f, 1f) : new Color4(0f, 0f, 0f, 0f),
                render =>
                {
                    SceneDepthCollector.DrawDepths(render, scene.Occluders);
                    draw(render, item);
                },
                Density(screenPlacement.HostScale, target),
                glow,
                camera.Lens,
                self is I3DBackdrop,
                self is I3DAtmosphere);
        }

        public void Dispose()
        {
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

        private static float Density(float hostScale, in RenderArea target)
        {
            if (!float.IsFinite(hostScale) || hostScale <= 1f)
                return 1f;

            var longest = Math.Max(target.Width, target.Height);

            if (longest <= 0)
                return 1f;

            return Math.Clamp(MathF.Min(hostScale, MaxRenderSize / (float)longest), 1f, MaxDensity);
        }

        private static bool CoversScreen(IVideoItem? owner) => owner is EffectItem;

        private static RenderArea? Widen(RenderArea? area, float margin, in ImageArea visible)
        {
            if (area is not { } found || margin <= 0f)
                return area;

            var min = Vector2.Max(found.Origin - new Vector2(margin), visible.Min);
            var max = Vector2.Min(found.Origin + new Vector2(found.Width, found.Height) + new Vector2(margin), visible.Max);
            var width = Math.Min((int)MathF.Ceiling(max.X - min.X), MaxRenderSize);
            var height = Math.Min((int)MathF.Ceiling(max.Y - min.Y), MaxRenderSize);

            return width > 0 && height > 0 ? new RenderArea(width, height, min) : null;
        }

        private static Vector2 ScreenSize(TimelineItemSourceDescription description)
            => new(description.ScreenSize.Width, description.ScreenSize.Height);

        private static RenderArea? ScreenArea(TimelineItemSourceDescription description, in ScreenPlacement screenPlacement)
        {
            var screen = ImageArea.ForScreen(ScreenSize(description), screenPlacement, 0f);

            var width = Math.Min((int)MathF.Ceiling(screen.Max.X - screen.Min.X), MaxRenderSize);
            var height = Math.Min((int)MathF.Ceiling(screen.Max.Y - screen.Min.Y), MaxRenderSize);

            return width > 0 && height > 0 ? new RenderArea(width, height, screen.Min) : null;
        }
    }
}

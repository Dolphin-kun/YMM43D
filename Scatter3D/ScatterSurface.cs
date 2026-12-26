using System.Numerics;
using YMM43D.Commons;
using YMM43D.Graphics.Meshes;
using YMM43D.Player;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;

namespace Scatter3D
{
    internal sealed class ScatterSurface
    {
        private SurfaceGeometry? geometry;
        private Matrix4x4 world;
        private int count;
        private int seed;

        public ScatterSpots? Spots { get; private set; }

        public void Update(TimelineItemSourceDescription description, string id, int count, int seed, IGraphicsDevicesAndContext devices)
        {
            if (!TryFind(description, id, devices, out var found, out var placed))
            {
                geometry = null;
                Spots = null;
                return;
            }

            if (ReferenceEquals(found, geometry) && placed == world && count == this.count && seed == this.seed)
                return;

            geometry = found;
            world = placed;
            this.count = count;
            this.seed = seed;
            Spots = ScatterSpots.Spread(found, placed, count, seed);
        }

        private static bool TryFind(TimelineItemSourceDescription description, string id, IGraphicsDevicesAndContext devices, out SurfaceGeometry geometry, out Matrix4x4 world)
        {
            geometry = null!;
            world = Matrix4x4.Identity;

            if (id.Length == 0 || TimelineLookup.Find(description) is not { Items: { } items } timeline)
                return false;

            var frame = description.TimelinePosition.Frame;
            var fps = description.FPS;

            if (SceneDepthCollector.FindOwner(description) is not { } owner || ItemLookup.Find(ItemLookup.Alive(items, frame), id, owner) is not { } target)
                return false;

            var time = FrameContext.ForItem(target, frame, fps);

            foreach (var source in SceneDepthCollector.FindSources(target, devices))
            {
                if (!TryRead(source, time, out geometry, out var local))
                    continue;

                world = local * ItemPlacement.GetWorldMatrix(target, time) * GroupLookup.Build(timeline, frame, fps).GetTransform(target);
                return true;
            }

            return false;
        }

        private static bool TryRead(I3DProvider source, in FrameContext time, out SurfaceGeometry geometry, out Matrix4x4 local)
        {
            if (source is I3DGeometrySource solid)
                return solid.TryGetGeometry(time, out geometry, out _, out local);

            if (source is I3DVolumeSource volume)
                return volume.TryGetVolume(time, out geometry, out local);

            geometry = null!;
            local = Matrix4x4.Identity;
            return false;
        }
    }
}

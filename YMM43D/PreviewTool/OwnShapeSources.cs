using YMM43D.Commons;
using YMM43D.Plugin;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;

namespace YMM43D.PreviewTool
{
    internal sealed class OwnShapeSources
    {
        private readonly Dictionary<ShapeParameter3DBase, IShapeSource> sources = [];

        public void Prepare(ShapeParameter3DBase shape, IGraphicsDevicesAndContext devices)
        {
            if (Provider3DRegistry.Find(shape, devices) is not null)
                return;

            Release(shape);
            sources[shape] = shape.CreateShapeSource(devices);
        }

        public void RetainOnly(IReadOnlySet<ShapeParameter3DBase> alive)
        {
            foreach (var shape in sources.Keys.Where(shape => !alive.Contains(shape)).ToArray())
                Release(shape);
        }

        public void Clear()
        {
            foreach (var source in sources.Values)
                source.Dispose();

            sources.Clear();
        }

        private void Release(ShapeParameter3DBase shape)
        {
            if (sources.Remove(shape, out var source))
                source.Dispose();
        }
    }
}

using YukkuriMovieMaker.Plugin;
using YukkuriMovieMaker.Plugin.Shape;
using YukkuriMovieMaker.Project;

namespace YMM43D.Project.Sky
{
    public class SkyboxPlugin : IShapePlugin
    {
        public string Name => "スカイボックス3D";

        public bool IsExoShapeSupported => false;

        public bool IsExoMaskSupported => false;

        public IShapeParameter CreateShapeParameter(SharedDataStore? sharedData)
            => new SkyboxParameter(sharedData);

        public PluginDetailsAttribute Details
            => new() { AuthorName = "いるかぁぁ", ContentId = "nc504835" };
    }
}

using YMM43D.Commons;
using YMM43D.Player;

namespace YMM43D.Plugin
{
    public sealed record SceneSetup(CameraState Camera, SceneDepthCollector.SceneView Scene, SceneLighting Lighting);
}

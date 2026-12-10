using System.Numerics;
using YMM43D.Graphics;

namespace YMM43D.Commons
{
    public interface ISceneEnvironment
    {
        Vector3 GetAmbient(in FrameContext itemTime);

        SceneFog GetFog(in FrameContext itemTime);

        Vector3? GetGround(in FrameContext itemTime) => null;

        SceneTone GetTone(in FrameContext itemTime) => SceneTone.None;

        SceneOcclusion GetOcclusion(in FrameContext itemTime) => SceneOcclusion.None;

        int ShadowResolution => ShadowMapArray.DefaultSize;
    }
}

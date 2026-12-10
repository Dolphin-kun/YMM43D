using System.Numerics;
using YMM43D.Graphics.Meshes;

namespace YMM43D.Commons
{
    public interface I3DVolumeSource
    {
        bool TryGetVolume(in FrameContext itemTime, out SurfaceGeometry geometry, out Matrix4x4 local);
    }
}

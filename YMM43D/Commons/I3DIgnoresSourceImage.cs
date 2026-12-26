using YMM43D.Plugin;

namespace YMM43D.Commons
{
    public interface I3DIgnoresSourceImage
    {
        bool IgnoresImageOf(I3DProvider solid) => solid is Shape3DSourceBase;
    }
}

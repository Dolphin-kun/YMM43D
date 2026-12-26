using Vortice.Direct3D11;
using Vortice.Mathematics;

namespace FrameImpact3D
{
    internal static class ImpactViewport
    {
        public static Viewport Of(ID3D11DeviceContext context)
        {
            var viewports = new Viewport[1];

            if (context.RSGetViewports() > 0)
                context.RSGetViewports(viewports);

            return viewports[0];
        }
    }
}

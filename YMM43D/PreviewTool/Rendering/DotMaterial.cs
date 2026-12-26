using Vortice.Direct3D11;
using YMM43D.Graphics.Materials;

namespace YMM43D.PreviewTool.Rendering
{
    internal sealed class DotMaterial(ID3D11Device device) : ShaderMaterial(device, typeof(DotMaterial).Assembly, "DotVertex", "DotPixel");
}

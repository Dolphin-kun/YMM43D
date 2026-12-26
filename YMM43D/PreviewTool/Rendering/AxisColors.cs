using Vortice.Mathematics;

namespace YMM43D.PreviewTool.Rendering
{
    internal static class AxisColors
    {
        public static readonly Color4 X = new(1f, 0.25f, 0.3f, 1f);
        public static readonly Color4 Y = new(0.4f, 0.9f, 0.3f, 1f);
        public static readonly Color4 Z = new(0.3f, 0.55f, 1f, 1f);

        public static Color4 Of(int axis) => axis switch
        {
            0 => X,
            1 => Y,
            _ => Z,
        };
    }
}

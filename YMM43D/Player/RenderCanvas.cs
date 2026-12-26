using Vortice.Direct3D11;
using YMM43D.Graphics;

namespace YMM43D.Player
{
    internal sealed class RenderCanvas(ID3D11Device device, int width, int height) : IDisposable
    {
        private readonly ToneMapper toneMapper = new();
        private readonly FocusBlur focusBlur = new();
        private readonly AmbientOcclusion ambientOcclusion = new();

        private DepthLayer? depth;

        public int Width => width;

        public int Height => height;

        public int LastUsed { get; set; }

        public DepthLayer Depth => depth ??= new DepthLayer(device, width, height);

        public ToneMapper ToneMapper
        {
            get
            {
                toneMapper.Prepare(device, width, height);
                return toneMapper;
            }
        }

        public FocusBlur FocusBlur
        {
            get
            {
                focusBlur.Prepare(device, width, height);
                return focusBlur;
            }
        }

        public AmbientOcclusion AmbientOcclusion
        {
            get
            {
                ambientOcclusion.Prepare(device, width, height);
                return ambientOcclusion;
            }
        }

        public void Dispose()
        {
            ambientOcclusion.Dispose();
            focusBlur.Dispose();
            toneMapper.Dispose();
            depth?.Dispose();
        }
    }
}

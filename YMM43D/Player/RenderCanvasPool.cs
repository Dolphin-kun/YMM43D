using Vortice.Direct3D11;
using YMM43D.Graphics;

namespace YMM43D.Player
{
    internal sealed class RenderCanvasPool(ID3D11Device device) : IDisposable
    {
        private const int IdleUses = 256;
        private const int MostWaste = 2;

        private static readonly DeviceResourceCache<RenderCanvasPool> shared = new(device => new RenderCanvasPool(device));

        private readonly List<RenderCanvas> canvases = [];
        private int uses;

        public static RenderCanvasPool For(ID3D11Device device) => shared.Get(device);

        public RenderCanvas Take(int width, int height)
        {
            uses++;

            foreach (var idle in canvases.Where(c => uses - c.LastUsed > IdleUses).ToArray())
            {
                canvases.Remove(idle);
                idle.Dispose();
            }

            var canvas = canvases
                .Where(c => c.Width >= width && c.Height >= height && (long)c.Width * c.Height <= (long)width * height * MostWaste)
                .MaxBy(c => (long)c.Width * c.Height);

            if (canvas is null)
                canvas = new RenderCanvas(device, width, height);
            else
                canvases.Remove(canvas);

            canvas.LastUsed = uses;

            return canvas;
        }

        public void Return(RenderCanvas canvas) => canvases.Add(canvas);

        public void Dispose()
        {
            foreach (var canvas in canvases)
                canvas.Dispose();

            canvases.Clear();
        }
    }
}

using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace YMM43D.Graphics.Models
{
    public static class ModelImageDecoder
    {
        public static ModelImage Decode(byte[] data)
        {
            try
            {
                using var stream = new MemoryStream(data, writable: false);

                return DecodeKnown(stream);
            }
            catch (Exception error) when (error is NotSupportedException or FileFormatException)
            {
                return TgaImage.Decode(data) ?? throw new NotSupportedException("画像の形式に対応していません。", error);
            }
        }

        public static ModelImage DecodeFile(string path) => Decode(File.ReadAllBytes(path));

        private static ModelImage DecodeKnown(Stream stream)
        {
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);

            var frame = decoder.Frames[0];
            var converted = new FormatConvertedBitmap(frame, PixelFormats.Pbgra32, null, 0);

            var width = converted.PixelWidth;
            var height = converted.PixelHeight;
            var pixels = new byte[width * height * 4];

            converted.CopyPixels(pixels, width * 4, 0);

            return new ModelImage(width, height, pixels);
        }
    }
}

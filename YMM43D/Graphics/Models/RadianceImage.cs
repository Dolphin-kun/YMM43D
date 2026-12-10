using System.IO;
using System.Text;

namespace YMM43D.Graphics.Models
{
    public sealed record RadianceImage(int Width, int Height, Half[] Pixels)
    {
        private const int MaxWidth = 4096;
        private const float MaxLevel = 65000f;

        public static bool IsRadiance(string? path) => string.Equals(Path.GetExtension(path), ".hdr", StringComparison.OrdinalIgnoreCase);

        public static RadianceImage Decode(byte[] data)
        {
            var at = 0;
            var line = ReadLine(data, ref at);

            if (!line.StartsWith("#?", StringComparison.Ordinal))
                throw new InvalidDataException("HDR の画像ではありません。");

            while ((line = ReadLine(data, ref at)).Length > 0)
            {
                if (line.StartsWith("FORMAT=", StringComparison.Ordinal) && line != "FORMAT=32-bit_rle_rgbe")
                    throw new NotSupportedException("この HDR の色の形式には対応していません。");
            }

            var size = ReadLine(data, ref at).Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (size.Length != 4 || size[2] != "+X" || (size[0] != "-Y" && size[0] != "+Y"))
                throw new NotSupportedException("この HDR の並び順には対応していません。");

            var height = int.Parse(size[1]);
            var width = int.Parse(size[3]);
            var flipped = size[0] == "+Y";

            if (width <= 0 || height <= 0)
                throw new InvalidDataException("HDR の大きさが正しくありません。");

            var step = (width + MaxWidth - 1) / MaxWidth;
            var wide = Math.Max(1, width / step);
            var tall = Math.Max(1, height / step);
            var rgbe = new byte[width * 4];
            var sums = new float[wide * tall * 3];

            for (var row = 0; row < height; row++)
            {
                ReadRow(data, ref at, rgbe, width);

                var y = (flipped ? height - 1 - row : row) / step;

                if (y >= tall)
                    continue;

                for (var x = 0; x < wide * step; x++)
                {
                    var exponent = rgbe[x * 4 + 3];

                    if (exponent == 0)
                        continue;

                    var scale = MathF.ScaleB(1f, exponent - 136);
                    var target = (y * wide + x / step) * 3;

                    sums[target] += rgbe[x * 4] * scale;
                    sums[target + 1] += rgbe[x * 4 + 1] * scale;
                    sums[target + 2] += rgbe[x * 4 + 2] * scale;
                }
            }

            var share = 1f / (step * step);
            var pixels = new Half[wide * tall * 4];

            for (var i = 0; i < wide * tall; i++)
            {
                pixels[i * 4] = (Half)MathF.Min(sums[i * 3] * share, MaxLevel);
                pixels[i * 4 + 1] = (Half)MathF.Min(sums[i * 3 + 1] * share, MaxLevel);
                pixels[i * 4 + 2] = (Half)MathF.Min(sums[i * 3 + 2] * share, MaxLevel);
                pixels[i * 4 + 3] = (Half)1f;
            }

            return new RadianceImage(wide, tall, pixels);
        }

        private static void ReadRow(byte[] data, ref int at, byte[] rgbe, int width)
        {
            if (at + 4 > data.Length)
                throw new EndOfStreamException("HDR の画像が途中で切れています。");

            var packed = width is >= 8 and < 32768
                && data[at] == 2
                && data[at + 1] == 2
                && (data[at + 2] << 8 | data[at + 3]) == width;

            if (!packed)
            {
                if (at + width * 4 > data.Length)
                    throw new EndOfStreamException("HDR の画像が途中で切れています。");

                Array.Copy(data, at, rgbe, 0, width * 4);
                at += width * 4;
                return;
            }

            at += 4;

            for (var channel = 0; channel < 4; channel++)
            {
                var x = 0;

                while (x < width)
                {
                    if (at >= data.Length)
                        throw new EndOfStreamException("HDR の画像が途中で切れています。");

                    int count = data[at++];

                    if (count > 128)
                    {
                        count -= 128;

                        if (count > width - x || at >= data.Length)
                            throw new InvalidDataException("HDR の画像が壊れています。");

                        var value = data[at++];

                        for (var i = 0; i < count; i++)
                            rgbe[(x++) * 4 + channel] = value;
                    }
                    else
                    {
                        if (count == 0 || count > width - x || at + count > data.Length)
                            throw new InvalidDataException("HDR の画像が壊れています。");

                        for (var i = 0; i < count; i++)
                            rgbe[(x++) * 4 + channel] = data[at++];
                    }
                }
            }
        }

        private static string ReadLine(byte[] data, ref int at)
        {
            var start = at;

            while (at < data.Length && data[at] != (byte)'\n')
                at++;

            var line = Encoding.ASCII.GetString(data, start, at - start).TrimEnd('\r');

            if (at < data.Length)
                at++;

            return line;
        }
    }
}

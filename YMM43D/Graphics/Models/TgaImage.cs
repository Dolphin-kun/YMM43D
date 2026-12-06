namespace YMM43D.Graphics.Models
{
    internal static class TgaImage
    {
        private const int HeaderSize = 18;

        public static ModelImage? Decode(byte[] data)
        {
            if (data.Length < HeaderSize)
                return null;

            var idLength = data[0];
            var mapType = data[1];
            var kind = data[2];
            var mapFirst = Word(data, 3);
            var mapLength = Word(data, 5);
            var mapBits = data[7];
            var width = Word(data, 12);
            var height = Word(data, 14);
            var bits = data[16];
            var descriptor = data[17];

            var packed = kind >= 9;
            var basic = packed ? kind - 8 : kind;

            if (width == 0 || height == 0 || mapType > 1 || !Supported(basic, bits, mapType, mapBits))
                return null;

            var at = HeaderSize + idLength;
            uint[] palette = [];

            if (mapType == 1)
            {
                var entry = (mapBits + 7) / 8;

                if (at + mapLength * entry > data.Length)
                    return null;

                palette = new uint[mapFirst + mapLength];

                for (var i = 0; i < mapLength; i++)
                    palette[mapFirst + i] = Color(data, at + i * entry, mapBits);

                at += mapLength * entry;
            }

            var size = (bits + 7) / 8;
            var colors = new uint[width * height];
            var filled = 0;

            while (filled < colors.Length)
            {
                if (!packed)
                {
                    if (at + size > data.Length)
                        return null;

                    colors[filled++] = Pixel(data, at, basic, bits, palette);
                    at += size;
                    continue;
                }

                if (at >= data.Length)
                    return null;

                var header = data[at++];
                var count = Math.Min((header & 0x7F) + 1, colors.Length - filled);

                if (at + size * ((header & 0x80) != 0 ? 1 : count) > data.Length)
                    return null;

                if ((header & 0x80) != 0)
                {
                    var color = Pixel(data, at, basic, bits, palette);

                    at += size;

                    for (var i = 0; i < count; i++)
                        colors[filled++] = color;
                }
                else
                {
                    for (var i = 0; i < count; i++)
                    {
                        colors[filled++] = Pixel(data, at, basic, bits, palette);
                        at += size;
                    }
                }
            }

            if (colors.All(color => color >> 24 == 0))
            {
                for (var i = 0; i < colors.Length; i++)
                    colors[i] |= 0xFF000000;
            }

            var fromTop = (descriptor & 0x20) != 0;
            var fromRight = (descriptor & 0x10) != 0;
            var pixels = new byte[width * height * 4];

            for (var y = 0; y < height; y++)
            {
                var row = fromTop ? y : height - 1 - y;

                for (var x = 0; x < width; x++)
                {
                    var color = colors[y * width + (fromRight ? width - 1 - x : x)];
                    var alpha = color >> 24;
                    var to = (row * width + x) * 4;

                    pixels[to] = Premultiplied(color & 0xFF, alpha);
                    pixels[to + 1] = Premultiplied((color >> 8) & 0xFF, alpha);
                    pixels[to + 2] = Premultiplied((color >> 16) & 0xFF, alpha);
                    pixels[to + 3] = (byte)alpha;
                }
            }

            return new ModelImage(width, height, pixels);
        }

        private static bool Supported(int basic, int bits, int mapType, int mapBits) => basic switch
        {
            1 => mapType == 1 && bits is 8 or 16 && mapBits is 15 or 16 or 24 or 32,
            2 => bits is 15 or 16 or 24 or 32,
            3 => bits is 8 or 16,
            _ => false,
        };

        private static uint Pixel(byte[] data, int at, int basic, int bits, uint[] palette)
        {
            switch (basic)
            {
                case 1:
                    var index = bits == 8 ? data[at] : Word(data, at);
                    return index < palette.Length ? palette[index] : 0u;

                case 3:
                    uint gray = data[at];
                    uint alpha = bits == 16 ? data[at + 1] : 0xFFu;
                    return alpha << 24 | gray << 16 | gray << 8 | gray;

                default:
                    return Color(data, at, bits);
            }
        }

        private static uint Color(byte[] data, int at, int bits)
        {
            if (bits is 15 or 16)
            {
                var value = Word(data, at);
                var alpha = bits == 15 || (value & 0x8000) != 0 ? 0xFFu : 0u;

                return alpha << 24 | Expand(value >> 10) << 16 | Expand(value >> 5) << 8 | Expand(value);
            }

            var blue = (uint)data[at];
            var green = (uint)data[at + 1];
            var red = (uint)data[at + 2];
            var opacity = bits == 32 ? data[at + 3] : 0xFFu;

            return opacity << 24 | red << 16 | green << 8 | blue;
        }

        private static uint Expand(int value)
        {
            var five = (uint)(value & 0x1F);

            return five << 3 | five >> 2;
        }

        private static byte Premultiplied(uint channel, uint alpha) => (byte)((channel * alpha + 127) / 255);

        private static int Word(byte[] data, int at) => data[at] | data[at + 1] << 8;
    }
}

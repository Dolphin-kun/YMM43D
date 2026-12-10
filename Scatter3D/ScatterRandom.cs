namespace Scatter3D
{
    internal static class ScatterRandom
    {
        public static float Unit(int seed, int index, int channel)
        {
            var hash = Mix((uint)seed);

            hash = Mix(hash ^ (uint)index);
            hash = Mix(hash ^ (uint)channel);

            return (hash >> 8) / 16777216f;
        }

        public static float Signed(int seed, int index, int channel) => Unit(seed, index, channel) * 2f - 1f;

        private static uint Mix(uint value)
        {
            value ^= value >> 16;
            value *= 0x7FEB352Du;
            value ^= value >> 15;
            value *= 0x846CA68Bu;
            value ^= value >> 16;

            return value;
        }
    }
}

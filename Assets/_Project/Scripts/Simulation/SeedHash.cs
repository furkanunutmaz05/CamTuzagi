public static class SeedHash
{
    public static int Combine(int a, int b)
    {
        unchecked
        {
            uint h = Mix((uint)a) ^ (Mix((uint)b) + 0x9E3779B9u + ((uint)a << 6) + ((uint)a >> 2));
            return (int)(Mix(h) & 0x7FFFFFFF);
        }
    }

    private static uint Mix(uint x)
    {
        unchecked
        {
            x ^= x >> 16;
            x *= 0x7FEB352Du;
            x ^= x >> 15;
            x *= 0x846CA68Bu;
            x ^= x >> 16;
            return x;
        }
    }
}

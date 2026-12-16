namespace GameKit.Core
{
    /// <summary>
    /// Mulberry32 PRNG, bit-for-bit identical to the JavaScript (Math.imul) and Godot versions.
    /// Seeded runs in Unity, .NET, Godot, and browsers draw the exact same numbers in the exact same order.
    /// </summary>
    public sealed class Mulberry32
    {
        public uint State;

        public Mulberry32(long seed)
        {
            State = unchecked((uint)seed);
        }

        public Mulberry32(uint seed)
        {
            State = seed;
        }

        public static uint Imul(uint x, uint y)
        {
            return unchecked(x * y);
        }

        public double Next()
        {
            State = unchecked(State + 0x6D2B79F5u);
            uint t = Imul(State ^ (State >> 15), State | 1u);
            t = unchecked(t + Imul(t ^ (t >> 7), t | 61u)) ^ t;
            return (double)(t ^ (t >> 14)) / 4294967296.0;
        }
    }
}

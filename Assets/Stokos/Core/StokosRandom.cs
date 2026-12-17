namespace Stokos.Core
{
    /// <summary>
    /// Small allocation-free PRNG (xorshift32) with the semantics of Pd's [random N]:
    /// an integer in [0, N-1], and 0 when N &lt; 1. Deterministic for a given seed.
    /// </summary>
    public struct StokosRandom
    {
        uint _state;

        public StokosRandom(uint seed) => _state = seed == 0 ? 0x9E3779B9u : seed;

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary>Uniform in [0, 1).</summary>
        public double NextDouble() => (NextUInt() >> 8) * (1.0 / 16777216.0);

        /// <summary>Pd [random n]: integer in [0, n-1] (n is truncated); 0 if n &lt; 1.</summary>
        public int PdRandom(double n)
        {
            int range = n >= int.MaxValue ? int.MaxValue : (int)n;
            if (range < 1) return 0;
            return (int)(NextDouble() * range);
        }
    }
}

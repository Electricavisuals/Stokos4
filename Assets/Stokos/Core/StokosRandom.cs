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

        /// <summary>
        /// Mixes two numbers into a well-spread seed (murmur3 finalizer), e.g. the session seed and
        /// a module number: close inputs give unrelated outputs, so no two modules share a sequence.
        /// </summary>
        public static uint Mix(uint a, uint b)
        {
            uint h = a ^ (b * 0x9E3779B9u);
            h ^= h >> 16;
            h *= 0x85EBCA6Bu;
            h ^= h >> 13;
            h *= 0xC2B2AE35u;
            h ^= h >> 16;
            return h;
        }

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

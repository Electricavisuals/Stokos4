using System.Threading;

namespace Stokos.Core
{
    /// <summary>
    /// The Stokos-4 sound engine: four <see cref="StokosModule"/>s mixed to mono.
    /// Pure C# (no UnityEngine). The host calls <see cref="Process"/> from its audio callback;
    /// parameters are set on the modules from any thread.
    /// </summary>
    public sealed class StokosEngine
    {
        public const int ModuleCount = 4;

        readonly StokosModule[] _modules = new StokosModule[ModuleCount];
        double _sampleRate;
        int _resetRequested;
        int _resetDone;
        long _pendingSeed;

        public StokosEngine(double sampleRate, uint seed)
        {
            for (int i = 0; i < ModuleCount; i++) _modules[i] = new StokosModule(i + 1);
            _sampleRate = sampleRate;
            ApplyReset(seed);
        }

        public double SampleRate => _sampleRate;

        /// <summary>Module 1..4.</summary>
        public StokosModule Module(int number) => _modules[number - 1];

        /// <summary>
        /// Restarts every sequence with a new seed (the BANG). Thread-safe: applied by the
        /// audio thread at the start of the next <see cref="Process"/> call.
        /// </summary>
        public void RequestReset(uint seed)
        {
            Interlocked.Exchange(ref _pendingSeed, seed);
            Interlocked.Increment(ref _resetRequested);
        }

        void ApplyReset(uint seed)
        {
            for (int i = 0; i < ModuleCount; i++)
                _modules[i].Reset(_sampleRate, seed * 2654435761u + (uint)(i + 1) * 40503u);
        }

        /// <summary>
        /// Audio thread: fills an interleaved buffer (any channel count) with the mono mix.
        /// The buffer's previous content is replaced. No allocations.
        /// </summary>
        public void Process(float[] interleaved, int channels)
        {
            int requested = Volatile.Read(ref _resetRequested);
            if (requested != _resetDone)
            {
                _resetDone = requested;
                ApplyReset((uint)Interlocked.Read(ref _pendingSeed));
            }

            if (channels < 1) channels = 1;
            var m1 = _modules[0];
            var m2 = _modules[1];
            var m3 = _modules[2];
            var m4 = _modules[3];
            int n = interleaved.Length;
            for (int i = 0; i + channels <= n; i += channels)
            {
                float s = m1.Step(null);
                s += m2.Step(m1);
                s += m3.Step(m1);
                s += m4.Step(m1);
                for (int c = 0; c < channels; c++) interleaved[i + c] = s;
            }
        }
    }
}

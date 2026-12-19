using System;
using System.Threading;

namespace Stokos.Core
{
    /// <summary>
    /// The Stokos-4 sound engine: four <see cref="StokosModule"/>s (the four jacks on the back),
    /// routed to 1, 2 or 4 speakers (<see cref="OutputSettings"/>), with a reverb per speaker,
    /// then mapped to the device channels. Quad on a device with fewer than four channels is
    /// rendered binaurally (<see cref="Binaural"/>), for headphones.
    /// Pure C# (no UnityEngine). The host calls <see cref="Process"/> from its audio callback;
    /// parameters are set on the modules and on <see cref="Output"/> from any thread.
    /// </summary>
    public sealed class StokosEngine
    {
        public const int ModuleCount = 4;
        public const int MaxSpeakers = 4;

        /// <summary>Highest sample rate the reverb buffers are sized for.</summary>
        public const double MaxSampleRate = 192000;

        static readonly int[] Spread = { 0, 23, 11, 37 };

        readonly StokosModule[] _modules = new StokosModule[ModuleCount];
        readonly ReverbChannel[] _reverb = new ReverbChannel[MaxSpeakers];
        readonly float[] _speaker = new float[MaxSpeakers];
        readonly float[] _moduleOut = new float[ModuleCount];
        readonly Binaural _binaural;
        bool _binauralActive;
        readonly double _sampleRate;
        int _resetRequested;
        int _resetDone;
        long _pendingSeed;
        ReverbType _appliedReverb = (ReverbType)(-1);

        public OutputSettings Output { get; } = new OutputSettings();

        /// <summary>
        /// Nonlinear mixer, as heard on the real machine (Docs/maquina-real.md §7): the voices that
        /// share a speaker go through a soft saturation, tanh(g·x)/g, so they intermodulate (a note f
        /// beside a louder tone d gives 2d − f, 2f − d…). Unity gain for quiet signals.
        /// </summary>
        public volatile bool Intermodulation;

        /// <summary>Saturation drive g: the cubic term is g²/3 (≈ -20 dB of 2d − f with two voices at full level). PROVISIONAL.</summary>
        public const float IntermodulationDrive = 4f;

        public StokosEngine(double sampleRate, uint seed)
        {
            _sampleRate = sampleRate > 0 ? Math.Min(sampleRate, MaxSampleRate) : 48000;
            for (int i = 0; i < ModuleCount; i++) _modules[i] = new StokosModule(i + 1);
            for (int i = 0; i < ModuleCount; i++) _modules[i].Bank = _modules;
            for (int i = 0; i < MaxSpeakers; i++)
            {
                _reverb[i] = new ReverbChannel(Math.Max(_sampleRate, 48000), 40);
                _reverb[i].Configure(_sampleRate, Spread[i]);
            }
            _binaural = new Binaural(_sampleRate);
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
            // Every module has its own sequences, even with identical controls: Stokos = chance.
            for (int i = 0; i < ModuleCount; i++)
                _modules[i].Reset(_sampleRate, StokosRandom.Mix(seed, (uint)(i + 1)));
        }

        void UpdateReverb()
        {
            var type = Output.Reverb;
            if (type == _appliedReverb) return;
            _appliedReverb = type;
            var preset = ReverbPreset.Of(type);
            for (int i = 0; i < MaxSpeakers; i++) _reverb[i].SetPreset(preset, _sampleRate);
        }

        /// <summary>
        /// Audio thread: fills an interleaved buffer for the device's channel count.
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
            UpdateReverb();

            if (channels < 1) channels = 1;
            var output = Output;
            var mode = output.Mode;
            int speakers = (int)mode;
            int r1 = output.RouteOf(mode, 1), r2 = output.RouteOf(mode, 2);
            int r3 = output.RouteOf(mode, 3), r4 = output.RouteOf(mode, 4);
            float amount = output.ReverbAmount;
            amount = amount < 0f ? 0f : amount > 1f ? 1f : amount;
            float dry = 1f - 0.4f * amount;
            float wet = amount * 1.5f;
            bool reverbOn = amount > 0.0001f;
            bool saturate = Intermodulation;
            const float g = IntermodulationDrive;

            var m1 = _modules[0];
            var m2 = _modules[1];
            var m3 = _modules[2];
            var m4 = _modules[3];
            var sp = _speaker;
            int n = interleaved.Length;
            for (int i = 0; i + channels <= n; i += channels)
            {
                float a = m1.Step(null);
                float b = m2.Step(m1);
                float c = m3.Step(m1);
                float d = m4.Step(m1);

                sp[0] = sp[1] = sp[2] = sp[3] = 0f;
                sp[r1] += a;
                sp[r2] += b;
                sp[r3] += c;
                sp[r4] += d;

                for (int s = 0; s < speakers; s++)
                {
                    float x = sp[s];
                    if (saturate) x = (float)Math.Tanh(g * x) * (1f / g);
                    // The reverb keeps running when off, so its tail fades instead of cutting.
                    float rv = _reverb[s].Process(reverbOn ? x : 0f);
                    sp[s] = x * dry + rv * wet;
                }

                WriteFrame(interleaved, i, channels, mode);
            }
        }

        /// <summary>Maps the logical speakers to the device channels (down-mixing when there are fewer).</summary>
        void WriteFrame(float[] buf, int i, int channels, OutputMode mode)
        {
            var sp = _speaker;
            for (int ch = 0; ch < channels; ch++) buf[i + ch] = 0f;
            bool binaural = mode == OutputMode.Quad && channels >= 2 && channels < 4;
            if (!binaural) _binauralActive = false;

            if (channels == 1)
            {
                buf[i] = sp[0] + sp[1] + sp[2] + sp[3];
                return;
            }

            switch (mode)
            {
                case OutputMode.Mono:
                    buf[i] = buf[i + 1] = sp[0];
                    break;
                case OutputMode.Stereo:
                    buf[i] = sp[0];
                    buf[i + 1] = sp[1];
                    break;
                default: // quad: FL, FR, RL, RR
                    if (channels >= 6)
                    {
                        // 5.1 / 7.1 order: FL, FR, C, LFE, RL, RR, ...
                        buf[i] = sp[0];
                        buf[i + 1] = sp[1];
                        buf[i + 4] = sp[2];
                        buf[i + 5] = sp[3];
                    }
                    else if (channels >= 4)
                    {
                        buf[i] = sp[0];
                        buf[i + 1] = sp[1];
                        buf[i + 2] = sp[2];
                        buf[i + 3] = sp[3];
                    }
                    else
                    {
                        // Headphones: the four speakers placed around the head.
                        if (!_binauralActive)
                        {
                            _binaural.Reset();
                            _binauralActive = true;
                        }
                        _binaural.Process(sp[0], sp[1], sp[2], sp[3], out float l, out float r);
                        buf[i] = l;
                        buf[i + 1] = r;
                        return;
                    }
                    break;
            }
        }
    }
}

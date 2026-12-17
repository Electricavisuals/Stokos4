using System;

namespace Stokos.Core
{
    /// <summary>Reverb characters offered on the configuration page.</summary>
    public enum ReverbType
    {
        Room = 0,
        Hall = 1,
        Plate = 2,
        Cathedral = 3,
    }

    /// <summary>Parameters of a <see cref="ReverbType"/>.</summary>
    public readonly struct ReverbPreset
    {
        public readonly float RoomSize;   // 0..1 (decay)
        public readonly float Damping;    // 0..1 (high-frequency loss)
        public readonly float PreDelayMs;

        public ReverbPreset(float roomSize, float damping, float preDelayMs)
        {
            RoomSize = roomSize;
            Damping = damping;
            PreDelayMs = preDelayMs;
        }

        public static ReverbPreset Of(ReverbType type)
        {
            switch (type)
            {
                case ReverbType.Hall: return new ReverbPreset(0.84f, 0.35f, 22f);
                case ReverbType.Plate: return new ReverbPreset(0.74f, 0.12f, 2f);
                case ReverbType.Cathedral: return new ReverbPreset(0.95f, 0.28f, 45f);
                default: return new ReverbPreset(0.55f, 0.5f, 6f);
            }
        }
    }

    /// <summary>
    /// One channel of a Freeverb-style reverb (Jezar Wakefield's public-domain design):
    /// pre-delay, 8 parallel damped comb filters and 4 series all-pass filters.
    /// Buffers are allocated once for the largest sample rate; <see cref="Configure"/> and
    /// <see cref="Process"/> never allocate. Channels get different <c>spread</c> values to decorrelate.
    /// </summary>
    public sealed class ReverbChannel
    {
        static readonly int[] CombTuning = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
        static readonly int[] AllpassTuning = { 556, 441, 341, 225 };
        const double TuningRate = 44100.0;
        const float FixedGain = 0.015f;
        const float ScaleDamp = 0.4f, ScaleRoom = 0.28f, OffsetRoom = 0.7f;
        const float AllpassFeedback = 0.5f;
        const float MaxPreDelayMs = 100f;

        readonly float[][] _comb = new float[8][];
        readonly int[] _combLen = new int[8];
        readonly int[] _combPos = new int[8];
        readonly float[] _combStore = new float[8];
        readonly float[][] _allpass = new float[4][];
        readonly int[] _allpassLen = new int[4];
        readonly int[] _allpassPos = new int[4];
        readonly float[] _pre;
        int _preLen, _prePos;
        float _feedback, _damp1, _damp2;

        public ReverbChannel(double maxSampleRate, int maxSpread)
        {
            double k = maxSampleRate / TuningRate;
            for (int i = 0; i < 8; i++) _comb[i] = new float[(int)((CombTuning[i] + maxSpread) * k) + 2];
            for (int i = 0; i < 4; i++) _allpass[i] = new float[(int)((AllpassTuning[i] + maxSpread) * k) + 2];
            _pre = new float[(int)(MaxPreDelayMs * 0.001 * maxSampleRate) + 2];
        }

        /// <summary>Sets lengths for a sample rate (not above the one given to the constructor) and clears the state.</summary>
        public void Configure(double sampleRate, int spread)
        {
            double k = sampleRate / TuningRate;
            for (int i = 0; i < 8; i++)
            {
                _combLen[i] = Math.Max(1, Math.Min(_comb[i].Length, (int)((CombTuning[i] + spread) * k)));
                _combPos[i] = 0;
                _combStore[i] = 0f;
                Array.Clear(_comb[i], 0, _comb[i].Length);
            }
            for (int i = 0; i < 4; i++)
            {
                _allpassLen[i] = Math.Max(1, Math.Min(_allpass[i].Length, (int)((AllpassTuning[i] + spread) * k)));
                _allpassPos[i] = 0;
                Array.Clear(_allpass[i], 0, _allpass[i].Length);
            }
            Array.Clear(_pre, 0, _pre.Length);
            _prePos = 0;
        }

        public void SetPreset(ReverbPreset p, double sampleRate)
        {
            _feedback = p.RoomSize * ScaleRoom + OffsetRoom;
            _damp1 = p.Damping * ScaleDamp;
            _damp2 = 1f - _damp1;
            _preLen = Math.Max(1, Math.Min(_pre.Length, (int)(p.PreDelayMs * 0.001 * sampleRate) + 1));
            if (_prePos >= _preLen) _prePos = 0;
        }

        /// <summary>Returns the wet signal for one input sample.</summary>
        public float Process(float input)
        {
            // Pre-delay.
            float x = _pre[_prePos];
            _pre[_prePos] = input;
            if (++_prePos >= _preLen) _prePos = 0;
            x *= FixedGain;

            float acc = 0f;
            for (int i = 0; i < 8; i++)
            {
                var buf = _comb[i];
                int p = _combPos[i];
                float y = buf[p];
                _combStore[i] = y * _damp2 + _combStore[i] * _damp1;
                buf[p] = x + _combStore[i] * _feedback;
                if (++p >= _combLen[i]) p = 0;
                _combPos[i] = p;
                acc += y;
            }
            for (int i = 0; i < 4; i++)
            {
                var buf = _allpass[i];
                int p = _allpassPos[i];
                float b = buf[p];
                float y = -acc + b;
                buf[p] = acc + b * AllpassFeedback;
                if (++p >= _allpassLen[i]) p = 0;
                _allpassPos[i] = p;
                acc = y;
            }
            // Flush denormals.
            return acc > -1e-15f && acc < 1e-15f ? 0f : acc;
        }
    }
}

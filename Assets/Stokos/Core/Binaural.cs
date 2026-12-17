using System;

namespace Stokos.Core
{
    /// <summary>
    /// Renders the four quad speakers (FL, FR, RL, RR) for headphones: virtual speakers around
    /// the listener's head, so a 2-channel device still gives the surround image.
    ///
    /// Per speaker and ear, a spherical-head model:
    /// - interaural time difference (Woodworth / Brown-Duda delay, about 0.65 ms at most),
    /// - head shadow: the Brown-Duda one-pole/one-zero filter, which boosts the near ear's highs
    ///   and darkens the far ear's,
    /// - for the rear speakers a gentle high cut (the pinna shades sound from behind),
    /// - one early reflection per speaker, which helps the sound sit outside the head.
    /// Positions follow the ITU layout: front at +-30 degrees, rear at +-110 degrees.
    /// Pure C#, no allocations in <see cref="Process"/>.
    /// </summary>
    public sealed class Binaural
    {
        public const int Speakers = 4;
        static readonly double[] AzimuthDeg = { -30, 30, -110, 110 };   // FL, FR, RL, RR; + is right

        const double HeadRadius = 0.0875;   // m
        const double SpeedOfSound = 343.0;  // m/s
        const double ReflectionMs = 9.0;    // first reflection after the direct sound
        const float ReflectionGain = 0.22f;
        const float OutputGain = 0.72f;     // keeps the sum of four speakers in range

        readonly float[][] _line = new float[Speakers][];
        readonly int _mask;
        int _write;

        // Per speaker, per ear (0 = left, 1 = right).
        readonly float[,] _delay = new float[Speakers, 2];
        readonly float[,] _reflDelay = new float[Speakers, 2];
        readonly float[,] _b0 = new float[Speakers, 2], _b1 = new float[Speakers, 2], _a1 = new float[Speakers, 2];
        readonly float[,] _x1 = new float[Speakers, 2], _y1 = new float[Speakers, 2];
        readonly float[] _rearCut = new float[Speakers];   // amount of high cut, 0 for the front
        readonly float[,] _lp = new float[Speakers, 2];
        readonly float _lpCoef;

        public Binaural(double sampleRate)
        {
            double fs = sampleRate > 0 ? sampleRate : 48000;
            int need = (int)Math.Ceiling(fs * (ReflectionMs + 4.0) / 1000.0) + 8;
            int size = 1;
            while (size < need) size <<= 1;
            _mask = size - 1;
            for (int s = 0; s < Speakers; s++) _line[s] = new float[size];

            double w0 = SpeedOfSound / HeadRadius;            // Brown-Duda corner, rad/s
            double k = 2 * fs;                                // bilinear transform
            for (int s = 0; s < Speakers; s++)
            {
                double az = AzimuthDeg[s] * Math.PI / 180.0;
                for (int ear = 0; ear < 2; ear++)
                {
                    // Angle between the source and the ear's axis (ears at -90 and +90 degrees).
                    double earAz = ear == 0 ? -Math.PI / 2 : Math.PI / 2;
                    double theta = Math.Abs(Wrap(az - earAz));

                    // Time of arrival relative to a point at the head centre, shifted to be >= 0.
                    double tau = theta < Math.PI / 2
                        ? HeadRadius / SpeedOfSound * (1 - Math.Cos(theta))
                        : HeadRadius / SpeedOfSound * (1 + theta - Math.PI / 2);
                    _delay[s, ear] = (float)(tau * fs);

                    // The reflection comes from a wall on the same side, so it reaches both ears with
                    // a smaller time difference and arrives later; rear ones a little later than front.
                    _reflDelay[s, ear] = (float)((ReflectionMs / 1000.0 + (s >> 1) * 0.0017 + tau * 0.5) * fs);

                    // Head shadow: H(s) = (1 + a*s/(2w0)) / (1 + s/(2w0)),
                    // a = 1.05 + 0.95 cos(theta * 180/150)  (Brown & Duda 1998).
                    double alpha = 1.05 + 0.95 * Math.Cos(theta * 180.0 / 150.0);
                    double t = 1.0 / (2 * w0);
                    double a0 = 1 + t * k;
                    _b0[s, ear] = (float)((1 + alpha * t * k) / a0);
                    _b1[s, ear] = (float)((1 - alpha * t * k) / a0);
                    _a1[s, ear] = (float)((1 - t * k) / a0);
                }
                _rearCut[s] = Math.Abs(AzimuthDeg[s]) > 90 ? 0.45f : 0f;
            }
            _lpCoef = (float)(1 - Math.Exp(-2 * Math.PI * 4500.0 / fs));
        }

        static double Wrap(double a)
        {
            while (a > Math.PI) a -= 2 * Math.PI;
            while (a < -Math.PI) a += 2 * Math.PI;
            return a;
        }

        /// <summary>Clears the delay lines and filters (silence).</summary>
        public void Reset()
        {
            for (int s = 0; s < Speakers; s++)
            {
                Array.Clear(_line[s], 0, _line[s].Length);
                for (int ear = 0; ear < 2; ear++) _x1[s, ear] = _y1[s, ear] = _lp[s, ear] = 0f;
            }
        }

        float Read(int s, float delay)
        {
            float pos = _write - delay;
            int i = (int)Math.Floor(pos);
            float f = pos - i;
            var line = _line[s];
            return line[i & _mask] * (1 - f) + line[(i - 1) & _mask] * f;
        }

        /// <summary>One frame: the four speaker signals in, the two ear signals out.</summary>
        public void Process(float fl, float fr, float rl, float rr, out float left, out float right)
        {
            _write = (_write + 1) & _mask;
            _line[0][_write] = fl;
            _line[1][_write] = fr;
            _line[2][_write] = rl;
            _line[3][_write] = rr;

            float l = 0f, r = 0f;
            for (int s = 0; s < Speakers; s++)
            {
                for (int ear = 0; ear < 2; ear++)
                {
                    float x = Read(s, _delay[s, ear]);
                    // head shadow (first order IIR)
                    float y = _b0[s, ear] * x + _b1[s, ear] * _x1[s, ear] - _a1[s, ear] * _y1[s, ear];
                    _x1[s, ear] = x;
                    _y1[s, ear] = y;
                    // pinna shading of the rear speakers: blend towards a low-passed copy
                    float cut = _rearCut[s];
                    if (cut > 0f)
                    {
                        _lp[s, ear] += _lpCoef * (y - _lp[s, ear]);
                        y += cut * (_lp[s, ear] - y);
                    }
                    y += ReflectionGain * Read(s, _reflDelay[s, ear]);
                    if (ear == 0) l += y; else r += y;
                }
            }
            left = l * OutputGain;
            right = r * OutputGain;
        }
    }
}

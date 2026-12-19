using System;

namespace Stokos.Core
{
    /// <summary>Oscillator shape of a module.</summary>
    public enum Waveform
    {
        Sine = 0,
        Triangle = 1,
        Square = 2,
    }

    /// <summary>Timing model of a module (see <see cref="StokosModule.Timing"/>).</summary>
    public enum TimingModel
    {
        /// <summary>As the Pd patch (2015): pitch metro + loop of uniform silences and notes.</summary>
        Patch = 0,
        /// <summary>As the real 1974 machine (Docs/maquina-real.md §5): a clock and a random decision per tick.</summary>
        Machine1974 = 1,
    }

    /// <summary>
    /// One of the four voices of the Stokos-4. Pitch, in both timing models: a band is chosen with
    /// probabilities given by the 10 band weights (roulette) and a random frequency inside it; the
    /// range of the 10 log bands comes from the centre and width faders. x = clock / divider.
    /// Timing, <see cref="TimingModel.Patch"/> (stokos4.pd, Docs/patch-analysis.md):
    /// - pitch: a metro with random period random(100·x) ms;
    /// - gate: an endless loop of silences (val3 + random(val3·val5))·x ms and
    ///   notes (val4 + random(val4·val6))·x ms, with 1 ms ramps.
    /// Timing, <see cref="TimingModel.Machine1974"/> (detected in the recordings of the real machine):
    /// - a clock ticks every <see cref="TickMsPerX"/>·x ms; at each tick, with a probability that
    ///   depends on the module's phrase state, a new sound starts: a new pitch and an attack;
    /// - phrase states (<see cref="Phrase"/>): loose notes (probability <see cref="TickProbability"/>),
    ///   rest (none) and burst (<see cref="BurstProbability"/>); <see cref="Singularity"/> sets how often
    ///   the module leaves the loose state, so that clusters and silences come now and then, not always;
    /// - the envelope rises in <see cref="AttackSeconds"/> and decays to -40 dB in <see cref="Relaxation"/> seconds.
    /// Parameters are written from the main thread (plain/volatile fields, benign races);
    /// <see cref="Step"/> runs on the audio thread and never allocates.
    /// </summary>
    public sealed class StokosModule
    {
        public const int BandCount = 10;
        public const double MinFrequency = 45.0;
        public const double MaxFrequency = 5000.0;

        const double GateRampSeconds = 0.001;
        const double MuteRampSeconds = 0.010;
        const double MinDurationMs = 1.0;

        public int Number { get; }

        /// <summary>Output gain of the module (patch: 15/127 for modules 1-2, 20/127 for 3-4).</summary>
        public float Volume { get; }

        // ---------- parameters (main thread writes) ----------
        /// <summary>Probability weight of each band, 0 (low) .. 9 (high), each 0..1.</summary>
        public readonly float[] Weights = new float[BandCount];
        /// <summary>Range centre, 0..1 (patch: fc = 45 + c·4955 Hz, linear).</summary>
        public volatile float Center = 0.5f;
        /// <summary>Range width, 0..1 (patch: half width = w·4955/2 Hz).</summary>
        public volatile float Width = 0.5f;
        /// <summary>Module clock "Reloj" (time multiplier before the divider).</summary>
        public volatile float Clock = 7f;
        /// <summary>Clock divider: 1 (slow) or 10 / 20 (fast).</summary>
        public volatile float Divider = 1f;
        public volatile float SilenceMin = 10f, NoteMin = 900f, SilenceVar = 2f, NoteVar = 9f;
        public volatile int Shape = (int)Waveform.Sine;
        /// <summary><see cref="TimingModel"/> as int.</summary>
        public volatile int Timing = (int)TimingModel.Patch;
        /// <summary>1974 timing: probability of a new sound at each clock tick, 0..1.</summary>
        public volatile float TickProbability = 0.25f;
        /// <summary>1974 timing: envelope relaxation, seconds to fall to -40 dB.</summary>
        public volatile float Relaxation = 0.3f;
        /// <summary>
        /// 1974 timing: 0 = every tick is the same coin (memoryless, as measured in recording 03);
        /// 1 = the module often goes into rests and bursts (recording 02: IOI CV ≈ 2, far burstier
        /// than a coin). PROVISIONAL default, no panel control yet.
        /// </summary>
        public volatile float Singularity = 0.5f;

        /// <summary>1974 timing: phrase state of a module.</summary>
        public enum Phrase { Loose = 0, Rest = 1, Burst = 2 }

        /// <summary>
        /// 1974 timing: tick period per unit of x. 50·x ms: a burst runs at the speed of the patch's
        /// pitch changes (mean 50·x ms), loose notes come every 1/p ticks. PROVISIONAL (recording 03
        /// had 27.2 ms ticks).
        /// </summary>
        public const double TickMsPerX = 50.0;
        /// <summary>Probability of a sound per tick inside a burst.</summary>
        public const double BurstProbability = 0.85;
        /// <summary>Loose state, per tick and at full <see cref="Singularity"/>: chance to start a burst / a rest.</summary>
        public const double BurstStart = 1.0 / 12, RestStart = 1.0 / 10;
        /// <summary>Per tick: chance to end a burst (mean 4 ticks) / a rest (mean 12 ticks).</summary>
        public const double BurstEnd = 1.0 / 4, RestEnd = 1.0 / 12;
        public const double MinTickMs = 2.0;
        public const double AttackSeconds = 0.002;
        /// <summary>Module audible (mute toggle on).</summary>
        public volatile bool Enabled;
        /// <summary>Take pitch changes and gate from module 1 (modules 2-4 only).</summary>
        public volatile bool FollowLeader;

        // ---------- audio state ----------
        StokosRandom _rng;
        double _sampleRate = 48000;
        double _phase;
        double _frequency = 220;
        double _pitchLeft;   // samples until the next pitch tick
        double _gateLeft;    // samples until the next gate change
        bool _gateOpen;
        float _gateLevel, _muteLevel;
        float _gateStep, _muteStep;
        // 1974 timing
        int _appliedTiming = -1;
        double _tickLeft;    // samples until the next clock tick
        float _env, _attackStep, _decay = 1f;
        bool _attacking;
        Phrase _phrase;

        /// <summary>1974 timing: current phrase state (for tests and display).</summary>
        public Phrase CurrentPhrase => _phrase;

        /// <summary>Set during <see cref="Step"/> when this module changed pitch / gate (read by followers).</summary>
        public bool PitchTicked { get; private set; }
        public bool GateOpen => _gateOpen;

        public StokosModule(int number)
        {
            Number = number;
            Volume = number <= 2 ? 15f / 127f : 20f / 127f;
            for (int i = 0; i < BandCount; i++) Weights[i] = 0.5f;
        }

        public double Frequency => _frequency;

        /// <summary>Applies the time values of a rotary preset (not the clock: the caller decides).</summary>
        public void SetPreset(TimePreset p)
        {
            SilenceMin = (float)p.SilenceMin;
            NoteMin = (float)p.NoteMin;
            SilenceVar = (float)p.SilenceVar;
            NoteVar = (float)p.NoteVar;
        }

        /// <summary>Audio thread: prepare for a sample rate and restart the sequences with a seed.</summary>
        public void Reset(double sampleRate, uint seed)
        {
            _sampleRate = sampleRate > 0 ? sampleRate : 48000;
            _rng = new StokosRandom(seed);
            _gateStep = (float)(1.0 / (GateRampSeconds * _sampleRate));
            _muteStep = (float)(1.0 / (MuteRampSeconds * _sampleRate));
            _gateOpen = false;
            _gateLevel = 0f;
            _phase = 0;
            _pitchLeft = 0;           // choose a pitch right away
            _gateLeft = SilenceSamples();
            _attackStep = (float)(1.0 / (AttackSeconds * _sampleRate));
            _env = 0f;
            _attacking = false;
            _tickLeft = 1;            // first tick on the first sample
            _phrase = Phrase.Loose;
        }

        double TimeMultiplier
        {
            get
            {
                float d = Divider;
                return Clock / (d > 0 ? d : 1f);
            }
        }

        double MsToSamples(double ms) => Math.Max(MinDurationMs, ms) * 0.001 * _sampleRate;

        double SilenceSamples()
        {
            double v3 = SilenceMin;
            return MsToSamples((v3 + _rng.PdRandom(v3 * SilenceVar)) * TimeMultiplier);
        }

        double NoteSamples()
        {
            double v4 = NoteMin;
            return MsToSamples((v4 + _rng.PdRandom(v4 * NoteVar)) * TimeMultiplier);
        }

        double PitchPeriodSamples() => MsToSamples(_rng.PdRandom(Math.Floor(100.0 * TimeMultiplier)));

        double TickSamples() => Math.Max(MinTickMs, TickMsPerX * TimeMultiplier) * 0.001 * _sampleRate;

        /// <summary>
        /// 1974 timing, at each clock tick: moves the phrase state (a Markov chain driven by
        /// <see cref="Singularity"/>), then tosses the coin of the state. True = a new sound.
        /// </summary>
        bool Tick()
        {
            double s = Clamp01(Singularity);
            double r = _rng.NextDouble();
            switch (_phrase)
            {
                case Phrase.Loose:
                    if (r < s * BurstStart) _phrase = Phrase.Burst;
                    else if (r < s * (BurstStart + RestStart)) _phrase = Phrase.Rest;
                    break;
                case Phrase.Burst:
                    // a burst ends in a rest half of the times: a cluster, then silence
                    if (r < BurstEnd) _phrase = r < BurstEnd * 0.5 ? Phrase.Rest : Phrase.Loose;
                    break;
                default:
                    if (r < RestEnd) _phrase = Phrase.Loose;
                    break;
            }
            double p = _phrase == Phrase.Burst ? BurstProbability : _phrase == Phrase.Rest ? 0.0 : TickProbability;
            return _rng.NextDouble() < p;
        }

        /// <summary>1974 timing: a new sound (attack from the current level, the decay set from <see cref="Relaxation"/>).</summary>
        void Attack()
        {
            _attacking = true;
            double r = Math.Max(0.005, Relaxation);
            _decay = (float)Math.Exp(Math.Log(0.01) / (r * _sampleRate));
        }

        /// <summary>Picks a new frequency: band by weighted roulette, then uniform inside the band.</summary>
        void NewPitch()
        {
            double sum = 0;
            for (int i = 0; i < BandCount; i++) sum += Math.Max(0f, Weights[i]);
            if (sum <= 0) return; // all weights at zero: keep the note (as the patch)

            double u = _rng.NextDouble() * sum;
            int band = BandCount - 1;
            double acc = 0;
            for (int i = 0; i < BandCount; i++)
            {
                acc += Math.Max(0f, Weights[i]);
                if (u < acc) { band = i; break; }
            }

            double span = MaxFrequency - MinFrequency;
            double fc = MinFrequency + Clamp01(Center) * span;
            double hw = Clamp01(Width) * span * 0.5;
            double hi = Clamp(fc + hw, MinFrequency, MaxFrequency);
            double lo = Clamp(fc - hw, MinFrequency, MaxFrequency);
            double ratio = Math.Pow(hi / lo, 1.0 / BandCount);
            double e0 = lo * Math.Pow(ratio, band);
            double e1 = e0 * ratio;
            _frequency = e0 + _rng.NextDouble() * (e1 - e0);
        }

        /// <summary>
        /// Audio thread: advances one sample and returns the module's output.
        /// <paramref name="leader"/> is module 1 (already stepped this sample), or null for module 1 itself.
        /// </summary>
        public float Step(StokosModule leader)
        {
            bool follow = leader != null && FollowLeader;
            PitchTicked = false;

            int timing = Timing;
            if (timing != _appliedTiming)
            {
                _appliedTiming = timing;
                _tickLeft = 1;
            }

            if (timing == (int)TimingModel.Machine1974)
            {
                if (follow)
                {
                    if (leader.PitchTicked) { NewPitch(); Attack(); PitchTicked = true; }
                }
                else if (--_tickLeft <= 0)
                {
                    _tickLeft += TickSamples();
                    if (_tickLeft < 1) _tickLeft = 1;
                    if (Tick()) { NewPitch(); Attack(); PitchTicked = true; }
                }
                if (_attacking)
                {
                    _env += _attackStep;
                    if (_env >= 1f) { _env = 1f; _attacking = false; }
                }
                else
                {
                    _env *= _decay;
                    if (_env < 1e-5f) _env = 0f;
                }
                _gateLevel = _env;
            }
            else if (follow)
            {
                if (leader.PitchTicked) { NewPitch(); PitchTicked = true; }
                _gateOpen = leader.GateOpen;
            }
            else
            {
                if (--_pitchLeft <= 0)
                {
                    NewPitch();
                    PitchTicked = true;
                    _pitchLeft += PitchPeriodSamples();
                    if (_pitchLeft < 1) _pitchLeft = 1;
                }
                if (--_gateLeft <= 0)
                {
                    _gateOpen = !_gateOpen;
                    _gateLeft += _gateOpen ? NoteSamples() : SilenceSamples();
                    if (_gateLeft < 1) _gateLeft = 1;
                }
            }

            if (timing != (int)TimingModel.Machine1974)
                _gateLevel = Approach(_gateLevel, _gateOpen ? 1f : 0f, _gateStep);
            _muteLevel = Approach(_muteLevel, Enabled ? 1f : 0f, _muteStep);

            double dt = _frequency / _sampleRate;
            _phase += dt;
            if (_phase >= 1) _phase -= Math.Floor(_phase);

            float level = _gateLevel * _muteLevel;
            if (level <= 0f) return 0f;
            return (float)Oscillator(_phase, dt) * level * Volume;
        }

        double Oscillator(double t, double dt)
        {
            switch ((Waveform)Shape)
            {
                case Waveform.Triangle:
                    return 4.0 * Math.Abs(t - 0.5) - 1.0;
                case Waveform.Square:
                {
                    // ±0.5 as in the patch, band-limited with PolyBLEP.
                    double y = t < 0.5 ? 1.0 : -1.0;
                    y += PolyBlep(t, dt);
                    double t2 = t + 0.5;
                    if (t2 >= 1) t2 -= 1;
                    y -= PolyBlep(t2, dt);
                    return 0.5 * y;
                }
                default:
                    return Math.Sin(2.0 * Math.PI * t);
            }
        }

        static double PolyBlep(double t, double dt)
        {
            if (dt <= 0) return 0;
            if (t < dt) { t /= dt; return t + t - t * t - 1.0; }
            if (t > 1.0 - dt) { t = (t - 1.0) / dt; return t * t + t + t + 1.0; }
            return 0;
        }

        static float Approach(float v, float target, float step)
        {
            if (v < target) return Math.Min(target, v + step);
            if (v > target) return Math.Max(target, v - step);
            return v;
        }

        static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
        static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;
    }
}

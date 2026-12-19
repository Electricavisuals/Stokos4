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

    /// <summary>Pitch model of a module (see <see cref="StokosModule.Pitch"/>).</summary>
    public enum PitchModel
    {
        /// <summary>As the Pd patch: 10 log bands, a band by weighted roulette, uniform in Hz inside it.</summary>
        Patch = 0,
        /// <summary>
        /// As the real 1974 machine (Docs/maquina-real.md §7): a linear-in-Hz oscillator driven by a
        /// sampled voltage, random or a slow unsynchronised triangle.
        /// </summary>
        Machine1974 = 1,
    }

    /// <summary>
    /// One of the four voices of the Stokos-4. x = clock / divider.
    /// Timing (detected in the recordings of the real machine, Docs/maquina-real.md §5-6; the Pd
    /// patch's metro and note/silence loop were dropped on 2026-12-19, git tag engine-patch):
    /// - a clock ticks every <see cref="TickMsPerX"/>·x ms; at each tick, with a probability that
    ///   depends on the module's phrase state, a new sound starts: a new pitch and an attack;
    /// - phrase states (<see cref="Phrase"/>): loose notes (probability <see cref="TickProbability"/>),
    ///   rest (none) and burst (<see cref="BurstProbability"/>); <see cref="Singularity"/> sets how often
    ///   the module leaves the loose state, so that clusters and silences come now and then, not always;
    /// - the envelope rises in <see cref="AttackSeconds"/> and decays to -40 dB in <see cref="Relaxation"/> seconds.
    /// Pitch, at each new sound, by <see cref="Pitch"/>: the range [lo, hi] comes from the centre and
    /// width faders, the 10 band weights shape the probabilities (see <see cref="PitchModel"/>).
    /// Parameters are written from the main thread (plain/volatile fields, benign races);
    /// <see cref="Step"/> runs on the audio thread and never allocates.
    /// </summary>
    public sealed class StokosModule
    {
        public const int BandCount = 10;
        public const double MinFrequency = 45.0;
        public const double MaxFrequency = 5000.0;

        const double MuteRampSeconds = 0.010;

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
        /// <summary>Clock divider: 1 (slow) or <see cref="FastDivider"/> (fast).</summary>
        public volatile float Divider = 1f;
        /// <summary>1974 slow/fast switch: the clock capacitor goes from 5 µF to 27 nF (Docs/esquemes-1974.md).</summary>
        public const float FastDivider = 185f;
        public volatile int Shape = (int)Waveform.Sine;
        /// <summary><see cref="PitchModel"/> as int.</summary>
        public volatile int Pitch = (int)PitchModel.Patch;
        /// <summary>
        /// 1974 pitch: share of sounds whose voltage is the slow triangle (a sweep: scales up and
        /// down in equal Hz steps) instead of a random value. PROVISIONAL default, no panel control yet.
        /// </summary>
        public volatile float Periodicity = 0.35f;
        /// <summary>
        /// 1974 pitch: period of the slow triangle in clock ticks, drawn at each reset between these
        /// (not a whole number, so the sweep slides against the clock as on the real machine).
        /// </summary>
        public const double SweepTicksMin = 5.0, SweepTicksMax = 21.0;
        /// <summary>Probability of a new sound at each clock tick in the loose state, 0..1.</summary>
        public volatile float TickProbability = 0.25f;
        /// <summary>Envelope relaxation, seconds to fall to -40 dB.</summary>
        public volatile float Relaxation = 0.3f;
        /// <summary>
        /// 0 = every tick is the same coin (memoryless, as measured in recording 03);
        /// 1 = the module often goes into rests and bursts (recording 02: IOI CV ≈ 2, far burstier
        /// than a coin). PROVISIONAL default, no panel control yet.
        /// </summary>
        public volatile float Singularity = 0.5f;

        /// <summary>Phrase state of a module.</summary>
        public enum Phrase { Loose = 0, Rest = 1, Burst = 2 }

        /// <summary>
        /// Tick period per unit of x. 50·x ms: a burst runs at the speed of the patch's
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
        /// <summary>Shortest tick: the 1974 fast clock reaches ~0.2 ms (UJT with 27 nF), audio rate.</summary>
        public const double MinTickMs = 0.2;
        public const double AttackSeconds = 0.002;

        /// <summary>
        /// Patch pitch only: how much a new note cuts the one still ringing, 0..1. With 0 the pitch
        /// jumps at full level and close notes blur into a slide (legato); with a we first dip the
        /// level to (1 − a) of itself in <see cref="DipSeconds"/>, change the pitch down there and
        /// attack. The 1974 model keeps the machine's legato (its envelope attacks from where it is).
        /// PROVISIONAL default, by ear (Albert 2026-12-19: "massa slide").
        /// </summary>
        public volatile float Articulation = 0.7f;
        public const double DipSeconds = 0.004;
        /// <summary>Module audible (mute toggle on).</summary>
        public volatile bool Enabled;
        /// <summary>Sound when module 1 sounds, instead of the own clock (modules 2-4 only).</summary>
        public volatile bool FollowLeader;

        // ---------- audio state ----------
        StokosRandom _rng;
        double _sampleRate = 48000;
        double _phase;
        double _frequency = 220;
        float _muteLevel, _muteStep;
        double _tickLeft;    // samples until the next clock tick
        double _sweepPhase, _sweepTicks = 13.0; // slow triangle (1974 pitch)
        float _env, _attackStep, _decay = 1f;
        bool _attacking;
        int _dipLeft;        // samples left in the dip before a pending note
        float _dipFactor = 1f;
        Phrase _phrase;

        /// <summary>Current phrase state (for tests and display).</summary>
        public Phrase CurrentPhrase => _phrase;

        /// <summary>Set during <see cref="Step"/> when this module starts a sound (read by followers).</summary>
        public bool PitchTicked { get; private set; }

        public StokosModule(int number)
        {
            Number = number;
            Volume = number <= 2 ? 15f / 127f : 20f / 127f;
            for (int i = 0; i < BandCount; i++) Weights[i] = 0.5f;
        }

        public double Frequency => _frequency;
        /// <summary>Envelope level, 0..1 (before the mute ramp).</summary>
        public float Envelope => _env;

        /// <summary>Audio thread: prepare for a sample rate and restart the sequences with a seed.</summary>
        public void Reset(double sampleRate, uint seed)
        {
            _sampleRate = sampleRate > 0 ? sampleRate : 48000;
            _rng = new StokosRandom(seed);
            _muteStep = (float)(1.0 / (MuteRampSeconds * _sampleRate));
            _phase = 0;
            _sweepTicks = SweepTicksMin + _rng.NextDouble() * (SweepTicksMax - SweepTicksMin);
            _sweepPhase = _rng.NextDouble();
            _attackStep = (float)(1.0 / (AttackSeconds * _sampleRate));
            _env = 0f;
            _attacking = false;
            _dipLeft = 0;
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

        double TickSamples() => Math.Max(MinTickMs, TickMsPerX * TimeMultiplier) * 0.001 * _sampleRate;

        /// <summary>
        /// At each clock tick: moves the phrase state (a Markov chain driven by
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

        /// <summary>A new sound (attack from the current level, the decay set from <see cref="Relaxation"/>).</summary>
        void Attack()
        {
            _attacking = true;
            double r = Math.Max(0.005, Relaxation);
            _decay = (float)Math.Exp(Math.Log(0.01) / (r * _sampleRate));
        }

        /// <summary>
        /// Picks a new frequency in the range of the centre and width faders. All weights at zero:
        /// keep the note (as the patch).
        /// Patch: a band by weighted roulette over 10 log bands, uniform in Hz inside it.
        /// 1974: a "voltage" u in 0..1, either random or the slow triangle (<see cref="Periodicity"/>),
        /// is bent by the band weights (10 equal slices of the voltage, each as likely as its weight:
        /// the inverse of their cumulative distribution) and drives a linear-in-Hz oscillator,
        /// f = lo + v·(hi − lo). Equal voltage steps are equal Hz steps: never a tempered scale.
        /// </summary>
        void NewPitch()
        {
            double sum = 0;
            for (int i = 0; i < BandCount; i++) sum += Math.Max(0f, Weights[i]);
            if (sum <= 0) return;

            double span = MaxFrequency - MinFrequency;
            double fc = MinFrequency + Clamp01(Center) * span;
            double hw = Clamp01(Width) * span * 0.5;
            double hi = Clamp(fc + hw, MinFrequency, MaxFrequency);
            double lo = Clamp(fc - hw, MinFrequency, MaxFrequency);

            bool machine = Pitch == (int)PitchModel.Machine1974;
            double u = machine && _rng.NextDouble() < Periodicity ? SweepVoltage() : _rng.NextDouble();
            u *= sum;
            int band = -1;
            double acc = 0, frac = 1;
            for (int i = 0; i < BandCount; i++)
            {
                double w = Math.Max(0f, Weights[i]);
                if (u < acc + w) { band = i; frac = (u - acc) / w; break; }
                acc += w;
            }
            if (band < 0) // u at the very top: the top of the highest weighted band
                for (band = BandCount - 1; band > 0 && Weights[band] <= 0f; band--) { }

            if (machine)
            {
                double v = (band + Clamp01(frac)) / BandCount;
                _frequency = lo + v * (hi - lo);
                return;
            }

            double ratio = Math.Pow(hi / lo, 1.0 / BandCount);
            double e0 = lo * Math.Pow(ratio, band);
            double e1 = e0 * ratio;
            _frequency = e0 + _rng.NextDouble() * (e1 - e0);
        }

        /// <summary>
        /// A new note: at once, or after a dip of the ringing one (<see cref="Articulation"/>, patch
        /// pitch only). The dip lasts at most half a tick; a note arriving during a dip ends it.
        /// </summary>
        void Trigger(double tick)
        {
            if (_dipLeft > 0) { _dipLeft = 0; NewPitch(); Attack(); return; }
            float a = Articulation;
            int samples = (int)Math.Min(DipSeconds * _sampleRate, tick * 0.5);
            if (Pitch != (int)PitchModel.Patch || a <= 0f || _env < 0.02f || samples < 2)
            {
                NewPitch();
                Attack();
                return;
            }
            float target = Math.Max(1e-4f, _env * (1f - Math.Min(a, 1f)));
            _dipFactor = (float)Math.Pow(target / _env, 1.0 / samples);
            _dipLeft = samples;
            _attacking = false;
        }

        /// <summary>The slow triangle, 0..1 (its phase runs on the audio clock, see <see cref="Step"/>).</summary>
        double SweepVoltage() => _sweepPhase < 0.5 ? 2.0 * _sweepPhase : 2.0 - 2.0 * _sweepPhase;

        /// <summary>
        /// Audio thread: advances one sample and returns the module's output.
        /// <paramref name="leader"/> is module 1 (already stepped this sample), or null for module 1 itself.
        /// </summary>
        public float Step(StokosModule leader)
        {
            bool follow = leader != null && FollowLeader;
            PitchTicked = false;

            double tick = TickSamples();
            _sweepPhase += 1.0 / (_sweepTicks * tick);
            if (_sweepPhase >= 1) _sweepPhase -= Math.Floor(_sweepPhase);

            if (follow)
            {
                if (leader.PitchTicked) { Trigger(tick); PitchTicked = true; }
            }
            else if (--_tickLeft <= 0)
            {
                _tickLeft += tick;
                if (_tickLeft < 1) _tickLeft = 1;
                if (Tick()) { Trigger(tick); PitchTicked = true; }
            }
            if (_dipLeft > 0)
            {
                _env *= _dipFactor;
                if (--_dipLeft == 0) { NewPitch(); Attack(); }
            }
            else if (_attacking)
            {
                _env += _attackStep;
                if (_env >= 1f) { _env = 1f; _attacking = false; }
            }
            else
            {
                _env *= _decay;
                if (_env < 1e-5f) _env = 0f;
            }
            _muteLevel = Approach(_muteLevel, Enabled ? 1f : 0f, _muteStep);

            double dt = _frequency / _sampleRate;
            _phase += dt;
            if (_phase >= 1) _phase -= Math.Floor(_phase);

            float level = _env * _muteLevel;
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

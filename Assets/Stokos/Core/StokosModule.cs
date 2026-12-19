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
        // 0 was the Pd patch's model (10 log bands by weighted roulette), removed on 2026-12-19.
        /// <summary>
        /// "ALTURES 1974", the first reading of the recordings (Docs/maquina-real.md §7): a
        /// linear-in-Hz oscillator driven by a sampled voltage, random or a slow unsynchronised
        /// triangle, bent by the band weights.
        /// </summary>
        Machine1974 = 1,
        /// <summary>
        /// "ALTURES REAL", the note generator of the schematics (Docs/esquemes-1974.md): a 20-bit
        /// shift register steps once per sound; bits 0..9 switch the 10 faders, whose sum is the
        /// voltage. Sounds in a row share 9 of 10 bits: pitches remember and come back.
        /// </summary>
        Register = 2,
    }

    /// <summary>
    /// One of the four voices of the Stokos-4. x = clock / divider.
    /// Timing (detected in the recordings of the real machine, Docs/maquina-real.md §5-6; the Pd
    /// patch's metro and note/silence loop were dropped on 2026-12-19, git tag engine-patch):
    /// - a clock ticks every <see cref="TickMsPerX"/>·x ms; at each tick, with a probability that
    ///   depends on the module's phrase state, a new sound starts: a new pitch and an attack;
    /// - what makes a sound is the galeta (<see cref="Galeta"/>, as the machine's 12-position switch):
    ///   a density from a 20-bit time register (positions 0-6), the clock of a module (7-10) or the
    ///   sounds of the previous module (11);
    /// - phrase states (<see cref="Phrase"/>, density positions only): loose notes (the galeta decides),
    ///   rest (none) and burst (<see cref="BurstProbability"/>); <see cref="Singularity"/> sets how often
    ///   the module leaves the loose state, so that clusters and silences come now and then, not always;
    /// - the envelope rises in <see cref="AttackSeconds"/> and decays to -40 dB in <see cref="Relaxation"/> seconds.
    /// Pitch, at each new sound, by <see cref="Pitch"/>: the range [lo, hi] comes from the centre and
    /// width faders, the 10 band weights shape it (see <see cref="PitchModel"/>).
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
        public volatile int Pitch = (int)PitchModel.Machine1974;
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
        /// <summary>
        /// The galeta, 0..11 (Docs/esquemes-1974.md §3):
        /// 0-6 = A-G, a sound on 1/8 .. 7/8 of the own clock's ticks: a logic combination of three bits
        /// of the time register, which shifts one place per tick (so ticks in a row are related:
        /// groups and gaps); 7-10 = R1-R4, a sound on every tick of module 1-4's clock;
        /// 11 = KN, a sound with every sound of the previous module (4 for module 1). PROVISIONAL:
        /// which module KN follows and which bits are A, B and C.
        /// </summary>
        public volatile int Galeta = 3;
        public const int GaletaDensities = 7, GaletaFirstClock = 7, GaletaNotes = 11;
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
        /// Register pitch: feedback taps of the 20-bit shift register (bits 20 and 17, x^20 + x^17 + 1,
        /// the longest sequence). PROVISIONAL: the schematics show a 7486 XOR but not which bits.
        /// </summary>
        public const int RegisterBits = 20, RegisterTapA = 19, RegisterTapB = 16;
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
        uint _register;      // 20-bit shift register of the register pitch (never 0)
        uint _timeRegister;  // 20-bit shift register of the galeta densities (never 0)
        Phrase _phrase;

        /// <summary>Current phrase state (for tests and display).</summary>
        public Phrase CurrentPhrase => _phrase;

        /// <summary>Set during <see cref="Step"/> when this module starts a sound (read by followers).</summary>
        public bool PitchTicked { get; private set; }
        /// <summary>True on the samples where the module's own clock ticks.</summary>
        public bool ClockTicked { get; private set; }

        /// <summary>The engine's four modules, for the galeta positions that follow another one (null: alone).</summary>
        public StokosModule[] Bank;

        public StokosModule(int number)
        {
            Number = number;
            Volume = number <= 2 ? 15f / 127f : 20f / 127f;
            for (int i = 0; i < BandCount; i++) Weights[i] = 0.5f;
        }

        public double Frequency => _frequency;
        /// <summary>Envelope level, 0..1 (before the mute ramp).</summary>
        public float Envelope => _env;
        /// <summary>Register pitch: the shift register's bits (bit i switches fader i).</summary>
        public uint Register => _register;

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
            _register = _rng.NextUInt() & ((1u << RegisterBits) - 1);
            if (_register == 0) _register = 1;
            _timeRegister = _rng.NextUInt() & ((1u << RegisterBits) - 1);
            if (_timeRegister == 0) _timeRegister = 1;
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
        /// At each own clock tick, galeta on a density: steps the time register, moves the phrase
        /// state (a Markov chain driven by <see cref="Singularity"/>) and decides. Loose: the galeta's
        /// combination of bits; burst: <see cref="BurstProbability"/>; rest: no sound. True = a new sound.
        /// </summary>
        bool Tick(int density)
        {
            uint feedback = ((_timeRegister >> RegisterTapA) ^ (_timeRegister >> RegisterTapB)) & 1u;
            _timeRegister = ((_timeRegister << 1) | feedback) & ((1u << RegisterBits) - 1);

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
            if (_phrase == Phrase.Burst) return _rng.NextDouble() < BurstProbability;
            if (_phrase == Phrase.Rest) return false;
            return Density(_timeRegister, density);
        }

        /// <summary>The galeta's logic on bits A, B, C (0, 1, 2) of the time register: true on k+1 of 8 patterns.</summary>
        public static bool Density(uint bits, int k)
        {
            bool a = (bits & 1u) != 0, b = (bits & 2u) != 0, c = (bits & 4u) != 0;
            switch (k)
            {
                case 0: return a && b && c;       // A: 1/8
                case 1: return b && c;            // B: 2/8
                case 2: return !(a || (b && c));  // C: 3/8
                case 3: return a;                 // D: 4/8
                case 4: return a || (b && c);     // E: 5/8
                case 5: return !(b && c);         // F: 6/8
                default: return !(a && b && c);   // G: 7/8
            }
        }

        /// <summary>A new sound (attack from the current level, the decay set from <see cref="Relaxation"/>).</summary>
        void Attack()
        {
            _attacking = true;
            double r = Math.Max(0.005, Relaxation);
            _decay = (float)Math.Exp(Math.Log(0.01) / (r * _sampleRate));
        }

        /// <summary>
        /// Picks a new frequency in the range [lo, hi] of the centre and width faders, linear in Hz
        /// (equal voltage steps are equal Hz steps: never a tempered scale). All weights at zero:
        /// keep the note.
        /// 1974: a "voltage" u in 0..1, either random or the slow triangle (<see cref="Periodicity"/>),
        /// is bent by the band weights (10 equal slices of the voltage, each as likely as its weight:
        /// the inverse of their cumulative distribution).
        /// Register: the shift register steps (the new bit is the XOR of two taps) and the voltage is
        /// the sum of the weights whose bit is on, over the sum of all weights.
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

            double v;
            if (Pitch == (int)PitchModel.Register)
            {
                uint feedback = ((_register >> RegisterTapA) ^ (_register >> RegisterTapB)) & 1u;
                _register = ((_register << 1) | feedback) & ((1u << RegisterBits) - 1);
                double on = 0;
                for (int i = 0; i < BandCount; i++)
                    if (((_register >> i) & 1u) != 0) on += Math.Max(0f, Weights[i]);
                v = on / sum;
            }
            else
            {
                double u = (_rng.NextDouble() < Periodicity ? SweepVoltage() : _rng.NextDouble()) * sum;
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
                v = (band + Clamp01(frac)) / BandCount;
            }
            _frequency = lo + v * (hi - lo);
        }

        /// <summary>Module 1..4 of the bank; this one when alone.</summary>
        StokosModule Other(int number) =>
            Bank != null && number >= 1 && number <= Bank.Length && Bank[number - 1] != null ? Bank[number - 1] : this;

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
            ClockTicked = false;

            double tick = TickSamples();
            _sweepPhase += 1.0 / (_sweepTicks * tick);
            if (_sweepPhase >= 1) _sweepPhase -= Math.Floor(_sweepPhase);

            if (--_tickLeft <= 0)
            {
                _tickLeft += tick;
                if (_tickLeft < 1) _tickLeft = 1;
                ClockTicked = true;
            }

            // Another module's flags are from this sample if it was stepped before, else the last one.
            bool sound;
            int g = Galeta;
            if (follow) sound = leader.PitchTicked;
            else if (g >= GaletaNotes) sound = Other(Number == 1 ? 4 : Number - 1).PitchTicked;
            else if (g >= GaletaFirstClock) sound = Other(g - GaletaFirstClock + 1).ClockTicked;
            else sound = ClockTicked && Tick(g < 0 ? 0 : g);
            if (sound) { NewPitch(); Attack(); PitchTicked = true; }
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

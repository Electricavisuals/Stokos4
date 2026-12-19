using System;
using NUnit.Framework;

namespace Stokos.Core.Tests
{
    public sealed class StokosEngineTests
    {
        const int SampleRate = 48000;

        static StokosEngine MakeEngine(uint seed)
        {
            var e = new StokosEngine(SampleRate, seed);
            for (int m = 1; m <= StokosEngine.ModuleCount; m++)
            {
                var mod = e.Module(m);
                mod.Clock = 5f;
                mod.Galeta = StokosModule.GaletaFirstClock + m - 1; // own clock: a sound at every tick (250 ms)...
                mod.Singularity = 0f;
                mod.Relaxation = 2f;       // ...that overlaps the next: always sounding
                mod.Center = 0.3f;
                mod.Width = 0.6f;
                mod.Enabled = true;
                mod.Shape = (m - 1) % 3;
            }
            return e;
        }

        static double Render(StokosEngine e, int seconds, out double peak, out int nonFinite)
        {
            var buf = new float[1024 * 2];
            double sum = 0;
            peak = 0;
            nonFinite = 0;
            for (int b = 0; b < SampleRate * seconds / 1024; b++)
            {
                e.Process(buf, 2);
                foreach (var s in buf)
                {
                    if (float.IsNaN(s) || float.IsInfinity(s)) nonFinite++;
                    peak = Math.Max(peak, Math.Abs(s));
                    sum += s;
                }
            }
            return sum;
        }

        [Test]
        public void OutputIsFiniteAudibleAndBelowFullScale()
        {
            Render(MakeEngine(1), 10, out double peak, out int nonFinite);
            Assert.AreEqual(0, nonFinite);
            Assert.Greater(peak, 0.01, "silent");
            Assert.Less(peak, 1.0, "clipping");
        }

        [Test]
        public void SameSeedGivesSameOutput()
        {
            Assert.AreEqual(Render(MakeEngine(7), 3, out _, out _), Render(MakeEngine(7), 3, out _, out _));
            Assert.AreNotEqual(Render(MakeEngine(7), 3, out _, out _), Render(MakeEngine(8), 3, out _, out _));
        }

        [Test]
        public void FrequencyStaysInsideTheRange()
        {
            var e = MakeEngine(3);
            var m = e.Module(1);
            m.Center = 0.5f;
            m.Width = 0.2f;
            const double S = StokosModule.MaxFrequency - StokosModule.MinFrequency;
            double fc = 45 + 0.5 * S, hw = 0.2 * S / 2;
            var buf = new float[256];
            for (int b = 0; b < 2000; b++)
            {
                e.Process(buf, 1);
                if (b < 10) continue; // first pitch was chosen with the old range
                Assert.That(m.Frequency, Is.InRange(fc - hw - 1e-6, fc + hw + 1e-6));
            }
        }

        [Test]
        public void MutedModulesAreSilent()
        {
            var e = MakeEngine(5);
            for (int m = 1; m <= 4; m++) e.Module(m).Enabled = false;
            Render(e, 2, out double peak, out _);
            Assert.AreEqual(0.0, peak);
        }

        [Test]
        public void ZeroWeightsKeepTheNote()
        {
            var e = MakeEngine(9);
            var m = e.Module(1);
            var buf = new float[512];
            e.Process(buf, 1);
            for (int i = 0; i < StokosModule.BandCount; i++) m.Weights[i] = 0f;
            double f = m.Frequency;
            for (int b = 0; b < 200; b++) e.Process(buf, 1);
            Assert.AreEqual(f, m.Frequency);
        }

        [Test]
        public void ModulesWithTheSameControlsDoNotSoundAlike()
        {
            // Same preset on two modules: each has its own sequences (seed mixed with the module number).
            var e = new StokosEngine(SampleRate, 1234);
            var a = e.Module(1);
            var b = e.Module(2);
            foreach (var m in new[] { a, b })
            {
                m.Clock = 1f;
                m.Galeta = 3; // D: half of the ticks
            }
            int sameTicks = 0, events = 0;
            var fa = new System.Collections.Generic.List<double>();
            var fb = new System.Collections.Generic.List<double>();
            for (int i = 0; i < 400 * 2400; i++)
            {
                a.Step(null);
                b.Step(a); // own clock: FollowLeader is off
                if (a.PitchTicked) { events++; fa.Add(a.Frequency); if (b.PitchTicked) sameTicks++; }
                if (b.PitchTicked) fb.Add(b.Frequency);
            }
            Assert.Less(sameTicks, events * 0.8, "rhythms differ");
            int n = Math.Min(fa.Count, fb.Count), equal = 0;
            for (int i = 0; i < n; i++) if (fa[i] == fb[i]) equal++;
            Assert.Less(equal, n / 10, "pitches differ");
        }

        [Test]
        public void PdRandomMatchesPdSemantics()
        {
            var r = new StokosRandom(42);
            Assert.AreEqual(0, r.PdRandom(0));
            Assert.AreEqual(0, r.PdRandom(0.9));
            for (int i = 0; i < 10000; i++) Assert.That(r.PdRandom(7.9), Is.InRange(0, 6));
        }

        // ---------- 1974 timing ----------

        /// <summary>Module 1 alone in 1974 timing, clock x = 1 (ticks every 50 ms = 2400 samples),
        /// memoryless (no rests or bursts) unless <paramref name="singularity"/> is given.</summary>
        const int OwnClock = StokosModule.GaletaFirstClock; // R1: module 1's own clock, a sound at every tick
        const int Quarter = 1;                              // B: 2/8 of the ticks

        static StokosModule Machine(uint seed, int galeta, float singularity = 0f)
        {
            var e = new StokosEngine(SampleRate, seed);
            var m = e.Module(1);
            m.Singularity = singularity;
            m.Clock = 1f;
            m.Divider = 1f;
            m.Galeta = galeta;
            m.Relaxation = 0.2f;
            m.Enabled = true;
            return m;
        }

        const int TickSamples = 2400;

        [Test]
        public void Machine1974SoundsStartOnClockTicksWithTheirProbability()
        {
            var m = Machine(11, Quarter);
            int ticks = 4000, events = 0;
            for (int i = 0; i < ticks * TickSamples; i++)
            {
                m.Step(null);
                if (!m.PitchTicked) continue;
                events++;
                Assert.AreEqual(0, i % TickSamples, "sound off the clock grid");
            }
            Assert.That(events / (double)ticks, Is.InRange(0.22, 0.28));
        }

        [Test]
        public void FastClockReaches200SoundsASecond()
        {
            int Sounds(float clock, float divider, int samples)
            {
                var m = Machine(15, OwnClock);
                m.Clock = clock;
                m.Divider = divider;
                int n = 0;
                for (int i = 0; i < samples; i++) { m.Step(null); if (m.PitchTicked) n++; }
                return n;
            }
            // x = 4 (knob fully right): 200 ms slow, 5 ms fast = 200 a second, the fastest.
            Assert.AreEqual(5, Sounds(4f, 1f, SampleRate), 1);
            Assert.AreEqual(200, Sounds(4f, StokosModule.FastDivider, SampleRate), 3);
            Assert.AreEqual(200, Sounds(0.01f, StokosModule.FastDivider, SampleRate), 3);
            // Slowest: x = 160, one every 8 s.
            Assert.AreEqual(2, Sounds(160f, 1f, SampleRate * 17), 1);
        }

        [Test]
        public void GaletaOnTheOwnClockSoundsOnEveryTick()
        {
            var m = Machine(12, OwnClock);
            int events = 0;
            for (int i = 0; i < 100 * TickSamples; i++) { m.Step(null); if (m.PitchTicked) events++; }
            Assert.AreEqual(100, events);
        }

        [Test]
        public void GaletaLogicIsTrueOnKPlusOneOfEightPatterns()
        {
            for (int k = 0; k < StokosModule.GaletaDensities; k++)
            {
                int on = 0;
                for (uint bits = 0; bits < 8; bits++) if (StokosModule.Density(bits, k)) on++;
                Assert.AreEqual(k + 1, on, $"position {k}");
            }
        }

        [Test]
        public void GaletaDensitiesGiveKOverEightOfTheTicks()
        {
            for (int k = 0; k < StokosModule.GaletaDensities; k++)
            {
                var m = Machine((uint)(30 + k), k);
                int ticks = 8000, events = 0;
                for (int i = 0; i < ticks * TickSamples; i++) { m.Step(null); if (m.PitchTicked) events++; }
                Assert.That(events / (double)ticks, Is.InRange((k + 1) / 8.0 - 0.03, (k + 1) / 8.0 + 0.03), $"position {k}");
            }
        }

        [Test]
        public void GaletaClockFollowsAnotherModulesClock()
        {
            var e = new StokosEngine(SampleRate, 16);
            var m1 = e.Module(1);
            var m2 = e.Module(2);
            m1.Clock = 1f;
            m2.Clock = 0.37f; // another speed
            m1.Galeta = StokosModule.GaletaFirstClock + 1; // R2
            bool m2TickedBefore = false;
            int events = 0;
            for (int i = 0; i < 100 * TickSamples; i++)
            {
                m1.Step(null);
                m2.Step(m1);
                Assert.AreEqual(m2TickedBefore, m1.PitchTicked, $"sample {i}"); // module 2 steps after module 1
                m2TickedBefore = m2.ClockTicked;
                if (m1.PitchTicked) events++;
            }
            Assert.That(events, Is.InRange(260, 280), "a sound on every tick of module 2 (x = 0.37)");
        }

        [Test]
        public void GaletaNotesFollowThePreviousModule()
        {
            var e = new StokosEngine(SampleRate, 17);
            var m1 = e.Module(1);
            var m2 = e.Module(2);
            m1.Clock = 1f;
            m1.Galeta = Quarter;
            m2.Clock = 3f;
            m2.Galeta = StokosModule.GaletaNotes; // KN: module 1's sounds
            int events = 0;
            for (int i = 0; i < 400 * TickSamples; i++)
            {
                m1.Step(null);
                m2.Step(m1);
                Assert.AreEqual(m1.PitchTicked, m2.PitchTicked, $"sample {i}");
                if (m2.PitchTicked) events++;
            }
            Assert.Greater(events, 50);
        }

        [Test]
        public void Machine1974SoundDecaysWithTheRelaxationTime()
        {
            var m = Machine(14, OwnClock);
            m.Clock = 30f; // ticks every 1.5 s: one sound, then a long decay
            m.Shape = (int)Waveform.Square;
            double early = 0, late = 0;
            for (int i = 0; i < SampleRate; i++)
            {
                float y = Math.Abs(m.Step(null));
                if (i > 0.01 * SampleRate && i < 0.03 * SampleRate) early = Math.Max(early, y);
                if (i > 0.21 * SampleRate && i < 0.23 * SampleRate) late = Math.Max(late, y);
            }
            // -40 dB at 0.2 s: about 1/100 of the early level.
            Assert.That(late / early, Is.InRange(0.005, 0.02));
        }

        [Test]
        public void Machine1974FollowersSoundWithModule1()
        {
            var e = new StokosEngine(SampleRate, 15);
            var m1 = e.Module(1);
            var m2 = e.Module(2);
            foreach (var m in new[] { m1, m2 })
            {
                m.Clock = 1f;
                m.Divider = 1f;
                m.Galeta = 2; // C: 3/8
            }
            m2.FollowLeader = true;
            int events = 0;
            for (int i = 0; i < 200 * TickSamples; i++)
            {
                m1.Step(null);
                m2.Step(m1);
                Assert.AreEqual(m1.PitchTicked, m2.PitchTicked);
                if (m1.PitchTicked) events++;
            }
            Assert.Greater(events, 0);
        }

        /// <summary>Gaps between sounds, in ticks.</summary>
        static double[] TickGaps(StokosModule m, int ticks)
        {
            var gaps = new System.Collections.Generic.List<double>();
            int last = -1;
            for (int i = 0; i < ticks * TickSamples; i++)
            {
                m.Step(null);
                if (!m.PitchTicked) continue;
                int k = i / TickSamples;
                if (last >= 0) gaps.Add(k - last);
                last = k;
            }
            return gaps.ToArray();
        }

        static double Cv(double[] v)
        {
            double mean = 0, var = 0;
            foreach (double x in v) mean += x;
            mean /= v.Length;
            foreach (double x in v) var += (x - mean) * (x - mean);
            return Math.Sqrt(var / v.Length) / mean;
        }

        [Test]
        public void Machine1974SingularityBringsBurstsAndRests()
        {
            // A coin (p = 1/4) would give geometric gaps, CV ≈ 0.87; the galeta's shift register
            // already groups the ticks (CV > 0.95). With singularity the module also alternates rests,
            // loose notes and bursts: still more spread gaps, some very short, some long.
            double plain = Cv(TickGaps(Machine(21, Quarter, 0f), 20000));
            var gaps = TickGaps(Machine(21, Quarter, 1f), 20000);
            double bursty = Cv(gaps);
            Assert.Greater(plain, 0.95, "the register groups the ticks");
            Assert.Greater(bursty, plain + 0.1, $"singularity: {bursty:0.00} vs {plain:0.00}");
            int ones = 0, longs = 0;
            foreach (double g in gaps) { if (g == 1) ones++; if (g >= 16) longs++; }
            Assert.Greater(ones, gaps.Length / 5, "bursts: many sounds on consecutive ticks");
            Assert.Greater(longs, gaps.Length / 50, "rests: some long silences");
        }

        // ---------- 1974 pitch ----------

        /// <summary>Frequencies of the sounds of module 1 (1974 pitch), clock x = 1, a sound at every tick.</summary>
        static System.Collections.Generic.List<double> Pitches(uint seed, float periodicity, int sounds, Action<StokosModule> setup = null)
        {
            var m = Machine(seed, OwnClock);
            m.Periodicity = periodicity;
            m.Center = 0.3f;
            m.Width = 0.4f;
            setup?.Invoke(m);
            var f = new System.Collections.Generic.List<double>();
            while (f.Count < sounds) { m.Step(null); if (m.PitchTicked) f.Add(m.Frequency); }
            return f;
        }

        const double S = StokosModule.MaxFrequency - StokosModule.MinFrequency;
        const double Lo = 45 + 0.3 * S - 0.4 * S / 2, Hi = 45 + 0.3 * S + 0.4 * S / 2;

        [Test]
        public void Machine1974PitchIsUniformInHzInsideTheRange()
        {
            // Linear oscillator, flat weights: as many sounds in the lower half (in Hz) as in the upper.
            var f = Pitches(31, 0f, 4000);
            int low = 0;
            foreach (double x in f) { Assert.That(x, Is.InRange(Lo - 1e-6, Hi + 1e-6)); if (x < (Lo + Hi) / 2) low++; }
            Assert.That(low / (double)f.Count, Is.InRange(0.46, 0.54));
        }

        [Test]
        public void Machine1974WeightsBendTheVoltage()
        {
            // Only the 3rd slice of the voltage: every sound in the 3rd tenth of the range, in Hz.
            var f = Pitches(32, 0.5f, 500, m => { for (int i = 0; i < StokosModule.BandCount; i++) m.Weights[i] = i == 2 ? 1f : 0f; });
            double step = (Hi - Lo) / 10;
            foreach (double x in f) Assert.That(x, Is.InRange(Lo + 2 * step - 1e-6, Lo + 3 * step + 1e-6));
        }

        [Test]
        public void Machine1974SweepGivesEqualHzSteps()
        {
            // Fully periodic: the sampled triangle climbs and falls in equal steps in Hz (never equal
            // ratios), apart from the steps across a turn (two per period of 5..21 ticks).
            var f = Pitches(33, 1f, 200);
            var steps = new System.Collections.Generic.List<double>();
            for (int i = 1; i + 1 < f.Count; i++)
            {
                double a = f[i] - f[i - 1], b = f[i + 1] - f[i];
                if (Math.Sign(a) == Math.Sign(b)) steps.Add(Math.Abs(b));
            }
            steps.Sort();
            Assert.Greater(steps.Count, 100);
            double median = steps[steps.Count / 2];
            int equal = steps.FindAll(d => Math.Abs(d - median) < median * 0.01).Count;
            Assert.Greater(equal, steps.Count * 0.3, "most straight steps are the same in Hz");
            // ...so the ratios are not: no tempered (equal-ratio) scale.
            double r1 = 0, r2 = 0;
            for (int i = 2; i < f.Count; i++)
            {
                double a = f[i - 1] - f[i - 2], b = f[i] - f[i - 1];
                if (a > 0 && b > 0 && Math.Abs(a - b) < a * 0.01) { r1 = f[i - 1] / f[i - 2]; r2 = f[i] / f[i - 1]; break; }
            }
            Assert.Greater(r1, r2 * 1.02);
        }

        [Test]
        public void IntermodulationAddsTheDifferenceTones()
        {
            // Two steady sines, 1000 and 1300 Hz, on one speaker. With intermodulation, energy
            // appears at 2·1000 − 1300 = 700 Hz; without it, there is none.
            double Level(bool im, double hz)
            {
                var e = new StokosEngine(SampleRate, 5);
                e.Intermodulation = im;
                double[] f = { 1000, 1300 };
                for (int k = 1; k <= 2; k++)
                {
                    var m = e.Module(k);
                    m.Enabled = true;
                    m.Clock = 1000f;      // one tick every 50 s: a single sound
                    m.Relaxation = 1000f; // that barely decays
                    m.Galeta = StokosModule.GaletaFirstClock + k - 1; // own clock
                    m.Singularity = 0f;
                    m.Center = (float)((f[k - 1] - 45) / (StokosModule.MaxFrequency - 45));
                    m.Width = 0f;         // range collapsed to the centre: an exact frequency
                }
                var buf = new float[SampleRate];
                e.Process(buf, 1); // mono: both on the same speaker
                // Goertzel over the second half (after the mute ramp)
                double w = 2 * Math.PI * hz / SampleRate, c = 2 * Math.Cos(w), s1 = 0, s2 = 0;
                for (int n = SampleRate / 2; n < SampleRate; n++) { double s0 = buf[n] + c * s1 - s2; s2 = s1; s1 = s0; }
                return Math.Sqrt(s1 * s1 + s2 * s2 - c * s1 * s2) / (SampleRate / 4.0);
            }
            double tone = Level(true, 1000), clean = Level(false, 700), mixed = Level(true, 700);
            Assert.Greater(tone, 0.05);
            Assert.Less(clean, tone * 1e-3);
            Assert.Greater(mixed, tone * 0.01, "2·f1 − f2 at least -40 dB");
        }
    }
}

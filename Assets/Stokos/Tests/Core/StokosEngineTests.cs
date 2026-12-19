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
                mod.SetPreset(TimePresets.Get(m, 1));
                mod.Clock = 5f;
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
            double fc = 45 + 0.5 * 4955, hw = 0.2 * 4955 / 2;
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
        static StokosModule Machine(uint seed, float probability, float singularity = 0f)
        {
            var e = new StokosEngine(SampleRate, seed);
            var m = e.Module(1);
            m.Timing = (int)TimingModel.Machine1974;
            m.Singularity = singularity;
            m.Clock = 1f;
            m.Divider = 1f;
            m.TickProbability = probability;
            m.Relaxation = 0.2f;
            m.Enabled = true;
            return m;
        }

        const int TickSamples = 2400;

        [Test]
        public void Machine1974SoundsStartOnClockTicksWithTheirProbability()
        {
            var m = Machine(11, 0.25f);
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
        public void Machine1974FullProbabilityIsRegularAndZeroIsSilent()
        {
            var m = Machine(12, 1f);
            int events = 0;
            for (int i = 0; i < 100 * TickSamples; i++) { m.Step(null); if (m.PitchTicked) events++; }
            Assert.AreEqual(100, events);

            m = Machine(13, 0f);
            double peak = 0;
            for (int i = 0; i < 20 * TickSamples; i++) { peak = Math.Max(peak, Math.Abs(m.Step(null))); Assert.IsFalse(m.PitchTicked); }
            Assert.AreEqual(0.0, peak);
        }

        [Test]
        public void Machine1974SoundDecaysWithTheRelaxationTime()
        {
            var m = Machine(14, 1f);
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
                m.Timing = (int)TimingModel.Machine1974;
                m.Clock = 1f;
                m.Divider = 1f;
                m.TickProbability = 0.3f;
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
            // A plain coin (p = 1/4) gives geometric gaps, CV ≈ 0.87. With singularity the module
            // alternates rests, loose notes and bursts: more spread gaps, some very short, some long.
            double plain = Cv(TickGaps(Machine(21, 0.25f, 0f), 20000));
            var gaps = TickGaps(Machine(21, 0.25f, 1f), 20000);
            double bursty = Cv(gaps);
            Assert.That(plain, Is.InRange(0.75, 1.0));
            Assert.Greater(bursty, plain + 0.15);
            int ones = 0, longs = 0;
            foreach (double g in gaps) { if (g == 1) ones++; if (g >= 16) longs++; }
            Assert.Greater(ones, gaps.Length / 5, "bursts: many sounds on consecutive ticks");
            Assert.Greater(longs, gaps.Length / 50, "rests: some long silences");
        }

        [Test]
        public void PresetsHaveTwelvePositionsAndWrap()
        {
            Assert.AreEqual(7, TimePresets.Get(1, 9).Clock);
            Assert.AreEqual(0.1, TimePresets.Get(3, 10).Clock);
            Assert.AreEqual(12, TimePresets.Get(4, 10).Clock);
            Assert.AreEqual(TimePresets.Get(2, 0).Clock, TimePresets.Get(2, 12).Clock);
        }
    }
}

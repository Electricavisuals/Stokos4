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

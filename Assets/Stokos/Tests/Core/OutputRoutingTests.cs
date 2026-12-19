using System;
using NUnit.Framework;

namespace Stokos.Core.Tests
{
    public sealed class OutputRoutingTests
    {
        const int SampleRate = 48000;

        static StokosEngine MakeEngine(params int[] enabledModules)
        {
            var e = new StokosEngine(SampleRate, 777);
            for (int m = 1; m <= StokosEngine.ModuleCount; m++)
            {
                var mod = e.Module(m);
                mod.Clock = 5f;
                mod.Galeta = StokosModule.GaletaFirstClock + m - 1; // own clock: a sound at every tick (250 ms)...
                mod.Singularity = 0f;
                mod.Relaxation = 2f;       // ...that overlaps the next: always sounding
                mod.Center = 0.3f;
                mod.Width = 0.6f;
                mod.Enabled = Array.IndexOf(enabledModules, m) >= 0;
            }
            return e;
        }

        /// <summary>RMS per device channel over a few seconds.</summary>
        static double[] Rms(StokosEngine e, int channels, int seconds = 4)
        {
            var buf = new float[512 * channels];
            var sq = new double[channels];
            long frames = 0;
            for (int b = 0; b < SampleRate * seconds / 512; b++)
            {
                e.Process(buf, channels);
                for (int i = 0; i < buf.Length; i += channels, frames++)
                    for (int c = 0; c < channels; c++)
                    {
                        Assert.IsFalse(float.IsNaN(buf[i + c]) || float.IsInfinity(buf[i + c]));
                        sq[c] += buf[i + c] * buf[i + c];
                    }
            }
            for (int c = 0; c < channels; c++) sq[c] = Math.Sqrt(sq[c] / frames);
            return sq;
        }

        [Test]
        public void MonoIsTheSameOnBothChannels()
        {
            var e = MakeEngine(1, 3);
            e.Output.Mode = OutputMode.Mono;
            var r = Rms(e, 2);
            Assert.Greater(r[0], 0.01);
            Assert.AreEqual(r[0], r[1], 1e-9);
        }

        [Test]
        public void StereoDefaultFollowsTheJacks()
        {
            // Jacks 3 4 | 1 2 from left to right on the back.
            var e = MakeEngine(3);
            e.Output.Mode = OutputMode.Stereo;
            var r = Rms(e, 2);
            Assert.Greater(r[0], 0.01);
            Assert.AreEqual(0, r[1], 1e-9);

            e = MakeEngine(1);
            e.Output.Mode = OutputMode.Stereo;
            r = Rms(e, 2);
            Assert.AreEqual(0, r[0], 1e-9);
            Assert.Greater(r[1], 0.01);
        }

        [Test]
        public void ReroutedModuleMovesToItsSpeaker()
        {
            var e = MakeEngine(2);
            e.Output.Mode = OutputMode.Quad;
            e.Output.SetRoute(2, 3); // rear right
            var r = Rms(e, 4);
            Assert.AreEqual(0, r[0] + r[1] + r[2], 1e-9);
            Assert.Greater(r[3], 0.01);
        }

        [Test]
        public void QuadOnSixChannelsUsesTheSurroundSlots()
        {
            var e = MakeEngine(4);
            e.Output.Mode = OutputMode.Quad;
            e.Output.SetRoute(4, 2); // rear left -> 5.1 channel 4
            var r = Rms(e, 6);
            Assert.Greater(r[4], 0.01);
            Assert.AreEqual(0, r[0] + r[1] + r[2] + r[3] + r[5], 1e-9);
        }

        [Test]
        public void QuadOnTwoChannelsIsBinaural()
        {
            // Rear left on headphones: both ears hear it (head model), the left one louder.
            var e = MakeEngine(2);
            e.Output.Mode = OutputMode.Quad;
            e.Output.SetRoute(2, 2); // rear left
            var r = Rms(e, 2);
            Assert.Greater(r[0], 0.01);
            Assert.Greater(r[1], 0.001);
            Assert.Greater(r[0], r[1] * 1.3);

            e = MakeEngine(2);
            e.Output.Mode = OutputMode.Quad;
            e.Output.SetRoute(2, 1); // front right: at 30 degrees the level difference is smaller
            r = Rms(e, 2);
            Assert.Greater(r[1], r[0] * 1.1);
        }

        [TestCase(ReverbType.Room)]
        [TestCase(ReverbType.Hall)]
        [TestCase(ReverbType.Plate)]
        [TestCase(ReverbType.Cathedral)]
        public void ReverbSpreadsIntoSilentSpeakersOnlyThroughItsOwnChannel(ReverbType type)
        {
            // Reverb is per speaker: a module on the left (module 3 by default) must not leak to the right.
            var e = MakeEngine(3);
            e.Output.Mode = OutputMode.Stereo;
            e.Output.Reverb = type;
            e.Output.ReverbAmount = 1f;
            var r = Rms(e, 2);
            Assert.Greater(r[0], 0.01);
            Assert.AreEqual(0, r[1], 1e-9);
            Assert.Less(r[0], 0.5);
        }

        [Test]
        public void ReverbTailContinuesAfterTheModuleStops()
        {
            var e = MakeEngine(1);
            e.Output.Mode = OutputMode.Mono;
            e.Output.Reverb = ReverbType.Cathedral;
            e.Output.ReverbAmount = 1f;
            Rms(e, 2);
            e.Module(1).Enabled = false;
            var tail = Rms(e, 1, seconds: 1);
            Assert.Greater(tail[0], 1e-4);
        }

        [Test]
        public void SettingsRoundTripAndIgnoreGarbage()
        {
            var o = new OutputSettings { Mode = OutputMode.Quad, Reverb = ReverbType.Plate, ReverbAmount = 0.7f };
            o.SetRoute(2, 3);
            var copy = new OutputSettings();
            copy.Deserialize(o.Serialize());
            Assert.AreEqual(o.Serialize(), copy.Serialize());

            copy.Deserialize("mode=3;reverb=99;amount=abc;routes=2;quad=9,9;junk");
            Assert.AreEqual(OutputMode.Quad, copy.Mode);
            Assert.AreEqual(ReverbType.Plate, copy.Reverb);
            Assert.AreEqual(3, copy.RouteOf(OutputMode.Quad, 2));
        }

        [Test]
        public void OldSavedRoutesGiveWayToTheDefaults()
        {
            var o = new OutputSettings();
            o.Deserialize("mode=2;reverb=0;amount=0.2;stereo=0,0,1,1;quad=0,2,1,3");
            Assert.AreEqual(OutputMode.Stereo, o.Mode);
            for (int m = 1; m <= 4; m++)
            {
                Assert.AreEqual(m <= 2 ? 1 : 0, o.RouteOf(OutputMode.Stereo, m), "stereo, module " + m);
                Assert.AreEqual(new[] { 1, 3, 2, 0 }[m - 1], o.RouteOf(OutputMode.Quad, m), "quad, module " + m);
            }
        }

        [Test]
        public void SetRouteClampsAndIgnoresMono()
        {
            var o = new OutputSettings { Mode = OutputMode.Mono };
            o.SetRoute(1, 3);
            Assert.AreEqual(0, o.RouteOf(1));
            o.Mode = OutputMode.Stereo;
            o.SetRoute(1, 3);
            Assert.AreEqual(1, o.RouteOf(1));
        }
    }
}

using System;
using NUnit.Framework;

namespace Stokos.Core.Tests
{
    public sealed class BinauralTests
    {
        const int SampleRate = 48000;

        /// <summary>Feeds an impulse into one speaker and returns both ears' responses.</summary>
        static (float[] l, float[] r) Impulse(int speaker, int length = 2048)
        {
            var b = new Binaural(SampleRate);
            var l = new float[length];
            var r = new float[length];
            var x = new float[4];
            for (int i = 0; i < length; i++)
            {
                Array.Clear(x, 0, 4);
                if (i == 0) x[speaker] = 1f;
                b.Process(x[0], x[1], x[2], x[3], out l[i], out r[i]);
            }
            return (l, r);
        }

        static int FirstAbove(float[] y, float t)
        {
            for (int i = 0; i < y.Length; i++) if (Math.Abs(y[i]) > t) return i;
            return -1;
        }

        static double Energy(float[] y, int from = 0, int to = int.MaxValue)
        {
            double e = 0;
            for (int i = from; i < Math.Min(to, y.Length); i++) e += y[i] * y[i];
            return e;
        }

        [TestCase(0, 0)]   // front left reaches the left ear first and louder
        [TestCase(2, 0)]   // rear left
        [TestCase(1, 1)]   // front right
        [TestCase(3, 1)]   // rear right
        public void NearEarIsEarlierAndLouder(int speaker, int nearEar)
        {
            var (l, r) = Impulse(speaker);
            var near = nearEar == 0 ? l : r;
            var far = nearEar == 0 ? r : l;
            Assert.Less(FirstAbove(near, 1e-3f), FirstAbove(far, 1e-3f));
            Assert.Greater(Energy(near, 0, 200), Energy(far, 0, 200) * 1.5);
        }

        [Test]
        public void TimeDifferenceIsWithinAHead()
        {
            // Rear speakers at 110 degrees: almost fully lateral, ITD close to its maximum (~0.66 ms).
            var (l, r) = Impulse(2);
            int itd = FirstAbove(r, 1e-3f) - FirstAbove(l, 1e-3f);
            Assert.That(itd, Is.InRange(15, 40));
        }

        [Test]
        public void LeftAndRightAreMirrorImages()
        {
            var (l0, r0) = Impulse(0);
            var (l1, r1) = Impulse(1);
            for (int i = 0; i < l0.Length; i++)
            {
                Assert.AreEqual(l0[i], r1[i], 1e-6f);
                Assert.AreEqual(r0[i], l1[i], 1e-6f);
            }
        }

        [Test]
        public void RearIsDarkerThanFront()
        {
            // High-frequency share of the direct sound at the near ear: first differences carry the highs.
            static double HighShare(float[] y)
            {
                double hi = 0, all = 0;
                for (int i = 1; i < 300; i++)
                {
                    double d = y[i] - y[i - 1];
                    hi += d * d;
                    all += y[i] * y[i];
                }
                return hi / all;
            }
            var (fl, _) = Impulse(0);
            var (rl, _) = Impulse(2);
            Assert.Less(HighShare(rl), HighShare(fl));
        }

        [Test]
        public void StaysFiniteAndBoundedOnNoise()
        {
            var b = new Binaural(44100);
            var rng = new Random(3);
            for (int i = 0; i < 200000; i++)
            {
                float f() => (float)(rng.NextDouble() * 2 - 1);
                b.Process(f(), f(), f(), f(), out float l, out float r);
                Assert.IsFalse(float.IsNaN(l) || float.IsInfinity(l) || float.IsNaN(r) || float.IsInfinity(r));
                Assert.Less(Math.Abs(l), 8f);
                Assert.Less(Math.Abs(r), 8f);
            }
        }
    }
}

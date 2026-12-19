using NUnit.Framework;
using Stokos.UI;
using UnityEngine;

namespace Stokos.Panel.Tests
{
    /// <summary>The checks of Art/Callejo/ENCARREC.md on the portrait's 30 s cycle.</summary>
    public class CallejoPortraitTests
    {
        const int WinkFrames = 10;

        static (float shown, float level, bool glitter, int wink) At(float t)
        {
            CallejoPortrait.Cycle(t, WinkFrames, out float shown, out float level, out bool glitter, out int wink);
            return (shown, level, glitter, wink);
        }

        [Test]
        public void AppearsFewPixelsFirstThenAlmostAll()
        {
            Assert.Less(At(0.3f).shown, 0.1f, "few, scattered pixels at 0.3 s");
            Assert.Greater(At(1.0f).shown, 0.4f, "much of the face by 1 s");
            Assert.Greater(At(1.19f).shown, 0.95f);
            Assert.GreaterOrEqual(At(0f).level, 0.85f, "the first pixels are already bright");
        }

        [Test]
        public void WinksOnlyBetween1875And2500Ms()
        {
            Assert.AreEqual(-1, At(1.85f).wink);
            Assert.AreEqual(0, At(1.88f).wink);
            Assert.AreEqual(WinkFrames - 1, At(2.49f).wink);
            Assert.AreEqual(-1, At(2.51f).wink);
            Assert.IsTrue(At(2f).glitter);
        }

        [Test]
        public void FadesOutCompletelyThenRests()
        {
            Assert.AreEqual(1f, At(2.7f).level, 1e-4f);
            Assert.AreEqual(0f, At(4.9f).level, 1e-4f);
            for (float t = 5f; t < 30f; t += 0.5f) Assert.AreEqual(0f, At(t).level, "nothing for 25 s");
            Assert.Less(At(30.3f).shown, 0.1f, "and again every 30 s");
        }

        [Test]
        public void ArtIsReadableAndAWholeStripOfWinks()
        {
            var face = Resources.Load<Texture2D>("callejo");
            var wink = Resources.Load<Texture2D>("callejo_ullet");
            Assert.IsTrue(face != null && face.isReadable, "callejo.png readable");
            Assert.IsTrue(wink != null && wink.isReadable, "callejo_ullet.png readable");
            Assert.AreEqual(face.width, wink.width);
            Assert.AreEqual(WinkFrames * face.height, wink.height);
            Assert.AreEqual(FilterMode.Point, face.filterMode);
        }
    }
}

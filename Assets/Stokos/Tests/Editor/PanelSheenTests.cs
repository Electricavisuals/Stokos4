using NUnit.Framework;
using Stokos.UI;
using UnityEngine;

namespace Stokos.Panel.Tests
{
    public class PanelSheenTests
    {
        static float Peak(Vector2 tilt)
        {
            float best = float.MinValue, at = 0f;
            for (int i = 0; i <= 100; i++)
            {
                float v = PanelSheen.LightAt(i / 100f, 0.5f, tilt);
                if (v > best) { best = v; at = i / 100f; }
            }
            return at;
        }

        [Test]
        public void TheBandFollowsTheTiltAndStaysOnThePanel()
        {
            Assert.AreEqual(0.5f, Peak(Vector2.zero), 0.03f);
            Assert.Greater(Peak(new Vector2(0.6f, 0f)), 0.7f);
            Assert.Less(Peak(new Vector2(-0.6f, 0f)), 0.3f);
        }
    }
}

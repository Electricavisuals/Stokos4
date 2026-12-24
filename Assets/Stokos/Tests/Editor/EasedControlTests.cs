using NUnit.Framework;
using Stokos.UI;

namespace Stokos.Panel.Tests
{
    public class EasedControlTests
    {
        [Test]
        public void GlideIsTheSameAtAnyFrameRateAndLands()
        {
            float slow = EasedControl.Step(0f, 1f, 0.04f);
            float fast = 0f;
            for (int i = 0; i < 4; i++) fast = EasedControl.Step(fast, 1f, 0.01f);
            Assert.AreEqual(slow, fast, 1e-4f);
            Assert.Greater(slow, 0f);
            Assert.Less(slow, 1f);
            Assert.AreEqual(1f, EasedControl.Step(slow, 1f, 1f), "lands exactly on the value");
        }
    }
}

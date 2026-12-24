using NUnit.Framework;
using Stokos.UI;

namespace Stokos.Panel.Tests
{
    public class ModuleZoomTests
    {
        [Test]
        public void ASlowFrameDelaysTheAnimationInsteadOfMakingItJump()
        {
            Assert.AreEqual(0.116f, ModuleZoom.Advance(0.1f, 0.016f), 1e-5f);
            Assert.Less(ModuleZoom.Advance(0.1f, 0.5f), 0.14f);
            Assert.AreEqual(0.1f, ModuleZoom.Advance(0.1f, -1f), 1e-5f);
        }
    }
}

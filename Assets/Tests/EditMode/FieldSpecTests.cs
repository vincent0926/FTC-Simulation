using NUnit.Framework;

namespace FtcSim.Tests
{
    public class FieldSpecTests
    {
        [Test]
        public void FieldSize_Is144Inches() => Assert.AreEqual(3.6576f, FieldSpec.FieldSize, 1e-4);

        [Test]
        public void HivePivotHeight_Is43_95Inches() => Assert.AreEqual(1.11633f, FieldSpec.HivePivotHeight, 1e-4);

        [Test]
        public void GardenW_Is2Inches() => Assert.AreEqual(0.0508f, FieldSpec.GardenW, 1e-4);
    }
}

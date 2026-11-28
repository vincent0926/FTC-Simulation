using NUnit.Framework;

namespace FtcSim.Tests
{
    public class HiveTipDetectorTests
    {
        static void Feed(HiveTipDetector d, params float[] angles)
        {
            foreach (var a in angles) d.Update(a);
        }

        [Test]
        public void FullSwing_CountsOne()
        {
            var d = new HiveTipDetector(30f);
            Feed(d, -30, -10, 0, 15, 29.5f);
            Assert.AreEqual(1, d.TipCount);
            Assert.AreEqual(1, d.UpCell);
        }

        [Test]
        public void HalfSwingReturn_CountsZero()
        {
            var d = new HiveTipDetector(30f);
            Feed(d, -30, -5, 10, 0, -30);
            Assert.AreEqual(0, d.TipCount);
            Assert.AreEqual(0, d.UpCell);
        }

        [Test]
        public void Bounce_DoesNotDoubleCount()
        {
            var d = new HiveTipDetector(30f);
            Feed(d, -30, 0, 30, 27, 30, 28, 30);
            Assert.AreEqual(1, d.TipCount);
        }

        [Test]
        public void TwoTips_CountsTwo()
        {
            var d = new HiveTipDetector(30f);
            Feed(d, -30, -10, 0, 10, 30, 10, 0, -10, -30);
            Assert.AreEqual(2, d.TipCount);
            Assert.AreEqual(0, d.UpCell);
        }

        [Test]
        public void TippedEvent_Fires()
        {
            var d = new HiveTipDetector(30f);
            int received = -1;
            d.Tipped += n => received = n;
            Feed(d, -30, 0, 30);
            Assert.AreEqual(1, received);
        }
    }
}

using System;
using NUnit.Framework;

namespace FtcSim.Tests
{
    public class DcMotorModelTests
    {
        const float Rpm312 = 312f * 2f * (float)Math.PI / 60f;

        [Test]
        public void FreeSpeed_AtFullPower()
        {
            var m = new DcMotorModel(MotorCatalog.Get("gobilda-5203-312")) { Power = 1f, Voltage = 12f };
            Assert.AreEqual(0f, m.Torque(Rpm312), 0.01f);
        }

        [Test]
        public void Stall_AtZeroSpeed()
        {
            var m = new DcMotorModel(MotorCatalog.Get("gobilda-5203-312")) { Power = 1f, Voltage = 12f };
            Assert.AreEqual(2.38f, m.Torque(0f), 0.01f);
        }

        [Test]
        public void Brake_OpposesMotion()
        {
            var m = new DcMotorModel(MotorCatalog.Get("gobilda-5203-312")) { Power = 0f, Brake = true };
            Assert.Less(m.Torque(10f), 0f);
            m.Brake = false;
            Assert.AreEqual(0f, m.Torque(10f));
        }

        [Test]
        public void GearRatio_ScalesTorque()
        {
            var m = new DcMotorModel(MotorCatalog.Get("gobilda-5203-312"), 2f) { Power = 1f, Voltage = 12f };
            Assert.AreEqual(4.76f, m.Torque(0f), 0.01f);
        }

        [Test]
        public void Catalog_UnknownId_Throws()
        {
            var ex = Assert.Throws<ArgumentException>(() => MotorCatalog.Get("nope"));
            StringAssert.Contains("nope", ex.Message);
        }

        [Test]
        public void Catalog_ContainsAllSpecs()
        {
            Assert.AreEqual(537.7, MotorCatalog.Get("gobilda-5203-312").TicksPerRev, 1e-6);
            Assert.AreEqual(1120, MotorCatalog.Get("rev-hd-hex-40").TicksPerRev, 1e-6);
            Assert.AreEqual(6000f, MotorCatalog.Get("gobilda-5203-6000").FreeSpeedRpm);
        }
    }
}

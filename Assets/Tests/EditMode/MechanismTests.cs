using NUnit.Framework;

namespace FtcSim.Tests
{
    public class MechanismTests
    {
        static RollerMotor Fly(float inertia = 0.0004f) => new RollerMotor(MotorCatalog.Get("gobilda-5203-6000"), 1f, inertia);

        [Test]
        public void Roller_SpinsUp_TowardFreeSpeed()
        {
            var m = Fly();
            m.Power = 1f;
            for (int i = 0; i < 1200; i++) m.Step(1f / 120f, 12f);   // 10 s
            float free = 6000f * 2f * (float)System.Math.PI / 60f;
            Assert.AreEqual(free, m.Omega, free * 0.01f);
            Assert.Greater(m.Ticks, 0);
        }

        [Test]
        public void Roller_ZeroPower_Coasts_BrakeStops()
        {
            var m = Fly(); m.Omega = 300f; m.Power = 0f; m.Brake = false;
            for (int i = 0; i < 120; i++) m.Step(1f / 120f, 12f);
            Assert.AreEqual(300f, m.Omega, 1e-3f);          // 浮動：無摩擦模型下維持
            m.Brake = true;
            for (int i = 0; i < 1200; i++) m.Step(1f / 120f, 12f);
            Assert.Less(m.Omega, 1f);
        }

        [Test]
        public void Roller_StableForLargeDt()
        {
            var m = Fly(1e-5f); m.Power = 1f;
            m.Step(0.5f, 12f);
            Assert.IsFalse(float.IsNaN(m.Omega));
            Assert.LessOrEqual(m.Omega, 6000f * 2f * (float)System.Math.PI / 60f + 1f);
        }

        [Test]
        public void DrainEnergy_DropsSpeed_NeverNegative()
        {
            var m = Fly(); m.Omega = 400f;
            float e0 = 0.5f * m.Inertia * 400f * 400f;
            m.DrainEnergy(e0 * 0.19f);
            Assert.AreEqual(400f * System.MathF.Sqrt(0.81f), m.Omega, 0.01f);
            m.DrainEnergy(1e6f);
            Assert.AreEqual(0f, m.Omega);
        }

        [Test]
        public void Storage_RespectsCapacity_AndFifo()
        {
            var s = new BallStorage(2);
            Assert.IsTrue(s.TryAdd(GamePieceKind.Pollen, 0.07f));
            Assert.IsTrue(s.TryAdd(GamePieceKind.NectarRed, 0.07f));
            Assert.IsFalse(s.TryAdd(GamePieceKind.NectarBlue, 0.07f));
            Assert.IsTrue(s.Full);
            Assert.IsTrue(s.TryTake(out var first));
            Assert.AreEqual(GamePieceKind.Pollen, first.Kind);
            Assert.AreEqual(1, s.Count);
        }

        [Test]
        public void Intake_NeedsSurfaceSpeedAndRoom()
        {
            Assert.IsFalse(MechanismMath.CanIntake(10f, 0.03f, false));   // 0.3 m/s
            Assert.IsTrue(MechanismMath.CanIntake(50f, 0.03f, false));    // 1.5 m/s
            Assert.IsFalse(MechanismMath.CanIntake(50f, 0.03f, true));
            Assert.IsFalse(MechanismMath.CanIntake(-50f, 0.03f, false));  // 反轉不吸
        }

        [Test]
        public void Launch_NeedsFeederFlywheelAndBall()
        {
            Assert.IsTrue(MechanismMath.CanLaunch(1f, 500f, 0.048f, 1, 1f));
            Assert.IsFalse(MechanismMath.CanLaunch(0f, 500f, 0.048f, 1, 1f));    // 送球輪沒轉
            Assert.IsFalse(MechanismMath.CanLaunch(1f, 10f, 0.048f, 1, 1f));     // 飛輪太慢
            Assert.IsFalse(MechanismMath.CanLaunch(1f, 500f, 0.048f, 0, 1f));    // 沒球
            Assert.IsFalse(MechanismMath.CanLaunch(1f, 500f, 0.048f, 1, 0.01f)); // 發射間隔
        }

        [Test]
        public void ExitSpeed_UsesSurfaceSpeedAndEfficiency()
        {
            Assert.AreEqual(12f, MechanismMath.ExitSpeed(500f, 0.048f, 0.5f), 1e-4f);
            Assert.AreEqual(0f, MechanismMath.ServoAngle(-1f));
            Assert.AreEqual(180f, MechanismMath.ServoAngle(2f));
            Assert.AreEqual(90f, MechanismMath.ServoAngle(0.5f));
        }
    }
}

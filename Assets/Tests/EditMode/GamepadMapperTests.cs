using FtcSim.Bridge;
using NUnit.Framework;

namespace FtcSim.Tests
{
    public class GamepadMapperTests
    {
        [Test]
        public void SticksAndTriggers_PassThroughWithoutSignChange()
        {
            var b = GamepadMapper.ToBlock(new FtcGamepadState { left_stick_x = 0.25f, left_stick_y = -1f, right_stick_x = -0.5f, right_stick_y = 0.75f, left_trigger = 0.3f, right_trigger = 1f });
            Assert.IsTrue(b.Connected);
            Assert.AreEqual(0.25f, b.Lx); Assert.AreEqual(-1f, b.Ly); Assert.AreEqual(-0.5f, b.Rx); Assert.AreEqual(0.75f, b.Ry);
            Assert.AreEqual(0.3f, b.Lt); Assert.AreEqual(1f, b.Rt);
        }

        [Test]
        public void EveryButton_MapsToItsProtocolBit()
        {
            // 每個按鈕單獨按下，只有對應的 bit 為 1，順序同 Protocol.ButtonNames
            var names = Protocol.ButtonNames;
            for (int i = 0; i < names.Length; i++)
            {
                object boxed = new FtcGamepadState();
                typeof(FtcGamepadState).GetField(names[i]).SetValue(boxed, true);
                var b = GamepadMapper.ToBlock((FtcGamepadState)boxed);
                Assert.AreEqual(1 << i, b.Buttons, names[i]);
            }
        }

        [Test]
        public void NoButtons_IsZero() => Assert.AreEqual(0, GamepadMapper.ToBlock(default).Buttons);

        [Test]
        public void MountSign_LeftPlusRightMinus() => CollectionAssert.AreEqual(new[] { 1f, -1f, 1f, -1f }, MountSign.Value);

        [Test]
        public void BuiltinDrive_ForwardIsPositiveOnAllWheels()   // 底盤規則：WheelPower 正 = 往前（RobotLink 依此套用 mountSign）
        {
            var p = MecanumKinematics.DrivePowers(1f, 0f, 0f);
            Assert.AreEqual((1f, 1f, 1f, 1f), p);
        }

        // ---- 感測器對應（Task 7）----

        [Test]
        public void EncoderVelocity_OneRevPerSecond_IsTicksPerRev()
        {
            // 輪子 2π rad/s = 1 轉/秒 = 537.7 ticks/s；右側 mountSign = -1 → 負
            Assert.AreEqual(537.7, RobotLink.EncoderVelTicksPerSec(2f * UnityEngine.Mathf.PI, 537.7, 1f, +1f), 0.01);
            Assert.AreEqual(-537.7, RobotLink.EncoderVelTicksPerSec(2f * UnityEngine.Mathf.PI, 537.7, 1f, -1f), 0.01);
            Assert.AreEqual(0.0, RobotLink.EncoderVelTicksPerSec(0f, 537.7, 1f, +1f));
        }

        [Test]
        public void ZeroPowerBehavior_MapsToChassisBrake()
        {
            var m = new Protocol.MotorsMsg { Motors = new Protocol.MotorCmd[4] };
            m.Motors[0].ZeroPower = 0;
            Assert.IsTrue(RobotLink.BrakeFrom(m), "BRAKE(0) → Brake = true");
            m.Motors[0].ZeroPower = 1;
            Assert.IsFalse(RobotLink.BrakeFrom(m), "FLOAT(1) → Brake = false");
            Assert.IsTrue(RobotLink.BrakeFrom(new Protocol.MotorsMsg()), "沒有馬達資料 → 維持 BRAKE");
        }

        [Test]
        public void RelativeYaw_IsFromInitHeading_AndWraps()
        {
            Assert.AreEqual(0f, RobotLink.RelativeYaw(UnityEngine.Mathf.PI, UnityEngine.Mathf.PI), 1e-5f);
            Assert.AreEqual(0.5f, RobotLink.RelativeYaw(UnityEngine.Mathf.PI + 0.5f, UnityEngine.Mathf.PI), 1e-5f);
            // 3.5 − (−3.0) = 6.5 rad → 包回 6.5 − 2π ≈ 0.2168
            Assert.AreEqual(6.5f - 2f * UnityEngine.Mathf.PI, RobotLink.RelativeYaw(3.5f, -3.0f), 1e-4f);
        }
    }
}

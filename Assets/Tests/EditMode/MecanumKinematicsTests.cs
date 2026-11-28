using NUnit.Framework;

namespace FtcSim.Tests
{
    public class MecanumKinematicsTests
    {
        const float L = 0.15f;

        [Test]
        public void Forward_AllEqual_PureForward()
        {
            var (vx, vy, w) = MecanumKinematics.Forward(1, 1, 1, 1, L, L);
            Assert.AreEqual(1f, vx, 1e-5f);
            Assert.AreEqual(0f, vy, 1e-5f);
            Assert.AreEqual(0f, w, 1e-5f);
        }

        [Test]
        public void Forward_Strafe_Left()
        {
            var (vx, vy, w) = MecanumKinematics.Forward(-1, 1, 1, -1, L, L);
            Assert.AreEqual(0f, vx, 1e-5f);
            Assert.Greater(vy, 0f);
            Assert.AreEqual(0f, w, 1e-5f);
        }

        [Test]
        public void Forward_Rotate_CCW()
        {
            var (vx, vy, w) = MecanumKinematics.Forward(-1, 1, -1, 1, L, L);
            Assert.Greater(w, 0f);
            Assert.AreEqual(0f, vx, 1e-5f);
            Assert.AreEqual(0f, vy, 1e-5f);
        }

        [Test]
        public void Inverse_RoundTrip()
        {
            var (fl, fr, bl, br) = MecanumKinematics.Inverse(0.5f, -0.3f, 1.2f, L, L);
            var (vx, vy, w) = MecanumKinematics.Forward(fl, fr, bl, br, L, L);
            Assert.AreEqual(0.5f, vx, 1e-5f);
            Assert.AreEqual(-0.3f, vy, 1e-5f);
            Assert.AreEqual(1.2f, w, 1e-5f);
        }

        [Test]
        public void DrivePowers_Normalized()
        {
            var (fl, fr, bl, br) = MecanumKinematics.DrivePowers(1, 1, 1);
            float max = System.Math.Max(System.Math.Max(System.Math.Abs(fl), System.Math.Abs(fr)),
                                        System.Math.Max(System.Math.Abs(bl), System.Math.Abs(br)));
            Assert.AreEqual(1f, max, 1e-6f);
            Assert.LessOrEqual(System.Math.Abs(fl), 1f);
            Assert.LessOrEqual(System.Math.Abs(fr), 1f);
            Assert.LessOrEqual(System.Math.Abs(bl), 1f);
            Assert.LessOrEqual(System.Math.Abs(br), 1f);
        }

        [Test]
        public void DrivePowers_StrafeRight_MatchesInverseDirection()
        {
            var (fl, fr, bl, br) = MecanumKinematics.DrivePowers(0, 1, 0);
            var (vx, vy, w) = MecanumKinematics.Forward(fl, fr, bl, br, L, L);
            Assert.Less(vy, 0f);
            Assert.AreEqual(0f, vx, 1e-5f);
            Assert.AreEqual(0f, w, 1e-5f);
        }
    }
}

using System;

namespace FtcSim
{
    /// <summary>
    /// Standard X-roller mecanum kinematics. Robot frame: +x forward, +y left, CCW positive.
    /// lx = half wheelbase, ly = half track width; wheel values are rim linear speeds.
    /// </summary>
    public static class MecanumKinematics
    {
        public static (float vx, float vy, float omega) Forward(float fl, float fr, float bl, float br, float lx, float ly)
        {
            float vx = (fl + fr + bl + br) / 4f;
            float vy = (-fl + fr + bl - br) / 4f;
            float omega = (-fl + fr - bl + br) / (4f * (lx + ly));
            return (vx, vy, omega);
        }

        public static (float fl, float fr, float bl, float br) Inverse(float vx, float vy, float omega, float lx, float ly)
        {
            float r = (lx + ly) * omega;
            return (vx - vy - r, vx + vy + r, vx + vy - r, vx - vy + r);
        }

        /// <summary>Gamepad drive: strafe positive = right, turn positive = clockwise. Output normalized to |p| ≤ 1.</summary>
        public static (float fl, float fr, float bl, float br) DrivePowers(float forward, float strafe, float turn)
        {
            float fl = forward + strafe + turn;
            float fr = forward - strafe - turn;
            float bl = forward - strafe + turn;
            float br = forward + strafe - turn;
            float max = Math.Max(1f, Math.Max(Math.Max(Math.Abs(fl), Math.Abs(fr)), Math.Max(Math.Abs(bl), Math.Abs(br))));
            return (fl / max, fr / max, bl / max, br / max);
        }
    }
}

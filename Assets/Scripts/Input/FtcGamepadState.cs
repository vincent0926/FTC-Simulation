using UnityEngine;

namespace FtcSim
{
    /// <summary>欄位名稱與 FTC SDK Gamepad 完全相同。FTC 慣例：搖桿往上推 left_stick_y = -1。</summary>
    public struct FtcGamepadState
    {
        public float left_stick_x, left_stick_y, right_stick_x, right_stick_y, left_trigger, right_trigger;
        public bool a, b, x, y;
        public bool dpad_up, dpad_down, dpad_left, dpad_right;
        public bool left_bumper, right_bumper, back, start, guide, left_stick_button, right_stick_button;
    }

    public enum GamepadSource { Pad1, Pad2, Keyboard, SameAsGamepad1 }

    /// <summary>Input System 風格的原始手把狀態（搖桿上 = +1；South=A、East=B、West=X、North=Y）。</summary>
    public struct RawPad
    {
        public bool Connected;
        public Vector2 LeftStick, RightStick;
        public float LT, RT;
        public bool South, East, West, North, DUp, DDown, DLeft, DRight, LB, RB, Select, Start, Home, LS, RS;
    }
}

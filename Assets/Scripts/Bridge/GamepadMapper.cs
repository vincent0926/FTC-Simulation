namespace FtcSim.Bridge
{
    /// <summary>FtcGamepadState → TICK 的 GamepadBlock（protocol.md §4）。符號不補償：搖桿往前推 left_stick_y = -1。</summary>
    public static class GamepadMapper
    {
        public static Protocol.GamepadBlock ToBlock(FtcGamepadState s)
        {
            bool[] b =
            {
                s.a, s.b, s.x, s.y, s.dpad_up, s.dpad_down, s.dpad_left, s.dpad_right,
                s.left_bumper, s.right_bumper, s.back, s.start, s.guide, s.left_stick_button, s.right_stick_button,
            };   // 順序必須與 Protocol.ButtonNames 相同
            int mask = 0;
            for (int i = 0; i < b.Length; i++) if (b[i]) mask |= 1 << i;
            return new Protocol.GamepadBlock
            {
                Connected = true,   // 沒接手把時 InputRouter 會退回鍵盤，所以視為已連接
                Lx = s.left_stick_x, Ly = s.left_stick_y, Rx = s.right_stick_x, Ry = s.right_stick_y,
                Lt = s.left_trigger, Rt = s.right_trigger, Buttons = mask,
            };
        }
    }

    /// <summary>內建車的輪子順序 FL, FR, BL, BR 的安裝方向（protocol.md §5）。右側馬達鏡像安裝，所以 FORWARD 的正功率讓車往後。</summary>
    public static class MountSign
    {
        public static readonly float[] Value = { +1f, -1f, +1f, -1f };
    }
}

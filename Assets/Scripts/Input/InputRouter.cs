using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FtcSim
{
    public interface IPadSource
    {
        /// <summary>padIndex 0 = 第一支實體手把，1 = 第二支。</summary>
        RawPad Get(int padIndex);
    }

    /// <summary>預設手把來源：讀 Input System 的 Gamepad.all。</summary>
    public class InputSystemPadSource : IPadSource
    {
        public RawPad Get(int padIndex)
        {
            var all = Gamepad.all;
            if (padIndex < 0 || padIndex >= all.Count) return default;
            var p = all[padIndex];
            return new RawPad
            {
                Connected = true,
                LeftStick = p.leftStick.ReadValue(), RightStick = p.rightStick.ReadValue(),
                LT = p.leftTrigger.ReadValue(), RT = p.rightTrigger.ReadValue(),
                South = p.buttonSouth.isPressed, East = p.buttonEast.isPressed, West = p.buttonWest.isPressed, North = p.buttonNorth.isPressed,
                DUp = p.dpad.up.isPressed, DDown = p.dpad.down.isPressed, DLeft = p.dpad.left.isPressed, DRight = p.dpad.right.isPressed,
                LB = p.leftShoulder.isPressed, RB = p.rightShoulder.isPressed,
                Select = p.selectButton.isPressed, Start = p.startButton.isPressed,
                LS = p.leftStickButton.isPressed, RS = p.rightStickButton.isPressed,
                // Home：Input System 通用 Gamepad 沒有此鍵，維持 false
            };
        }
    }

    public class InputRouter
    {
        public const float Deadzone = 0.05f;

        public GamepadSource Gamepad1Source = GamepadSource.Pad1;
        public GamepadSource Gamepad2Source = GamepadSource.SameAsGamepad1;
        public IPadSource PadSource = new InputSystemPadSource();
        public IKeyboardSource KeyboardSource = new InputSystemKeyboardSource();

        // 情境測試用：key = 實體手把編號 1 或 2
        static readonly Dictionary<int, RawPad> fakes = new Dictionary<int, RawPad>();
        public static void SetFake(int pad, RawPad state) => fakes[pad] = state;
        public static void ClearFakes() => fakes.Clear();

        public FtcGamepadState Read(int ftcIndex)
        {
            var src = ftcIndex == 2 ? Gamepad2Source : Gamepad1Source;
            if (src == GamepadSource.SameAsGamepad1) src = Gamepad1Source;
            if (src == GamepadSource.SameAsGamepad1) src = GamepadSource.Pad1;
            return FromRaw(ReadRaw(src));
        }

        RawPad ReadRaw(GamepadSource src)
        {
            if (src == GamepadSource.Keyboard) return KeyboardMap.ToRaw(KeyboardSource);
            int pad = src == GamepadSource.Pad2 ? 2 : 1;
            return fakes.TryGetValue(pad, out var f) ? f : PadSource.Get(pad - 1);
        }

        public static FtcGamepadState FromRaw(RawPad r)
        {
            if (!r.Connected) return default;
            return new FtcGamepadState
            {
                left_stick_x = Dz(r.LeftStick.x), left_stick_y = -Dz(r.LeftStick.y),
                right_stick_x = Dz(r.RightStick.x), right_stick_y = -Dz(r.RightStick.y),
                left_trigger = Dz(r.LT), right_trigger = Dz(r.RT),
                a = r.South, b = r.East, x = r.West, y = r.North,
                dpad_up = r.DUp, dpad_down = r.DDown, dpad_left = r.DLeft, dpad_right = r.DRight,
                left_bumper = r.LB, right_bumper = r.RB, back = r.Select, start = r.Start, guide = r.Home,
                left_stick_button = r.LS, right_stick_button = r.RS,
            };
        }

        static float Dz(float v)
        {
            float m = Mathf.Abs(v);
            if (m < Deadzone) return 0f;
            return Mathf.Sign(v) * Mathf.Min(1f, (m - Deadzone) / (1f - Deadzone));
        }
    }
}

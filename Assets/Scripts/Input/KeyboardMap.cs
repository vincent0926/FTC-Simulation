using UnityEngine;
using UnityEngine.InputSystem;

namespace FtcSim
{
    public enum KbKey { W, A, S, D, Left, Right, Up, Down, J, K, L, I, Q, E, Z, C, T, G, F, H, Enter, Backspace }

    public interface IKeyboardSource { bool IsPressed(KbKey key); }

    /// <summary>預設鍵盤來源：讀 Input System 的 Keyboard.current。</summary>
    public class InputSystemKeyboardSource : IKeyboardSource
    {
        public bool IsPressed(KbKey key)
        {
            var kb = Keyboard.current;
            return kb != null && kb[ToKey(key)].isPressed;
        }

        static Key ToKey(KbKey k)
        {
            switch (k)
            {
                case KbKey.W: return Key.W; case KbKey.A: return Key.A; case KbKey.S: return Key.S; case KbKey.D: return Key.D;
                case KbKey.Left: return Key.LeftArrow; case KbKey.Right: return Key.RightArrow;
                case KbKey.Up: return Key.UpArrow; case KbKey.Down: return Key.DownArrow;
                case KbKey.J: return Key.J; case KbKey.K: return Key.K; case KbKey.L: return Key.L; case KbKey.I: return Key.I;
                case KbKey.Q: return Key.Q; case KbKey.E: return Key.E; case KbKey.Z: return Key.Z; case KbKey.C: return Key.C;
                case KbKey.T: return Key.T; case KbKey.G: return Key.G; case KbKey.F: return Key.F; case KbKey.H: return Key.H;
                case KbKey.Enter: return Key.Enter;
                default: return Key.Backspace;
            }
        }
    }

    public static class KeyboardMap
    {
        /// <summary>WASD=左搖桿、←→=右搖桿X、↑↓=右搖桿Y、J/K/L/I=A/B/X/Y、Q/E=肩鍵、Z/C=扳機、T/G/F/H=十字鍵。</summary>
        public static RawPad ToRaw(IKeyboardSource k)
        {
            return new RawPad
            {
                Connected = true,
                LeftStick = new Vector2(Axis(k, KbKey.D, KbKey.A), Axis(k, KbKey.W, KbKey.S)),
                RightStick = new Vector2(Axis(k, KbKey.Right, KbKey.Left), Axis(k, KbKey.Up, KbKey.Down)),
                LT = k.IsPressed(KbKey.Z) ? 1f : 0f,
                RT = k.IsPressed(KbKey.C) ? 1f : 0f,
                South = k.IsPressed(KbKey.J), East = k.IsPressed(KbKey.K), West = k.IsPressed(KbKey.L), North = k.IsPressed(KbKey.I),
                LB = k.IsPressed(KbKey.Q), RB = k.IsPressed(KbKey.E),
                DUp = k.IsPressed(KbKey.T), DDown = k.IsPressed(KbKey.G), DLeft = k.IsPressed(KbKey.F), DRight = k.IsPressed(KbKey.H),
                Start = k.IsPressed(KbKey.Enter), Select = k.IsPressed(KbKey.Backspace),
            };
        }

        // 兩個相反鍵同時按 → 0
        static float Axis(IKeyboardSource k, KbKey pos, KbKey neg) =>
            (k.IsPressed(pos) ? 1f : 0f) - (k.IsPressed(neg) ? 1f : 0f);
    }
}

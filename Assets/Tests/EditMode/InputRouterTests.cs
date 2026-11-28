using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FtcSim.Tests
{
    public class InputRouterTests
    {
        class FakePads : IPadSource
        {
            public RawPad[] Pads = new RawPad[2];
            public RawPad Get(int padIndex) => Pads[padIndex];
        }

        class FakeKeys : IKeyboardSource
        {
            public HashSet<KbKey> Down = new HashSet<KbKey>();
            public bool IsPressed(KbKey key) => Down.Contains(key);
        }

        [TearDown] public void Cleanup() => InputRouter.ClearFakes();

        static InputRouter Make(FakePads pads, FakeKeys keys = null) =>
            new InputRouter { PadSource = pads, KeyboardSource = keys ?? new FakeKeys() };

        [Test]
        public void StickUp_IsNegativeY()
        {
            var s = InputRouter.FromRaw(new RawPad { Connected = true, LeftStick = new Vector2(0, 1) });
            Assert.AreEqual(-1f, s.left_stick_y, 1e-5f);
        }

        [Test]
        public void Deadzone_Applied()
        {
            var s = InputRouter.FromRaw(new RawPad { Connected = true, LeftStick = new Vector2(0.04f, 0) });
            Assert.AreEqual(0f, s.left_stick_x);
        }

        [Test]
        public void Deadzone_RescalesLinearly()
        {
            var s = InputRouter.FromRaw(new RawPad { Connected = true, RightStick = new Vector2(-1f, 0.525f), RT = 0.525f });
            Assert.AreEqual(-1f, s.right_stick_x, 1e-5f);
            Assert.AreEqual(-0.5f, s.right_stick_y, 1e-5f);
            Assert.AreEqual(0.5f, s.right_trigger, 1e-5f);
        }

        [Test]
        public void FaceButtons_Mapped()
        {
            var s = InputRouter.FromRaw(new RawPad { Connected = true, South = true, North = true });
            Assert.IsTrue(s.a);
            Assert.IsTrue(s.y);
            Assert.IsFalse(s.b);
            Assert.IsFalse(s.x);
        }

        [Test]
        public void Gamepad2_SameAsGamepad1_ByDefault()
        {
            var pads = new FakePads();
            pads.Pads[0] = new RawPad { Connected = true, LeftStick = new Vector2(0.5f, 0.5f), East = true };
            var r = Make(pads);
            Assert.AreEqual(GamepadSource.SameAsGamepad1, r.Gamepad2Source);
            Assert.AreEqual(r.Read(1), r.Read(2));
        }

        [Test]
        public void Gamepad2_Pad2_ReadsSecondPad()
        {
            var pads = new FakePads();
            pads.Pads[1] = new RawPad { Connected = true, West = true };
            var r = Make(pads);
            r.Gamepad2Source = GamepadSource.Pad2;
            Assert.IsTrue(r.Read(2).x);
            Assert.IsFalse(r.Read(1).x);
        }

        [Test]
        public void Disconnect_ZeroesState()
        {
            var s = InputRouter.FromRaw(new RawPad
            {
                Connected = false, LeftStick = Vector2.one, RightStick = Vector2.one, LT = 1, RT = 1,
                South = true, East = true, West = true, North = true, DUp = true, DDown = true, DLeft = true, DRight = true,
                LB = true, RB = true, Select = true, Start = true, Home = true, LS = true, RS = true
            });
            Assert.AreEqual(default(FtcGamepadState), s);
        }

        [Test]
        public void NoGamepad_KeyboardStillWorks()
        {
            var keys = new FakeKeys();
            keys.Down.Add(KbKey.W);
            var r = Make(new FakePads(), keys);
            r.Gamepad1Source = GamepadSource.Keyboard;
            Assert.AreEqual(-1f, r.Read(1).left_stick_y, 1e-5f);
        }

        [Test]
        public void Keyboard_MapsKeysAndOppositeKeysCancel()
        {
            var keys = new FakeKeys();
            keys.Down.UnionWith(new[] { KbKey.D, KbKey.A, KbKey.Right, KbKey.Down, KbKey.J, KbKey.Z, KbKey.Enter, KbKey.T });
            var r = Make(new FakePads(), keys);
            r.Gamepad1Source = GamepadSource.Keyboard;
            var s = r.Read(1);
            Assert.AreEqual(0f, s.left_stick_x);
            Assert.AreEqual(1f, s.right_stick_x);
            Assert.AreEqual(1f, s.right_stick_y, 1e-5f); // 下 = -1(上=+1) → FTC y = +1
            Assert.IsTrue(s.a);
            Assert.AreEqual(1f, s.left_trigger);
            Assert.IsTrue(s.start);
            Assert.IsTrue(s.dpad_up);
        }

        [Test]
        public void SetFake_OverridesPhysicalPad_UntilCleared()
        {
            var pads = new FakePads();
            var r = Make(pads);
            InputRouter.SetFake(1, new RawPad { Connected = true, South = true });
            Assert.IsTrue(r.Read(1).a);
            InputRouter.ClearFakes();
            Assert.IsFalse(r.Read(1).a);
        }
    }
}

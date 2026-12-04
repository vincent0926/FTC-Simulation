using System.Text;
using UnityEngine;

namespace FtcSim
{
    // 測試模式 HUD(IMGUI):四輪功率、車速、朝向、場上球數、physics.json 警告、手把來源、操作提示。
    // 由 TestModeSession.Begin 掛上(batchmode 不掛)。選單開著時不畫。
    public class TestHud : MonoBehaviour
    {
        GUIStyle box, text, warn, small;
        readonly StringBuilder sb = new StringBuilder();
        static readonly string[] WheelNames = { "FL", "FR", "BL", "BR" };

        void EnsureStyles()
        {
            if (box != null) return;
            var bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0.03f, 0.05f, 0.08f, 0.78f));
            bg.Apply();
            box = new GUIStyle { normal = { background = bg }, padding = new RectOffset(14, 14, 10, 10) };
            text = new GUIStyle { font = UiTheme.Font, fontSize = 18, normal = { textColor = UiTheme.Text }, richText = false };
            warn = new GUIStyle(text) { fontSize = 15, wordWrap = true, normal = { textColor = new Color(1f, 0.78f, 0.3f) } };
            small = new GUIStyle(text) { fontSize = 15, normal = { textColor = UiTheme.TextDim } };
        }

        static string Source(GamepadSource src)
        {
            var eff = src == GamepadSource.SameAsGamepad1 && TestModeSession.Router != null ? TestModeSession.Router.Gamepad1Source : src;
            string s = Loc.T("src." + src);
            if ((eff == GamepadSource.Pad1 && !TestModeSession.FallbackPadSource.IsConnected(0)) ||
                (eff == GamepadSource.Pad2 && !TestModeSession.FallbackPadSource.IsConnected(1))) s += Loc.T("src.fallback");
            return s;
        }

        void OnGUI()
        {
            if (MenuSystem.Blocking) return;
            var car = TestModeSession.Robot;
            if (car == null) return;
            EnsureStyles();
            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            sb.Clear();
            sb.AppendLine(Loc.T("hud.title"));
            sb.Append(Loc.T("hud.power")).Append(":  ");
            for (int i = 0; i < 4; i++)
            {
                sb.Append(WheelNames[i]).Append(' ').Append(car.WheelPower[i].ToString("+0.00;-0.00; 0.00"));
                if (car.WheelSlipping[i]) sb.Append('*');
                sb.Append(i < 3 ? "   " : "\n");
            }
            sb.Append(Loc.T("hud.wheelRpm")).Append(":  ");
            for (int i = 0; i < 4; i++)
                sb.Append(WheelNames[i]).Append(' ').Append((car.WheelOmega[i] * 60f / (2f * Mathf.PI)).ToString("0")).Append(i < 3 ? "   " : "\n");
            float speed = new Vector2(car.Velocity.x, car.Velocity.z).magnitude;
            sb.Append(Loc.T("hud.speed")).Append(":  ").Append(speed.ToString("0.00")).Append(" m/s      ")
              .Append(Loc.T("hud.heading")).Append(":  ").Append((car.HeadingRad * Mathf.Rad2Deg).ToString("0.0")).Append("°\n");
            var p = car.transform.position;
            sb.Append(Loc.T("hud.pos")).Append(":  (").Append(p.x.ToString("0.00")).Append(", ").Append(p.z.ToString("0.00")).Append(") m      ")
              .Append(Loc.T("hud.pieces")).Append(":  ").Append(GamePieceManager.All.Count).Append('\n');
            if (TestModeSession.Router != null)
                sb.Append("gamepad1:  ").Append(Source(TestModeSession.Router.Gamepad1Source))
                  .Append("      gamepad2:  ").Append(Source(TestModeSession.Router.Gamepad2Source)).Append('\n');
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null) sb.Append(Loc.T("hud.camera")).Append(":  ").Append(rig.ModeName).Append("      * = ").Append(Loc.T("hud.slip"));

            var warnings = SimBootstrap.PhysicsWarnings;
            float h = 200f + (warnings.Count > 0 ? 60f : 0f);
            GUILayout.BeginArea(new Rect(20f, 20f, 720f, h), box);
            GUILayout.Label(sb.ToString(), text);
            if (warnings.Count > 0) GUILayout.Label(Loc.T("hud.physwarn") + " " + string.Join(", ", warnings), warn);
            GUILayout.EndArea();

            float w = Screen.width / scale;
            GUI.Label(new Rect(20f, 1080f - 36f, w - 40f, 30f), Loc.T(TestModeSession.ProgramMode ? "hud.help.program" : "hud.help"), small);
        }
    }
}

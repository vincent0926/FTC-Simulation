using FtcSim.Bridge;
using UnityEngine;

namespace FtcSim
{
    /// <summary>
    /// Driver Station 面板（IMGUI，只用滑鼠操作：TeleOp 裡按 A / Enter 等不會誤觸面板）。
    /// 右上角一顆按鈕開啟「隊上程式模式」；面板內：選資料夾、編譯、OpMode 清單、INIT / START / STOP、Telemetry、錯誤。
    /// 選單開著（MenuSystem.Blocking）時不畫，避免疊在選單上。
    /// </summary>
    public class DriverStationPanel : MonoBehaviour
    {
        const float W = 560f;
        GUIStyle box, text, dim, small, warn, err, btn, btnOn, header;
        Vector2 opScroll, logScroll, telScroll;
        bool expanded, wasEnabled;

        void EnsureStyles()
        {
            if (box != null) return;
            var bg = new Texture2D(1, 1); bg.SetPixel(0, 0, new Color(0.03f, 0.05f, 0.08f, 0.88f)); bg.Apply();
            box = new GUIStyle { normal = { background = bg }, padding = new RectOffset(14, 14, 10, 10) };
            text = new GUIStyle { font = UiTheme.Font, fontSize = 17, wordWrap = true, normal = { textColor = UiTheme.Text } };
            dim = new GUIStyle(text) { normal = { textColor = UiTheme.TextDim } };
            small = new GUIStyle(text) { fontSize = 14, normal = { textColor = UiTheme.TextDim } };
            warn = new GUIStyle(text) { fontSize = 15, normal = { textColor = new Color(1f, 0.78f, 0.3f) } };
            err = new GUIStyle(text) { fontSize = 14, normal = { textColor = new Color(1f, 0.45f, 0.4f) } };
            header = new GUIStyle(text) { fontSize = 20, fontStyle = FontStyle.Bold };
            btn = new GUIStyle(GUI.skin.button) { font = UiTheme.Font, fontSize = 16, alignment = TextAnchor.MiddleLeft };
            btnOn = new GUIStyle(btn) { fontStyle = FontStyle.Bold, normal = { textColor = UiTheme.Accent }, hover = { textColor = UiTheme.Accent } };
        }

        static string StateText(DriverStationModel m, RobotLink l)
        {
            switch (l.Status)
            {
                case RobotLink.HostStatus.Starting: return "啟動機器人程序中…";
                case RobotLink.HostStatus.Failed: return "機器人程序無法啟動";
            }
            switch (m.State)
            {
                case DsState.NoCode: return "尚未編譯";
                case DsState.Compiling: return "編譯中…（javac 要幾秒）";
                case DsState.CompileFailed: return "編譯失敗";
                case DsState.Ready: return "就緒：選一個 OpMode 按 INIT";
                case DsState.Initing: return "INIT 中…";
                case DsState.Inited: return "已 INIT：按 START 開始";
                case DsState.Running:
                    {
                        double rem = m.AutoRemainingSeconds;
                        return rem >= 0 ? $"執行中   {m.RunSeconds:0.0} s   剩 {rem:0.0} s" : $"執行中   {m.RunSeconds:0.0} s";
                    }
                case DsState.Stopping: return "停止中…";
                case DsState.Stopped: return "已停止";
                case DsState.Error: return "錯誤（OpMode 已停止）";
                case DsState.Disconnected: return "機器人程序已中斷";
            }
            return "";
        }

        bool Button(string label, bool enabled, bool on = false)
        {
            bool was = GUI.enabled; GUI.enabled = enabled;
            bool r = GUILayout.Button(label, on ? btnOn : btn, GUILayout.Height(30f));
            GUI.enabled = was;
            return r && enabled;
        }

        static string Messages(DriverStationModel m, RobotLink link) =>
            (m.State == DsState.CompileFailed || (m.LastCompile != null && m.LastCompile.Missing.Count > 0) ? m.CompileText + "\n" : "")
            + (string.IsNullOrEmpty(m.ErrorText) ? "" : m.ErrorText + "\n")
            + (m.State == DsState.Disconnected && !string.IsNullOrEmpty(link.HostLog) ? "--- Java 輸出 ---\n" + link.HostLog : "");

        void OnGUI()
        {
            if (MenuSystem.Blocking) return;
            var link = TestModeSession.Link;
            if (link == null) return;
            EnsureStyles();
            if (link.Enabled && !wasEnabled) expanded = true;   // 被外部（情境測試、之後的快捷）啟用時自動展開
            wasEnabled = link.Enabled;
            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float sw = Screen.width / scale;

            if (!expanded && !link.Enabled)
            {
                if (GUI.Button(new Rect(sw - 270f, 20f, 250f, 38f), "▶ 使用隊上程式（Driver Station）", btn)) { expanded = true; link.Enable(); }
                return;
            }
            if (!expanded)
            {
                if (GUI.Button(new Rect(sw - 270f, 20f, 250f, 38f), "Driver Station ◀", btn)) expanded = true;
                return;
            }

            var m = link.Model;
            string msgs = m == null ? "" : Messages(m, link);
            float areaH = m == null ? 100f : (link.Status == RobotLink.HostStatus.Ready ? 520f : link.Status == RobotLink.HostStatus.Failed ? 330f : 160f) + (msgs.Length > 0 ? 250f : 0f);
            GUILayout.BeginArea(new Rect(sw - W - 20f, 20f, W, areaH), box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Driver Station", header);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("收起", btn, GUILayout.Width(70f), GUILayout.Height(28f))) expanded = false;
            if (GUILayout.Button("關閉（回內建開車）", btn, GUILayout.Width(190f), GUILayout.Height(28f))) { link.Disable(); expanded = false; GUILayout.EndHorizontal(); GUILayout.EndArea(); return; }
            GUILayout.EndHorizontal();

            if (m == null) { GUILayout.Label(link.StatusText, err); GUILayout.EndArea(); return; }
            GUILayout.Label(StateText(m, link), text);
            if (link.Status == RobotLink.HostStatus.Failed) GUILayout.Label(link.StatusText, err);
            if (!string.IsNullOrEmpty(m.Notice)) GUILayout.Label(m.Notice, warn);

            bool hostReady = link.Status == RobotLink.HostStatus.Ready;
            if (hostReady)
            {
                GUILayout.Space(6f);
                GUILayout.Label("TeamCode 資料夾", small);
                GUILayout.Label(string.IsNullOrEmpty(m.TeamCodeDir) ? "(未選)" : m.TeamCodeDir, dim);
                GUILayout.BeginHorizontal();
                if (Button("選擇資料夾…", !m.SessionActive && m.State != DsState.Compiling))
                {
                    var dir = NativeDialogs.PickFolder("選擇 TeamCode 資料夾（含 .java）");
                    if (!string.IsNullOrEmpty(dir)) { m.TeamCodeDir = dir; PlayerPrefs.SetString("teamcode", dir); PlayerPrefs.Save(); }
                }
                if (Button("編譯並列出 OpMode", m.CanCompile)) m.Compile();
                GUILayout.EndHorizontal();

                if (m.OpModes.Count > 0)
                {
                    GUILayout.Space(6f);
                    GUILayout.Label("OpMode（點選）", small);
                    opScroll = GUILayout.BeginScrollView(opScroll, GUILayout.Height(190f));
                    foreach (var g in m.Groups())
                    {
                        if (!string.IsNullOrEmpty(g.Key)) GUILayout.Label(g.Key, small);
                        foreach (var o in g)
                        {
                            bool blocked = m.Blocked.Contains(o.ClassName);
                            string label = (o.Kind == DriverStationModel.KindAutonomous ? "[Auto] " : "[TeleOp] ") + o.Name + (blocked ? "   ⚠ 缺 API" : "");
                            if (Button(label, !m.SessionActive, o.ClassName == m.SelectedClass)) m.Select(o.ClassName);
                        }
                    }
                    GUILayout.EndScrollView();
                    var sel = m.Selected;
                    if (sel != null && m.Blocked.Contains(sel.ClassName))
                        foreach (var s in CompileReport.MissingFor(m.LastCompile, sel.ClassName)) GUILayout.Label("缺少：" + s, warn);
                    if (sel != null && sel.Kind == DriverStationModel.KindAutonomous)
                        m.AutoTimer = GUILayout.Toggle(m.AutoTimer, " 30 秒後自動停止", text);
                }

                GUILayout.Space(6f);
                GUILayout.BeginHorizontal();
                if (Button("INIT", m.CanInit)) m.Init();
                if (Button("START", m.CanStart)) m.Start();
                if (Button("STOP", m.CanStop)) m.Stop();
                GUILayout.EndHorizontal();
                var r = TestModeSession.Router;
                if (r != null) GUILayout.Label($"gamepad1：{Loc.T("src." + r.Gamepad1Source)}    gamepad2：{Loc.T("src." + r.Gamepad2Source)}（可在「設定」改）", small);
                if (link.TickTimedOut) GUILayout.Label($"⚠ 機器人程序回應太慢（逾時 {link.TimeoutCount} 次，該 tick 功率歸零）", warn);

                GUILayout.Space(6f);
                GUILayout.Label("Telemetry", small);
                telScroll = GUILayout.BeginScrollView(telScroll, GUILayout.Height(140f));
                GUILayout.Label(string.IsNullOrEmpty(m.Telemetry) ? "(無)" : m.Telemetry, text);
                GUILayout.EndScrollView();
            }

            if (msgs.Length > 0)
            {
                GUILayout.Space(6f);
                GUILayout.Label("訊息", small);
                logScroll = GUILayout.BeginScrollView(logScroll, GUILayout.Height(230f));
                GUILayout.Label(msgs, err);
                GUILayout.EndScrollView();
            }
            GUILayout.EndArea();
        }
    }
}

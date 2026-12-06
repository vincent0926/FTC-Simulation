using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FtcSim
{
    /// <summary>
    /// 機器人設定頁（IMGUI，滑鼠操作）。左上角按鈕開啟：載入 GLB／JSON、在模型上點選零件（或從清單選）、
    /// 指定角色／硬體名稱／馬達／齒比、吸球口與發射口、壓縮量查表，套用後重建機器人，儲存成 JSON（與 GLB 放同一資料夾）。
    /// 編輯邏輯在 RobotSetupModel（有單元測試）。
    /// </summary>
    public class RobotSetupPanel : MonoBehaviour
    {
        const float W = 520f;
        const float X0 = 760f;   // TestHud 佔左上 20..740，面板放在它右邊
        static bool SessionActive => TestModeSession.Link?.Model != null && TestModeSession.Link.Model.SessionActive;
        GUIStyle box, text, dim, small, warn, err, btn, btnOn, header, field;
        Vector2 partScroll, bodyScroll;
        bool expanded;
        string selected;            // 選到的零件路徑
        string message = "";
        bool busy;
        readonly Dictionary<string, string> edits = new Dictionary<string, string>();   // 數字欄位的暫存文字

        void EnsureStyles()
        {
            if (box != null) return;
            var bg = new Texture2D(1, 1); bg.SetPixel(0, 0, new Color(0.03f, 0.05f, 0.08f, 0.9f)); bg.Apply();
            box = new GUIStyle { normal = { background = bg }, padding = new RectOffset(14, 14, 10, 10) };
            text = new GUIStyle { font = UiTheme.Font, fontSize = 16, wordWrap = true, normal = { textColor = UiTheme.Text } };
            dim = new GUIStyle(text) { normal = { textColor = UiTheme.TextDim } };
            small = new GUIStyle(text) { fontSize = 13, normal = { textColor = UiTheme.TextDim } };
            warn = new GUIStyle(text) { fontSize = 14, normal = { textColor = new Color(1f, 0.78f, 0.3f) } };
            err = new GUIStyle(text) { fontSize = 14, normal = { textColor = new Color(1f, 0.45f, 0.4f) } };
            header = new GUIStyle(text) { fontSize = 20, fontStyle = FontStyle.Bold };
            btn = new GUIStyle(GUI.skin.button) { font = UiTheme.Font, fontSize = 15, alignment = TextAnchor.MiddleLeft };
            btnOn = new GUIStyle(btn) { fontStyle = FontStyle.Bold, normal = { textColor = UiTheme.Accent }, hover = { textColor = UiTheme.Accent } };
            field = new GUIStyle(GUI.skin.textField) { font = UiTheme.Font, fontSize = 15 };
        }

        bool Button(string label, bool enabled = true, bool on = false)
        {
            var was = GUI.enabled; GUI.enabled = enabled && !busy;
            bool r = GUILayout.Button(label, on ? btnOn : btn, GUILayout.Height(26f));
            GUI.enabled = was;
            return r;
        }

        // 數字欄位：輸入中保留文字，合法才寫回
        bool FloatField(string id, string label, ref float v)
        {
            if (!edits.TryGetValue(id, out var t)) t = RobotSetupModel.Fmt(v);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, small, GUILayout.Width(150f));
            string nt = GUILayout.TextField(t, field, GUILayout.Width(110f));
            GUILayout.EndHorizontal();
            if (nt == t && !edits.ContainsKey(id)) return false;
            edits[id] = nt;
            if (RobotSetupModel.TryFloat(nt, out var f) && f != v) { v = f; return true; }
            return false;
        }

        void Vec3Field(string id, string label, ref Vector3 v)
        {
            GUILayout.Label(label, small);
            GUILayout.BeginHorizontal();
            float x = v.x, y = v.y, z = v.z;
            Compact(id + "x", ref x); Compact(id + "y", ref y); Compact(id + "z", ref z);
            v = new Vector3(x, y, z);
            GUILayout.EndHorizontal();
        }

        void Compact(string id, ref float v)
        {
            if (!edits.TryGetValue(id, out var t)) t = RobotSetupModel.Fmt(v);
            string nt = GUILayout.TextField(t, field, GUILayout.Width(80f));
            if (nt != t || edits.ContainsKey(id)) { edits[id] = nt; if (RobotSetupModel.TryFloat(nt, out var f)) v = f; }
        }

        async void Apply()
        {
            var cfg = TestModeSession.CustomConfig; var glb = TestModeSession.CustomGlbPath;
            if (cfg == null) return;
            busy = true; message = "套用中…";
            var r = await TestModeSession.UseRobotConfig(cfg, glb);
            message = r == null ? "已套用" : r;
            busy = false;
        }

        async void LoadFile()
        {
            string f = NativeDialogs.OpenFile("選擇機器人 GLB 或設定檔 JSON", "機器人 (*.glb;*.json)\0*.glb;*.json\0所有檔案 (*.*)\0*.*\0");
            if (string.IsNullOrEmpty(f)) return;
            busy = true; message = "載入中…";
            try
            {
                string json = f;
                if (f.EndsWith(".glb", System.StringComparison.OrdinalIgnoreCase))
                {
                    json = Path.ChangeExtension(f, ".json");
                    if (!File.Exists(json))
                    {
                        // 新模型：先建一份空設定，之後用零件清單指定
                        RobotSetupModel.NewForGlb(Path.GetFileName(f)).Save(json);
                        message = "新模型：已建立設定檔 " + Path.GetFileName(json);
                    }
                }
                var r = await TestModeSession.UseCustomRobot(json);
                if (r != null) message = r; else if (!message.StartsWith("新模型")) message = "已載入";
                selected = null; edits.Clear();
            }
            catch (System.Exception e) { message = e.Message; }
            busy = false;
        }

        void Save()
        {
            var cfg = TestModeSession.CustomConfig; var path = TestModeSession.ConfigPath;
            if (cfg == null || string.IsNullOrEmpty(path)) return;
            var errs = cfg.Validate();
            if (errs.Count > 0) { message = string.Join("; ", errs); return; }
            try { cfg.Save(path); message = "已儲存：" + path; } catch (System.Exception e) { message = "儲存失敗：" + e.Message; }
        }

        // 在畫面上點模型：用零件外框做射線檢測（不加碰撞體，免得影響物理）
        void Update()
        {
            if (!expanded || busy || MenuSystem.Blocking) return;
            var model = TestModeSession.Custom?.Model;
            var cam = Camera.main;
            if (model == null || cam == null) return;
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
            float scale = Screen.height / 1080f;
            Vector2 mp = mouse.position.ReadValue();
            if (mp.x < X0 * scale || mp.x > (X0 + W) * scale) PickAt(model, cam, mp);
        }

        void PickAt(LoadedRobotModel model, Camera cam, Vector3 mouse)
        {
            var ray = cam.ScreenPointToRay(mouse);
            float best = float.MaxValue; string hit = null;
            foreach (var p in model.Parts)
            {
                var r = p.Transform.GetComponent<Renderer>();
                if (r == null) continue;
                if (r.bounds.IntersectRay(ray, out float d) && d < best) { best = d; hit = p.Path; }
            }
            if (hit != null) selected = hit;
        }

        void OnGUI()
        {
            if (MenuSystem.Blocking || !TestModeSession.Active) return;
            EnsureStyles();
            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            if (!expanded)
            {
                if (GUI.Button(new Rect(X0, 20f, 220f, 38f), "▶ 機器人設定", btn)) expanded = true;
                return;
            }

            var cfg = TestModeSession.CustomConfig;
            var model = TestModeSession.Custom?.Model;
            GUILayout.BeginArea(new Rect(X0, 20f, W, 1040f), box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("機器人設定", header);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("收起", btn, GUILayout.Width(70f), GUILayout.Height(28f))) expanded = false;
            GUILayout.EndHorizontal();
            GUILayout.Label(cfg == null ? "目前：內建車" : $"目前：{cfg.Name}（{Path.GetFileName(TestModeSession.CustomGlbPath)}）", dim);
            if (message.Length > 0) GUILayout.Label(message, message.StartsWith("已") ? dim : warn);

            GUILayout.BeginHorizontal();
            bool locked = SessionActive;
            if (locked) GUILayout.Label("OpMode 執行中：先 STOP 才能換機器人或套用設定", warn);
            if (Button("載入 GLB / JSON…", !locked)) LoadFile();
            if (Button("使用內建車", cfg != null && !locked)) { TestModeSession.UseBuiltinRobot(); selected = null; message = ""; }
            GUILayout.EndHorizontal();
            if (cfg == null || model == null) { GUILayout.EndArea(); return; }

            GUILayout.BeginHorizontal();
            if (Button("套用（重建機器人）", !locked)) Apply();
            if (Button("儲存 JSON")) Save();
            GUILayout.EndHorizontal();
            var errs = cfg.Validate();
            foreach (var e in errs) GUILayout.Label("⚠ " + e, err);

            bodyScroll = GUILayout.BeginScrollView(bodyScroll);
            GUILayout.Label("零件（在畫面上點模型，或從清單選）", small);
            partScroll = GUILayout.BeginScrollView(partScroll, GUILayout.Height(190f));
            foreach (var p in model.Parts)
            {
                if (p.Transform.GetComponent<Renderer>() == null) continue;
                var pc = cfg.FindPart(p.Path);
                string tag = pc == null || pc.Role == PartRole.Cosmetic ? "" : $"  [{pc.Role}{(string.IsNullOrEmpty(pc.HardwareName) ? "" : " " + pc.HardwareName)}]";
                if (Button(p.Path + tag, true, p.Path == selected)) selected = p.Path;
            }
            GUILayout.EndScrollView();

            if (selected != null) PartEditor(cfg, selected);

            GUILayout.Space(8f);
            GUILayout.Label("整車", header);
            float mass = cfg.MassKg; if (FloatField("mass", "重量 (kg)", ref mass)) cfg.MassKg = Mathf.Max(1f, mass);
            float cap = cfg.Capacity; if (FloatField("cap", "容量（顆）", ref cap)) cfg.Capacity = Mathf.Max(0, Mathf.RoundToInt(cap));
            float inertia = cfg.FlywheelInertiaKgM2; if (FloatField("fwj", "飛輪慣量 (kg·m²)", ref inertia)) cfg.FlywheelInertiaKgM2 = Mathf.Max(1e-6f, inertia);
            cfg.AutoCollision = GUILayout.Toggle(cfg.AutoCollision, "碰撞盒由模型外框自動產生", text);
            if (!cfg.AutoCollision) { Vec3Field("cc", "碰撞盒中心", ref cfg.CollisionCenter); Vec3Field("cs", "碰撞盒大小", ref cfg.CollisionSize); }
            Vec3Field("ic", "吸球口中心（車身座標，m）", ref cfg.IntakeCenter);
            Vec3Field("is", "吸球口大小", ref cfg.IntakeSize);
            Vec3Field("lp", "發射口位置", ref cfg.LauncherPosition);
            Vec3Field("ld", "發射方向", ref cfg.LauncherDirection);
            float sc = cfg.ModelScale; if (FloatField("scale", "模型縮放（mm 匯出填 0.001）", ref sc) && sc > 0f) cfg.ModelScale = sc;
            Vec3Field("rot", "模型旋轉（度）", ref cfg.ModelRotationEuler);

            GUILayout.Space(8f);
            GUILayout.Label("壓縮量查表（伺服角度° → 出球效率）", small);
            for (int i = 0; i < cfg.Compression.Count; i++)
            {
                GUILayout.BeginHorizontal();
                var row = cfg.Compression[i];
                Compact("ca" + i, ref row.Angle); Compact("ce" + i, ref row.Efficiency);
                if (GUILayout.Button("－", btn, GUILayout.Width(30f))) { RobotSetupModel.RemoveCompressionRow(cfg, i); edits.Clear(); GUILayout.EndHorizontal(); break; }
                GUILayout.EndHorizontal();
            }
            if (Button("＋ 新增一列")) RobotSetupModel.AddCompressionRow(cfg);
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            DrawSelectionMarker(model, scale);
        }

        void PartEditor(RobotConfig cfg, string path)
        {
            var p = cfg.FindPart(path);
            GUILayout.Space(6f);
            GUILayout.Label("選到：" + path, text);
            if (p == null) { if (Button("設定這個零件")) RobotSetupModel.GetOrAdd(cfg, path); return; }
            GUILayout.BeginHorizontal();
            if (Button("角色：" + p.Role + "（點擊切換）")) { RobotSetupModel.CycleRole(cfg, p); edits.Clear(); }
            if (Button("改回純外觀")) { RobotSetupModel.Remove(cfg, path); edits.Clear(); GUILayout.EndHorizontal(); return; }
            GUILayout.EndHorizontal();
            if (p.Role == PartRole.Wheel && Button("輪子位置：" + p.Corner + "（點擊切換）")) RobotSetupModel.CycleCorner(p);
            if (p.Role != PartRole.Cosmetic && p.Role != PartRole.Wheel)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("硬體名稱", small, GUILayout.Width(150f));
                p.HardwareName = GUILayout.TextField(p.HardwareName ?? "", field, GUILayout.Width(200f));
                GUILayout.EndHorizontal();
            }
            if (p.Role != PartRole.Cosmetic && p.Role != PartRole.Servo)
            {
                if (Button("馬達：" + p.MotorId + "（點擊切換）")) RobotSetupModel.CycleMotor(p);
                float g = p.GearRatio; if (FloatField("gear" + path, "齒輪比（馬達:輸出）", ref g) && g > 0f) p.GearRatio = g;
                float r = p.RadiusM; if (FloatField("rad" + path, "半徑 (m)", ref r) && r > 0f) p.RadiusM = r;
            }
            if (p.Role != PartRole.Cosmetic && p.Role != PartRole.Wheel) p.Reversed = GUILayout.Toggle(p.Reversed, "機構方向相反（正功率往外）", text);
            if (p.Role == PartRole.Wheel) GUILayout.Label("底盤輪：馬達固定 goBILDA 312 rpm、齒比 1；反向請在程式裡 setDirection", small);
            if (p.Role != PartRole.Cosmetic) Vec3Field("axis" + path, "旋轉軸（零件本地）", ref p.SpinAxis);
        }

        void DrawSelectionMarker(LoadedRobotModel model, float scale)
        {
            if (selected == null) return;
            var t = model.Find(selected); var cam = Camera.main;
            if (t == null || cam == null) return;
            var r = t.GetComponent<Renderer>();
            if (r == null) return;
            var sp = cam.WorldToScreenPoint(r.bounds.center);
            if (sp.z <= 0f) return;
            float x = sp.x / scale, y = (Screen.height - sp.y) / scale;
            GUI.Label(new Rect(x - 6f, y - 14f, 400f, 30f), "◆ " + selected.Split('/').Last(), warn);
        }
    }
}

using UnityEngine;
using UnityEngine.InputSystem;

namespace FtcSim
{
    // 測試模式(設計文件 5.6):無時間限制;可隨時重置機器人、重置球、暫停;可選擇是否擺放遊戲物件。
    // 內建開車:DrivePowers(-g1.left_stick_y, g1.left_stick_x, g1.right_stick_x)。
    // back = 重置機器人;guide 或 Esc = 暫停選單(重置機器人 / 重置球 / 有無遊戲物件 / 回主畫面)。
    // 一般手把的 Input System 讀不到 guide(Home)鍵,所以手把的 start 也開暫停選單(內建車沒用到 start)。
    public static class TestModeSession
    {
        public static Alliance RobotAlliance = Alliance.Red;
        public static bool PiecesEnabled = true;   // 有無遊戲物件(下次 ResetPieces 生效)
        public static MecanumChassis Robot { get; private set; }
        public static GameObject RobotObject { get; private set; }
        /// <summary>目前使用的機器人設定（null = 內建車）。</summary>
        public static RobotConfig CustomConfig { get; private set; }
        public static ConfiguredRobot Custom { get; private set; }
        public static InputRouter Router { get; private set; }
        public static bool Active { get; private set; }
        public static FtcGamepadState LastGamepad1;
        /// <summary>隊上程式驅動（Driver Station 面板）。啟用時內建開車讓位，也不攔截手把的 back / start（隊上程式會用）。</summary>
        public static FtcSim.Bridge.RobotLink Link { get; private set; }
        public static bool ProgramMode => Link != null && Link.Enabled;

        static bool paused;
        public static bool Paused
        {
            get => paused;
            set { paused = value; Time.timeScale = value ? 0f : 1f; }
        }

        static GameObject driverGo;

        public static void Begin()
        {
            End();
            if (FieldBuilder.Root == null) FieldBuilder.Build();
            Hive.EnsureBuilt();
            Router = new InputRouter
            {
                Gamepad1Source = SettingsStore.Gamepad1Source,
                Gamepad2Source = SettingsStore.Gamepad2Source,
                PadSource = new FallbackPadSource(),
            };
            var builtin = BuiltinRobot.Create(RobotAlliance);
            RobotObject = builtin.gameObject;
            Robot = builtin.Chassis;
            CustomConfig = null; Custom = null;
            GamePieceManager.PreloadAlliance = RobotAlliance;
            ResetPieces();
            driverGo = new GameObject("TestModeDriver");
            driverGo.AddComponent<TestModeDriver>();
            Link = driverGo.AddComponent<FtcSim.Bridge.RobotLink>();
            Link.Chassis = Robot; Link.Router = Router;
            if (!Application.isBatchMode)
            {
                driverGo.AddComponent<TestHud>(); driverGo.AddComponent<DriverStationPanel>(); driverGo.AddComponent<RobotSetupPanel>();
            }
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null) { rig.Target = RobotObject.transform; rig.Orbit = false; rig.DriverAlliance = RobotAlliance; }
            Paused = false;
            Active = true;
            if (!Application.isBatchMode)
            {
                // 記住上次的機器人：檔案不在就維持內建車
                string last = PlayerPrefs.GetString(RobotPrefKey, "");
                if (!string.IsNullOrEmpty(last) && System.IO.File.Exists(last)) _ = UseCustomRobot(last);
            }
        }

        public static void End()
        {
            if (Link != null && Link.Enabled) Link.Disable();
            Link = null;
            if (driverGo != null) Object.Destroy(driverGo);
            driverGo = null;
            if (RobotObject != null) { RobotObject.SetActive(false); Object.Destroy(RobotObject); }
            RobotObject = null; Robot = null; Custom = null; CustomConfig = null;
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null) { rig.Target = null; rig.Orbit = true; }
            if (Active) Paused = false;
            Active = false;
        }

        public const string RobotPrefKey = "robotjson";
        public static string ConfigPath { get; private set; }

        /// <summary>載入 GLB + JSON 設定並取代目前的車。失敗時保留原本的車並回傳錯誤文字；成功回傳 null（有警告時回傳 "warnings: ..."）。</summary>
        public static async System.Threading.Tasks.Task<string> UseCustomRobot(string jsonPath)
        {
            try
            {
                var cfg = RobotConfig.Load(jsonPath);
                string glb = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(jsonPath)), cfg.GlbFile ?? "");
                var r = await UseRobotConfig(cfg, glb);
                if (r == null || r.StartsWith("warnings")) { ConfigPath = jsonPath; PlayerPrefs.SetString(RobotPrefKey, jsonPath); PlayerPrefs.Save(); }
                return r;
            }
            catch (System.Exception e) { return e.Message; }
        }

        /// <summary>以記憶體中的設定（可能還沒存檔）重建機器人，GLB 重新載入。</summary>
        public static async System.Threading.Tasks.Task<string> UseRobotConfig(RobotConfig cfg, string glbPath)
        {
            if (!Active) return "test mode not active";
            if (ProgramMode && Link.Model != null && Link.Model.SessionActive) return "OpMode is running: STOP before changing the robot";
            try
            {
                var errs = cfg.Validate();
                if (errs.Count > 0) return string.Join("; ", errs);
                var model = await RobotModelLoader.LoadAsync(glbPath, cfg);
                if (!Active) { Object.Destroy(model.Root); return "test mode ended while loading"; }
                var robot = ConfiguredRobot.Create(model, cfg, RobotAlliance);
                if (RobotObject != null) { RobotObject.SetActive(false); Object.Destroy(RobotObject); }
                RobotObject = robot.gameObject; Robot = robot.Chassis; Custom = robot; CustomConfig = cfg; CustomGlbPath = glbPath;
                if (Link != null) { Link.Chassis = Robot; Link.Aux = robot.Mechanisms; }
                var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
                if (rig != null) rig.Target = RobotObject.transform;
                return robot.Warnings.Count > 0 ? "warnings: " + string.Join("; ", robot.Warnings) : null;
            }
            catch (System.Exception e) { return e.Message; }
        }

        public static string CustomGlbPath { get; private set; }

        /// <summary>回到內建車。</summary>
        public static void UseBuiltinRobot()
        {
            if (!Active) return;
            if (ProgramMode && Link.Model != null && Link.Model.SessionActive) return;
            var b = BuiltinRobot.Create(RobotAlliance);
            if (RobotObject != null) { RobotObject.SetActive(false); Object.Destroy(RobotObject); }
            RobotObject = b.gameObject; Robot = b.Chassis; Custom = null; CustomConfig = null; CustomGlbPath = null; ConfigPath = null;
            if (Link != null) { Link.Chassis = Robot; Link.Aux = null; }
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null) rig.Target = RobotObject.transform;
            PlayerPrefs.DeleteKey(RobotPrefKey); PlayerPrefs.Save();
        }

        public static void ResetRobot()
        {
            if (Robot == null) return;
            BuiltinRobot.StartPose(RobotAlliance, out var xz, out var h);
            Robot.SetPose(xz, h);
            for (int i = 0; i < 4; i++) Robot.WheelPower[i] = 0f;
        }

        // 有遊戲物件:照手冊開場擺放(含機器人預載);沒有:清空球,HIVE 回開場姿勢
        public static void ResetPieces()
        {
            if (PiecesEnabled) GamePieceManager.ResetToMatchStart(true);
            else
            {
                GamePieceManager.ClearAll();
                Hive.EnsureBuilt();
                Hive.ResetAllToMatchStart();
            }
        }

        // 手把來源 = 第一/第二支手把但沒接上時改讀鍵盤(只有鍵盤也能開)。情境測試的 SetFake 在 InputRouter 先處理,不受影響。
        public class FallbackPadSource : IPadSource
        {
            readonly InputSystemPadSource pads = new InputSystemPadSource();
            readonly InputSystemKeyboardSource kb = new InputSystemKeyboardSource();
            public static bool IsConnected(int padIndex) => padIndex >= 0 && padIndex < Gamepad.all.Count;
            public RawPad Get(int padIndex) => IsConnected(padIndex) ? pads.Get(padIndex) : KeyboardMap.ToRaw(kb);
        }

        // 每幀讀 gamepad1 → 四輪功率;按鍵用前一幀狀態抓按下瞬間
        class TestModeDriver : MonoBehaviour
        {
            // 起始視為「按住」：進入測試模式時 Enter 仍按著，不能立刻觸發暫停
            bool prevBack = true, prevPause = true;

            void Update()
            {
                if (Robot == null || Router == null) return;
                bool blocked = Paused || MenuSystem.Blocking;
                var g1 = Router.Read(1);
                LastGamepad1 = g1;
                bool program = ProgramMode;
                if (!program)
                {
                    var p = blocked ? (0f, 0f, 0f, 0f) : MecanumKinematics.DrivePowers(-g1.left_stick_y, g1.left_stick_x, g1.right_stick_x);
                    Robot.WheelPower[0] = p.Item1; Robot.WheelPower[1] = p.Item2; Robot.WheelPower[2] = p.Item3; Robot.WheelPower[3] = p.Item4;
                    Robot.Brake = true;
                }

                bool back = g1.back && !program;   // 隊上程式模式：back / start 是給 OpMode 用的
                var kb = Keyboard.current;
                // 同一幀選單剛用 Esc 關掉時不要又打開
                bool esc = kb != null && kb.escapeKey.wasPressedThisFrame && MenuSystem.LastCloseFrame != Time.frameCount;
                bool pause = !program && (g1.guide || g1.start);
                if (!blocked)
                {
                    if (back && !prevBack) ResetRobot();
                    if ((esc || (pause && !prevPause)) && MenuSystem.I != null) MenuSystem.I.ShowPause();
                }
                // 選單開著時鎖住：按鍵要先放開，關閉選單後才會再觸發（避免按 Enter 繼續又跳回暫停）
                if (blocked) { prevBack = true; prevPause = true; }
                else { prevBack = back; prevPause = pause; }
            }
        }
    }
}

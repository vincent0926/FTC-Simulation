using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FtcSim.Bridge;
using UnityEngine;

namespace FtcSim
{
    // 情境 -robottest:參考機器人(GLB + JSON)走和隊上模型相同的匯入路徑。
    //  1) 載入成功、設定檢查通過、沒有警告;所有設定裡的零件都在模型裡找得到
    //  2) 輪距/軸距由輪子位置推出;碰撞盒 = 模型外框、貼地;底盤 12 kg
    //  3) 額外裝置依設定順序 intake / flywheel / feeder / compression(馬達 3、伺服 1)
    //  4) 內建開車:全速向前 1.5 s,最高速度在 0.048·312·2π/60 的 80%–105%
    //
    // 情境 -launchtest:吸球 → 存球 → 發射 → 進 CELL(設計文件階段 3 完成標準)。不經過 Java,直接下指令給機構。
    //  1) 滾輪沒轉時球不會被吸進去;打開滾輪後被吸進、存球 = 1、球從畫面消失
    //  2) 飛輪加速到穩定轉速;送球輪轉動 → 發射 1 顆,飛輪掉速
    //  3) 出球速度由壓縮量伺服決定(測試依目標位置算出需要的伺服位置);球進紅方朝上 CELL
    //  4) 沒有飛輪轉速時送球輪轉動不會出球
    // 情境 -launchopmode:同 -launchtest,但控制改由真的 Java OpMode(Tools/sample-teamcode/shooter/ShooterSample)經橋接下指令:
    //  A = 吸球、Y = 飛輪、X = 送球、左扳機 = 壓縮量伺服位置;並檢查飛輪速度 getVelocity 與 Telemetry 回傳。
    public class RobotImportTest : MonoBehaviour
    {
        public static string ReferenceJson => Path.Combine(Application.streamingAssetsPath, "robots", "reference", "reference.json");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SimBootstrap.RegisterScenario("-robottest", () => Start("robottest", 60f));
            SimBootstrap.RegisterScenario("-launchtest", () => Start("launchtest", 90f));
            SimBootstrap.RegisterScenario("-launchopmode", () => Start("launchopmode", 240f));
        }

        static void Start(string name, float timeout)
        {
            SimBootstrap.ScenarioTimeoutSeconds = timeout;
            InputRouter.ClearFakes();
            TestModeSession.PiecesEnabled = false;
            TestModeSession.Begin();
            var t = new GameObject("RobotImportTest").AddComponent<RobotImportTest>();
            t.mode = name;
        }

        string mode;
        static IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate(); }

        IEnumerator Start()
        {
            var data = new Dictionary<string, object>();
            var fails = new List<string>();
            if (TestModeSession.Router == null) { ScenarioResult.Fail(mode, "no test mode session", data); yield break; }
            TestModeSession.Router.Gamepad1Source = GamepadSource.Pad1;
            TestModeSession.Router.Gamepad2Source = GamepadSource.SameAsGamepad1;
            yield return Wait(0.3f);

            var task = TestModeSession.UseCustomRobot(ReferenceJson);
            yield return new WaitUntil(() => task.IsCompleted);
            string err = task.Result;
            data["loadMessage"] = err;
            if (err != null) { InputRouter.ClearFakes(); ScenarioResult.Fail(mode, "UseCustomRobot: " + err, data); yield break; }
            var robot = TestModeSession.Custom;
            if (robot == null) { ScenarioResult.Fail(mode, "Custom robot is null", data); yield break; }

            if (mode == "robottest") yield return RunRobotTest(robot, data, fails);
            else yield return RunLaunchTest(robot, data, fails);

            InputRouter.ClearFakes();
            if (fails.Count == 0) ScenarioResult.Pass(mode, data); else ScenarioResult.Fail(mode, string.Join("; ", fails), data);
        }

        IEnumerator RunRobotTest(ConfiguredRobot robot, Dictionary<string, object> data, List<string> fails)
        {
            var cfg = robot.Config; var ch = robot.Chassis;
            foreach (var p in cfg.Parts) if (robot.Model.Find(p.NodePath) == null) fails.Add("part not found: " + p.NodePath);
            if (robot.Warnings.Count > 0) fails.Add("warnings: " + string.Join("; ", robot.Warnings));
            data["halfTrack"] = ch.HalfTrack; data["halfWheelbase"] = ch.HalfWheelbase; data["mass"] = ch.Mass;
            if (Mathf.Abs(ch.HalfTrack - 0.205f) > 0.01f) fails.Add($"halfTrack {ch.HalfTrack:0.000} != 0.205");
            if (Mathf.Abs(ch.HalfWheelbase - 0.16f) > 0.01f) fails.Add($"halfWheelbase {ch.HalfWheelbase:0.000} != 0.16");
            if (Mathf.Abs(ch.Mass - 12f) > 1e-3f) fails.Add("mass " + ch.Mass);
            var col = robot.GetComponent<BoxCollider>();
            data["collider"] = col.size.ToString();
            if (col.size.x > 0.4572f + 0.01f || col.size.z > 0.4572f + 0.01f || col.size.x < 0.3f) fails.Add("collider size " + col.size);
            var bottom = robot.transform.TransformPoint(col.center - new Vector3(0, col.size.y / 2f, 0)).y;
            data["colliderBottomY"] = bottom;
            if (Mathf.Abs(bottom) > 0.02f) fails.Add($"collider bottom at y={bottom:0.000} (should sit on the floor)");

            var mech = robot.Mechanisms;
            var names = mech.Devices.Select(d => d.Name + ":" + d.Kind).ToArray();
            data["devices"] = names;
            string[] want = { "intake:0", "flywheel:0", "feeder:0", "compression:1" };
            if (!names.SequenceEqual(want)) fails.Add("devices = " + string.Join(",", names));

            // 開車
            float expected = 0.048f * 312f * 2f * Mathf.PI / 60f;
            ch.SetPose(new Vector2(-1.55f, 1.1f), 0f);
            yield return Wait(0.3f);
            InputRouter.SetFake(1, new RawPad { Connected = true, LeftStick = new Vector2(0f, 1f) });
            float maxV = 0f;
            for (float t = 0; t < 1.5f; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                maxV = Mathf.Max(maxV, new Vector2(ch.Velocity.x, ch.Velocity.z).magnitude);
            }
            InputRouter.SetFake(1, default);
            data["maxSpeed"] = maxV; data["expectedTopSpeed"] = expected;
            if (maxV < expected * 0.8f || maxV > expected * 1.05f) fails.Add($"top speed {maxV:0.000} not within 80-105% of {expected:0.000}");
            // 輪子外觀有在轉
            var fl = robot.Model.Find("Wheel_FL");
            data["wheelFlRotation"] = fl.localRotation.eulerAngles.ToString();
        }

        static float ParseTel(string tel, string key)
        {
            foreach (var line in tel.Split('\n'))
            {
                int i = line.IndexOf(key, System.StringComparison.Ordinal);
                if (i < 0) continue;
                var v = line.Substring(i + key.Length).TrimStart(' ', ':', '=');
                if (float.TryParse(v.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f)) return f;
            }
            return float.NaN;
        }

        static Protocol.MotorCmd Cmd(float p) => new Protocol.MotorCmd { Power = p, RunMode = 1, ZeroPower = 0 };

        bool viaJava;
        void Drive(RobotMechanisms m, float intake, float flywheel, float feeder, float servo)
        {
            if (!viaJava) { m.Apply(new[] { Cmd(intake), Cmd(flywheel), Cmd(feeder), Cmd(servo) }, 0); return; }
            // 經由真的 OpMode:A = 吸球、Y(North) = 飛輪、X(West) = 送球、左扳機 = 壓縮量位置
            InputRouter.SetFake(1, new RawPad { Connected = true, South = intake > 0.5f, North = flywheel > 0f, West = feeder > 0.5f, LT = servo > 0f ? Mathf.Clamp01(servo * (1f - InputRouter.Deadzone) + InputRouter.Deadzone) : 0f });   // 反推 InputRouter 的死區換算
        }

        IEnumerator StartOpMode(List<string> fails, Dictionary<string, object> data)
        {
            var link = TestModeSession.Link;
            link.Enable();
            float end = Time.realtimeSinceStartup + 30f;
            while (link.Status != RobotLink.HostStatus.Ready && link.Status != RobotLink.HostStatus.Failed && Time.realtimeSinceStartup < end) yield return null;
            if (link.Status != RobotLink.HostStatus.Ready) { fails.Add("Java host not ready: " + link.StatusText); yield break; }
            var m = link.Model;
            m.TeamCodeDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(link.Paths.SampleTeamCode, "..", "shooter"));
            m.Compile();
            end = Time.realtimeSinceStartup + 90f;
            while (m.State != DsState.Ready && m.State != DsState.CompileFailed && Time.realtimeSinceStartup < end) yield return null;
            if (m.State != DsState.Ready) { fails.Add("compile failed: " + m.CompileText); yield break; }
            const string Cls = "org.firstinspires.ftc.teamcode.sample.ShooterSample";
            if (m.OpModes.Find(o => o.ClassName == Cls) == null) { fails.Add("ShooterSample not listed"); yield break; }
            m.Select(Cls); m.Init();
            end = Time.realtimeSinceStartup + 30f;
            while (m.State != DsState.Inited && m.State != DsState.Error && Time.realtimeSinceStartup < end) yield return null;
            if (m.State != DsState.Inited) { fails.Add("INIT failed: " + m.ErrorText); yield break; }
            viaJava = true;
            InputRouter.SetFake(1, new RawPad { Connected = true });
            m.Start();
            end = Time.realtimeSinceStartup + 10f;
            while (m.State != DsState.Running && Time.realtimeSinceStartup < end) yield return null;
            if (m.State != DsState.Running) fails.Add("START failed: " + m.ErrorText);
        }

        IEnumerator RunLaunchTest(ConfiguredRobot robot, Dictionary<string, object> data, List<string> fails)
        {
            var mech = robot.Mechanisms; var ch = robot.Chassis; var cfg = robot.Config;
            var red = Hive.Get(Alliance.Red);
            if (red == null || red.Detector == null) { fails.Add("no red HIVE"); yield break; }
            if (mode == "launchopmode")
            {
                yield return StartOpMode(fails, data);
                if (fails.Count > 0) yield break;
            }
            GamePieceManager.ClearAll();
            Hive.ResetAllToMatchStart();
            int upCell = red.UpCell;

            // 車停在朝上 CELL 那一側、車頭朝 CELL(沿 HIVE 長軸)
            float sign = Hive.CellSign(upCell);
            float px = red.transform.position.x;
            float standoff = 1.5f;   // 車中心離樞軸沿長軸的距離
            ch.SetPose(new Vector2(px, sign * standoff), sign > 0 ? -Mathf.PI / 2f : Mathf.PI / 2f);
            yield return Wait(0.4f);

            // ---- 1) 吸球 ----
            float r = PhysicsConfig.Current.Piece(GamePieceKind.Pollen).Diameter / 2f;
            Vector3 fwd = ch.transform.forward;
            Vector3 ballPos = ch.transform.position + fwd * 0.262f + Vector3.up * r;
            var ball = GamePieceManager.Spawn(GamePieceKind.Pollen, ballPos, Vector3.zero);
            Drive(mech, 0f, 0f, 0f, -1f);
            yield return Wait(0.6f);
            data["intakeIdleCount"] = mech.Storage.Count;
            if (mech.Storage.Count != 0) fails.Add("ball absorbed with the intake off");
            Drive(mech, 1f, 0f, 0f, -1f);
            float t0 = Time.time;
            while (mech.Storage.Count == 0 && Time.time - t0 < 3f) yield return new WaitForFixedUpdate();
            data["intakeTime"] = Time.time - t0;
            if (mech.Storage.Count != 1) fails.Add("intake did not store the ball (count " + mech.Storage.Count + ")");
            if (mech.Intaken != 1) fails.Add("Intaken = " + mech.Intaken);
            if (ball != null && ball.gameObject.activeInHierarchy) fails.Add("stored ball is still in the scene");
            Drive(mech, 0f, 0f, 0f, -1f);
            if (fails.Count > 0) yield break;

            // ---- 4) 先驗證:飛輪沒轉、送球輪轉 → 不出球 ----
            Drive(mech, 0f, 0f, 1f, -1f);
            yield return Wait(0.8f);
            data["launchedWithoutFlywheel"] = mech.Launched;
            if (mech.Launched != 0) fails.Add("launched with the flywheel stopped");

            // ---- 2) 飛輪加速 ----
            Drive(mech, 0f, 0.4f, 0f, -1f);
            yield return Wait(6.0f);
            float omega0 = mech.FlywheelOmega;
            data["flywheelOmega"] = omega0;
            if (omega0 * cfg.FindByHardware("flywheel").RadiusM < MechanismMath.LaunchMinSurfaceSpeed) { fails.Add("flywheel did not spin up"); yield break; }
            if (viaJava)
            {
                // getVelocity（ticks/s）= ω / 2π · 28 tick/rev（gobilda-5203-6000）
                float expectedVel = omega0 / (2f * Mathf.PI) * 28f;
                var tel = TestModeSession.Link.Model.Telemetry ?? "";
                data["telemetry"] = tel;
                float vel = ParseTel(tel, "fwVel");
                data["fwVelFromJava"] = vel; data["fwVelExpected"] = expectedVel;
                if (Mathf.Abs(vel - expectedVel) > 0.1f * expectedVel) fails.Add($"getVelocity {vel:0.0} vs expected {expectedVel:0.0}");
                if (ParseTel(tel, "fwPos") <= 0f) fails.Add("flywheel encoder position did not advance");
            }

            // ---- 3) 依目標位置算出需要的壓縮量 ----
            Vector3 target = red.transform.TransformPoint(new Vector3(0f, 0.12f, sign * 0.40f));
            Vector3 origin = ch.transform.TransformPoint(cfg.LauncherPosition);
            Vector3 flat = new Vector3(target.x - origin.x, 0f, target.z - origin.z);
            float d = flat.magnitude, dh = target.y - origin.y;
            float theta = Mathf.Asin(Mathf.Clamp(cfg.LauncherDirection.normalized.y, -1f, 1f));
            float g = Physics.gravity.magnitude;
            float denom = 2f * Mathf.Cos(theta) * Mathf.Cos(theta) * (d * Mathf.Tan(theta) - dh);
            float v = denom > 0f ? Mathf.Sqrt(g * d * d / denom) : 0f;
            float surface = omega0 * cfg.FindByHardware("flywheel").RadiusM;
            float eff = v / surface;
            float effMin = cfg.CompressionEfficiency(0f), effMax = cfg.CompressionEfficiency(180f);
            data["targetDistance"] = d; data["targetDh"] = dh; data["neededSpeed"] = v; data["surfaceSpeed"] = surface; data["neededEfficiency"] = eff;
            if (v <= 0f || eff < effMin || eff > effMax) { fails.Add($"target not reachable: v={v:0.00} eff={eff:0.00} (table {effMin:0.00}..{effMax:0.00})"); yield break; }
            float servoPos = Mathf.Clamp01((eff - effMin) / (effMax - effMin));   // 預設表為線性,位置與角度成正比
            data["servoPos"] = servoPos;
            data["arrivalDescentDeg"] = Mathf.Atan(Mathf.Tan(theta) - 2f * dh / d) * Mathf.Rad2Deg;
            Drive(mech, 0f, 0.4f, 0f, servoPos);
            yield return Wait(0.3f);

            // ---- 發射 ----
            Drive(mech, 0f, 0.4f, 1f, servoPos);
            var seen = new HashSet<GamePiece>(GamePieceManager.All);
            GamePiece shot = null;
            for (float t = 0; t < 1.5f && shot == null; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                foreach (var p in GamePieceManager.All) if (p != null && !seen.Contains(p)) { shot = p; break; }
            }
            Drive(mech, 0f, 0.4f, 0f, servoPos);
            if (shot == null) { fails.Add("no ball launched"); yield break; }
            data["launched"] = mech.Launched; data["exitSpeed"] = mech.LastExitSpeed;
            if (mech.Launched != 1) fails.Add("Launched = " + mech.Launched);
            if (Mathf.Abs(mech.LastExitSpeed - v) > 0.05f * v) fails.Add($"exit speed {mech.LastExitSpeed:0.00} vs needed {v:0.00}");
            if (mech.Storage.Count != 0) fails.Add("storage not empty after launch");
            yield return Wait(0.05f);
            data["flywheelOmegaAfter"] = mech.FlywheelOmega;
            if (mech.FlywheelOmega >= omega0 - 0.5f) fails.Add($"flywheel did not slow down on launch ({omega0:0.0} -> {mech.FlywheelOmega:0.0})");

            bool inCell = false; float maxY = 0f; var closest = float.MaxValue;
            for (float t = 0; t < 4f && !inCell; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                if (shot == null || shot.Body == null) break;
                maxY = Mathf.Max(maxY, shot.Body.position.y);
                closest = Mathf.Min(closest, Vector3.Distance(shot.Body.position, target));
                inCell = red.InCell(upCell, shot.Body.position);
            }
            yield return Wait(1.0f);   // 還要留在 CELL 裡
            bool stays = shot != null && shot.Body != null && red.InCell(Hive.Get(Alliance.Red).UpCell == upCell ? upCell : red.UpCell, shot.Body.position);
            data["apexY"] = maxY; data["closestToTarget"] = closest; data["enteredCell"] = inCell; data["staysInCell"] = stays;
            if (!inCell) fails.Add($"ball did not enter CELL {upCell} (closest {closest:0.00} m, apex {maxY:0.00} m)");
            else if (!stays) fails.Add("ball entered the CELL but did not stay");
        }
    }
}

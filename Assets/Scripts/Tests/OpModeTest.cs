using System;
using System.Collections;
using System.Collections.Generic;
using FtcSim.Bridge;
using UnityEngine;

namespace FtcSim
{
    // 情境 -opmodetest（端到端）：在建置好的 exe 裡啟動真的 Java 機器人程序，編譯並執行 FTCLib 範例 TeamCode，
    // 推 left_stick_y=-1，確認車往 +x 前進（手把符號、mountSign、Direction、物理整條路徑），STOP 後車停下、Java 程序結束。
    public class OpModeTest : MonoBehaviour
    {
        const string Name = "opmodetest";
        const string FtcLib = "org.firstinspires.ftc.teamcode.sample.FtcLibMecanumTeleOp";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => SimBootstrap.RegisterScenario("-" + Name, () =>
        {
            SimBootstrap.ScenarioTimeoutSeconds = 180f;
            InputRouter.ClearFakes();
            TestModeSession.PiecesEnabled = false;
            TestModeSession.Begin();
            new GameObject("OpModeTest").AddComponent<OpModeTest>();
        });

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
        }

        string failure;

        IEnumerator Until(Func<bool> cond, float realSeconds, string what, Func<string> extra = null)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!cond())
            {
                if (Time.realtimeSinceStartup > end) { failure = $"逾時：{what}" + (extra != null ? "\n" + extra() : ""); yield break; }
                yield return null;
            }
        }

        // 視窗模式才截圖（需要 GPU）：給人看面板版面、中文字型、是否與 HUD 疊在一起
        IEnumerator Shot(string name)
        {
            if (Application.isBatchMode) yield break;
            yield return new WaitForEndOfFrame();
            string dir = System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, "TestResults");
            System.IO.Directory.CreateDirectory(dir);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "opmodetest-" + name + ".png"));
            yield return null; yield return null;
        }

        IEnumerator Start()
        {
            var data = new Dictionary<string, object>();
            var link = TestModeSession.Link;
            var car = TestModeSession.Robot;
            data["headAtRun"] = GitHead(HostPaths.FindRoot(System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."))));
            Func<string> why = () => $"狀態={link.Model?.State} host={link.Status} {link.StatusText}\n錯誤：{link.Model?.ErrorText}\n編譯：{link.Model?.CompileText}\nJava log:\n{link.HostLog}";
            int javaPid = -1;
            try
            {
                TestModeSession.Router.Gamepad1Source = GamepadSource.Pad1;
                TestModeSession.Router.Gamepad2Source = GamepadSource.SameAsGamepad1;

                link.Enable();
                yield return Until(() => link.Status == RobotLink.HostStatus.Ready || link.Status == RobotLink.HostStatus.Failed, 30f, "機器人程序連線", why);
                if (failure == null && link.Status != RobotLink.HostStatus.Ready) failure = "機器人程序無法啟動：" + link.StatusText;
                if (failure != null) goto done;
                var m = link.Model;
                javaPid = link.JavaPid;
                m.TeamCodeDir = link.Paths.SampleTeamCode;
                m.Compile();
                yield return Until(() => m.State == DsState.Ready || m.State == DsState.CompileFailed, 90f, "編譯", why);
                if (failure == null && m.State != DsState.Ready) failure = "編譯失敗：" + m.CompileText;
                if (failure != null) goto done;
                data["opModes"] = m.OpModes.Count;
                yield return Shot("1-ready");
                if (m.OpModes.Find(o => o.ClassName == FtcLib) == null) { failure = "OpMode 清單沒有 FTCLib 範例"; goto done; }

                m.Select(FtcLib);
                m.Init();
                yield return Until(() => m.State == DsState.Inited || m.State == DsState.Error, 30f, "INIT", why);
                if (failure == null && m.State != DsState.Inited) failure = "INIT 失敗：" + m.ErrorText;
                if (failure != null) goto done;

                car.SetPose(new Vector2(-1.55f, 1.1f), 0f);
                InputRouter.SetFake(1, new RawPad { Connected = true, LeftStick = new Vector2(0f, 1f) });   // 往前推：FTC 的 left_stick_y = -1
                yield return Wait(0.3f);
                var p0 = car.transform.position; float h0 = car.HeadingRad;
                m.Start();
                yield return Until(() => m.State == DsState.Running, 10f, "START", why);
                if (failure != null) goto done;

                float maxVx = 0f;
                for (float t = 0f; t < 1.0f; t += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    maxVx = Mathf.Max(maxVx, car.Velocity.x);
                }
                var p1 = car.transform.position;
                float dx = p1.x - p0.x, dz = p1.z - p0.z;
                float drift = Mathf.Abs(Mathf.DeltaAngle(0f, (car.HeadingRad - h0) * Mathf.Rad2Deg));
                data["dx"] = dx; data["dz"] = dz; data["maxVx"] = maxVx; data["headingDriftDeg"] = drift;
                data["tickTimeouts"] = link.TimeoutCount;
                data["telemetry"] = m.Telemetry;
                if (dx < 0.5f) failure = $"車沒有往 +x 前進：dx={dx:0.000} m（預期 > 0.5）";
                else if (Mathf.Abs(dz) > 0.15f) failure = $"側向偏移太大：dz={dz:0.000} m";
                else if (drift > 5f) failure = $"航向漂移 {drift:0.0}°";
                else if (string.IsNullOrEmpty(m.Telemetry)) failure = "沒有收到 Telemetry";
                if (failure != null) goto done;

                yield return Shot("2-running");
                m.Stop();
                yield return Until(() => m.State == DsState.Stopped, 10f, "STOP", why);
                if (failure != null) goto done;
                InputRouter.SetFake(1, new RawPad { Connected = true });
                yield return Wait(1.0f);
                float vAfter = new Vector2(car.Velocity.x, car.Velocity.z).magnitude;
                data["speedAfterStop"] = vAfter;
                yield return Shot("3-stopped");
                if (vAfter > 0.1f) failure = $"STOP 後車沒有停下：{vAfter:0.00} m/s";
                if (failure != null) goto done;

                // ---- 第二段：感測器正負號與「自 INIT 起算」（藍方朝向 π、前一段已把編碼器累計到很大）----
                m.TeamCodeDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(link.Paths.SampleTeamCode, "..", "sensors"));
                m.Compile();
                yield return Until(() => m.State == DsState.Ready || m.State == DsState.CompileFailed, 90f, "編譯 sensors", why);
                if (failure == null && m.State != DsState.Ready) failure = "sensors 編譯失敗：" + m.CompileText;
                if (failure != null) goto done;
                const string Probe = "org.firstinspires.ftc.teamcode.sample.SensorProbe";
                m.Select(Probe);
                car.SetPose(new Vector2(1.55f, -1.1f), Mathf.PI);   // 藍方起點朝向 π：車頭朝 -x
                m.Init();
                yield return Until(() => m.State == DsState.Inited || m.State == DsState.Error, 30f, "INIT sensors", why);
                if (failure == null && m.State != DsState.Inited) failure = "INIT sensors 失敗：" + m.ErrorText;
                if (failure != null) goto done;
                m.Start();
                yield return Until(() => m.State == DsState.Running, 10f, "START sensors", why);
                if (failure != null) goto done;
                yield return Wait(0.2f);
                float yaw0 = Tel(m.Telemetry, "yaw", 0)[0];
                var pos0 = Tel(m.Telemetry, "pos", 4);
                data["yawAtStart"] = yaw0; data["posAtStart"] = string.Join(",", pos0);
                if (Mathf.Abs(yaw0) > 3f) failure = $"yaw 沒有自 INIT 起算：朝向 π 的起點讀到 {yaw0:0.0}°（預期約 0）";
                else if (Array.Exists(pos0, v => Mathf.Abs(v) > 300f)) failure = $"編碼器沒有自 INIT 起算：{string.Join(",", pos0)}（前一段累計了上千 ticks）";
                if (failure != null) goto done;

                InputRouter.SetFake(1, new RawPad { Connected = true, LeftStick = new Vector2(0f, 1f) });   // 前進（朝 -x）
                yield return Wait(1.0f);
                var pos1 = Tel(m.Telemetry, "pos", 4);
                var vel1 = Tel(m.Telemetry, "vel", 2);
                data["posAfterForward"] = string.Join(",", pos1); data["velAfterForward"] = string.Join(",", vel1);
                float mean = (pos1[0] + pos1[1] + pos1[2] + pos1[3]) / 4f;
                foreach (var v in pos1) if (v < 100f || Mathf.Abs(v - mean) > 0.3f * mean) failure = $"前進時四輪 getCurrentPosition 應皆為正且相近：{string.Join(",", pos1)}";
                if (failure == null && (vel1[0] <= 0f || vel1[1] <= 0f)) failure = $"前進時 getVelocity 應為正：{string.Join(",", vel1)}";
                if (failure != null) goto done;

                InputRouter.SetFake(1, new RawPad { Connected = true, RightStick = new Vector2(-1f, 0f) });   // 右搖桿往左 = 逆時針
                yield return Wait(0.6f);
                float yaw1 = Tel(m.Telemetry, "yaw", 0)[0];
                data["yawAfterCcw"] = yaw1;
                if (yaw1 < 10f) failure = $"逆時針轉後 IMU yaw 應為正（>10°）：{yaw1:0.0}°";
                if (failure != null) goto done;
                m.Stop();
                yield return Until(() => m.State == DsState.Stopped, 10f, "STOP sensors", why);
            }
            finally
            {
                InputRouter.ClearFakes();
                if (link != null && link.Enabled) link.Disable();
            }
            done:
            if (failure == null && javaPid > 0)
            {
                yield return Wait(0.5f);
                try { var p = System.Diagnostics.Process.GetProcessById(javaPid); if (!p.HasExited) failure = "Java 程序在關閉後仍存在（孤兒程序）"; }
                catch (ArgumentException) { /* 已結束 */ }
            }
            if (failure == null) ScenarioResult.Pass(Name, data);
            else ScenarioResult.Fail(Name, failure, data);
            if (!Application.isBatchMode) Application.Quit(failure == null ? 0 : 1);   // ScenarioResult 只在 batchmode 才結束程式
        }

        /// <summary>取 telemetry「key : a,b,c」的數值。</summary>
        static float[] Tel(string telemetry, string key, int count)
        {
            foreach (var line in (telemetry ?? "").Split('\n'))
            {
                var l = line.Trim();
                if (!l.StartsWith(key + " : ")) continue;
                var parts = l.Substring(key.Length + 3).Split(',');
                var r = new float[parts.Length];
                for (int i = 0; i < parts.Length; i++) float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r[i]);
                return r;
            }
            return new float[Mathf.Max(1, count)];
        }

        static string GitHead(string root)
        {
            try
            {
                var head = System.IO.File.ReadAllText(System.IO.Path.Combine(root, ".git", "HEAD")).Trim();
                if (!head.StartsWith("ref: ")) return head;
                var f = System.IO.Path.Combine(root, ".git", head.Substring(5).Replace('/', System.IO.Path.DirectorySeparatorChar));
                return System.IO.File.Exists(f) ? System.IO.File.ReadAllText(f).Trim() : head;
            }
            catch (Exception) { return "unknown"; }
        }
    }
}

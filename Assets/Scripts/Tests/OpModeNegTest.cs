using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using FtcSim.Bridge;
using UnityEngine;

namespace FtcSim
{
    // 負面情境與 soak（各自在獨立的 exe 程序、獨立的 Java 程序裡跑）：
    //   -opmodeneg-compile  編譯錯誤：看得到檔名／行號、車不動、關閉後無孤兒 Java
    //   -opmodeneg-throw    OpMode 丟例外：進入 Error、訊息含例外類別、功率歸零
    //   -opmodeneg-stuck    死迴圈：STOP 後 2 s 內 Error(stuck)、功率歸零；同一個 Java 程序再跑正常 OpMode 仍能開車
    //   -opmodesoak <秒>    長跑 FTCLib TeleOp：記憶體不持續上升、telemetry 持續更新、無逾時
    public class OpModeNegTest : MonoBehaviour
    {
        const string FtcLib = "org.firstinspires.ftc.teamcode.sample.FtcLibMecanumTeleOp";
        static string mode, testName;
        static float soakSeconds = 300f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            foreach (var m in new[] { "compile", "throw", "stuck" })
            {
                var mm = m;
                SimBootstrap.RegisterScenario("-opmodeneg-" + mm, () => Begin(mm, "opmodeneg-" + mm, 150f));
            }
            SimBootstrap.RegisterScenario("-opmodesoak", () =>
            {
                soakSeconds = 300f;
                var arg = Args.Value("-opmodesoak");
                if (arg != null && float.TryParse(arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) && s > 0f) soakSeconds = s;
                Begin("soak", "opmodesoak", soakSeconds * 3f + 180f);
            });
        }

        static void Begin(string m, string name, float timeout)
        {
            mode = m; testName = name;
            SimBootstrap.ScenarioTimeoutSeconds = timeout;
            InputRouter.ClearFakes();
            TestModeSession.PiecesEnabled = false;
            TestModeSession.Begin();
            new GameObject("OpModeNegTest").AddComponent<OpModeNegTest>();
        }

        string failure;
        RobotLink link;

        static IEnumerator Wait(float seconds) { for (float t = 0; t < seconds; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate(); }

        string Why() => $"狀態={link.Model?.State} host={link.Status} {link.StatusText}\n錯誤：{link.Model?.ErrorText}\n編譯：{link.Model?.CompileText}\nJava log:\n{link.HostLog}";

        IEnumerator Until(Func<bool> cond, float realSeconds, string what)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!cond())
            {
                if (Time.realtimeSinceStartup > end) { failure = $"逾時：{what}\n{Why()}"; yield break; }
                yield return null;
            }
        }

        IEnumerator Compile(string sampleSubDir)
        {
            var m = link.Model;
            m.TeamCodeDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(link.Paths.SampleTeamCode, "..", sampleSubDir));
            m.Compile();
            yield return Until(() => m.State == DsState.Ready || m.State == DsState.CompileFailed, 90f, "編譯 " + sampleSubDir);
        }

        bool WheelsZero()
        {
            var c = TestModeSession.Robot;
            for (int i = 0; i < 4; i++) if (Mathf.Abs(c.WheelPower[i]) > 1e-4f) return false;
            return true;
        }

        IEnumerator Start()
        {
            var data = new Dictionary<string, object>();
            link = TestModeSession.Link;
            int javaPid = -1;
            try
            {
                TestModeSession.Router.Gamepad1Source = GamepadSource.Pad1;
                TestModeSession.Router.Gamepad2Source = GamepadSource.SameAsGamepad1;
                link.Enable();
                yield return Until(() => link.Status == RobotLink.HostStatus.Ready || link.Status == RobotLink.HostStatus.Failed, 30f, "機器人程序連線");
                if (failure == null && link.Status != RobotLink.HostStatus.Ready) failure = "機器人程序無法啟動：" + link.StatusText;
                if (failure == null)
                {
                    javaPid = link.JavaPid;
                    switch (mode)
                    {
                        case "compile": yield return RunCompile(data); break;
                        case "throw": yield return RunThrow(data); break;
                        case "stuck": yield return RunStuck(data); break;
                        default: yield return RunSoak(data); break;
                    }
                }
            }
            finally
            {
                InputRouter.ClearFakes();
                if (link != null && link.Enabled) link.Disable();
            }
            if (failure == null && javaPid > 0)
            {
                yield return Wait(0.5f);
                try { var p = System.Diagnostics.Process.GetProcessById(javaPid); if (!p.HasExited) failure = "Java 程序在關閉後仍存在（孤兒程序）"; }
                catch (ArgumentException) { }
            }
            if (failure == null) ScenarioResult.Pass(testName, data); else ScenarioResult.Fail(testName, failure, data);
            if (!Application.isBatchMode) Application.Quit(failure == null ? 0 : 1);
        }

        IEnumerator RunCompile(Dictionary<string, object> data)
        {
            var m = link.Model;
            yield return Compile("bad-compile");
            if (failure != null) yield break;
            data["state"] = m.State.ToString(); data["compileText"] = m.CompileText;
            if (m.State != DsState.CompileFailed) failure = "預期編譯失敗，實際狀態 " + m.State;
            else if (!m.CompileText.Contains("BadCompile.java")) failure = "編譯錯誤訊息沒有檔名：" + m.CompileText;
            else if (!System.Text.RegularExpressions.Regex.IsMatch(m.CompileText, @"BadCompile\.java:?\(?\d+")) failure = "編譯錯誤訊息沒有行號：" + m.CompileText;
            else if (m.CanInit) failure = "編譯失敗後不應能 INIT";
            else if (!WheelsZero()) failure = "編譯失敗時輪子功率應為 0";
        }

        IEnumerator RunThrow(Dictionary<string, object> data)
        {
            var m = link.Model;
            yield return Compile("throws");
            if (failure == null && m.State != DsState.Ready) failure = "throws 編譯失敗：" + m.CompileText;
            if (failure != null) yield break;
            m.Select(m.OpModes[0].ClassName);
            InputRouter.SetFake(1, new RawPad { Connected = true, LeftStick = new Vector2(0f, 1f) });
            m.Init();
            yield return Until(() => m.State == DsState.Inited || m.State == DsState.Error, 30f, "INIT");
            if (failure != null) yield break;
            if (m.State == DsState.Inited)
            {
                m.Start();
                yield return Until(() => m.State == DsState.Error, 15f, "例外後進入 Error");
                if (failure != null) yield break;
            }
            yield return Wait(0.3f);
            data["errorText"] = m.ErrorText;
            if (!m.ErrorText.Contains("Exception") && !m.ErrorText.Contains("例外")) failure = "錯誤訊息沒有例外資訊：" + m.ErrorText;
            else if (!WheelsZero()) failure = "例外後輪子功率應為 0";
        }

        IEnumerator RunStuck(Dictionary<string, object> data)
        {
            var m = link.Model;
            yield return Compile("busy");
            if (failure == null && m.State != DsState.Ready) failure = "busy 編譯失敗：" + m.CompileText;
            if (failure != null) yield break;
            m.Select(m.OpModes[0].ClassName);
            m.Init();
            yield return Until(() => m.State == DsState.Inited, 30f, "INIT busy");
            if (failure != null) yield break;
            m.Start();
            yield return Until(() => m.State == DsState.Running, 10f, "START busy");
            if (failure != null) yield break;
            yield return Wait(0.5f);
            float t0 = Time.realtimeSinceStartup;
            m.Stop();
            yield return Until(() => m.State == DsState.Stopped && m.ErrorText.Length > 0, 6f, "STOP 後回報 stuck（Stopped + 錯誤訊息）");
            if (failure != null) yield break;
            float took = Time.realtimeSinceStartup - t0;
            data["stopToErrorSeconds"] = took; data["errorText"] = m.ErrorText; data["tickTimeoutsWhileBusy"] = link.TimeoutCount;
            if (took > 3.5f) failure = $"STOP 到 Error 花了 {took:0.0} s（預期 ≈1 s、上限 3.5 s）";
            else if (!m.ErrorText.Contains("沒有結束")) failure = "錯誤訊息不是 stuck：" + m.ErrorText;
            if (failure != null) yield break;
            yield return Wait(0.3f);
            if (!WheelsZero()) { failure = "stuck 後輪子功率應為 0"; yield break; }

            // 同一個 Java 程序：殭屍執行緒不能拖垮下一場
            yield return Compile("good");
            if (failure == null && m.State != DsState.Ready) failure = "good 編譯失敗：" + m.CompileText;
            if (failure != null) yield break;
            m.Select(FtcLib);
            m.Init();
            yield return Until(() => m.State == DsState.Inited || m.State == DsState.Error, 30f, "INIT（stuck 之後）");
            if (failure == null && m.State != DsState.Inited) failure = "stuck 之後 INIT 失敗：" + m.ErrorText;
            if (failure != null) yield break;
            var car = TestModeSession.Robot;
            car.SetPose(new Vector2(-1.55f, 1.1f), 0f);
            InputRouter.SetFake(1, new RawPad { Connected = true, LeftStick = new Vector2(0f, 1f) });
            yield return Wait(0.3f);
            var p0 = car.transform.position;
            m.Start();
            yield return Until(() => m.State == DsState.Running, 10f, "START（stuck 之後）");
            if (failure != null) yield break;
            yield return Wait(1.0f);
            float dx = car.transform.position.x - p0.x;
            data["dxAfterRecovery"] = dx;
            if (dx < 0.5f) failure = $"stuck 之後新的 OpMode 沒有讓車前進：dx={dx:0.00}";
            m.Stop();
            yield return Until(() => m.State == DsState.Stopped, 10f, "STOP（stuck 之後）");
        }

        // ---- soak ----
        [StructLayout(LayoutKind.Sequential)]
        struct ProcessMemoryCounters
        {
            public uint cb, PageFaultCount;
            public UIntPtr PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage, QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage;
        }
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool K32GetProcessMemoryInfo(IntPtr process, out ProcessMemoryCounters counters, uint cb);

        static float WorkingSetMB(IntPtr h)
        {
            try
            {
                var c = new ProcessMemoryCounters { cb = (uint)Marshal.SizeOf(typeof(ProcessMemoryCounters)) };
                if (K32GetProcessMemoryInfo(h, out c, c.cb)) return c.WorkingSetSize.ToUInt64() / (1024f * 1024f);
            }
            catch (Exception) { }
            return -1f;
        }

        IEnumerator RunSoak(Dictionary<string, object> data)
        {
            var m = link.Model;
            yield return Compile("good");
            if (failure == null && m.State != DsState.Ready) failure = "編譯失敗：" + m.CompileText;
            if (failure != null) yield break;
            m.Select(FtcLib); m.Init();
            yield return Until(() => m.State == DsState.Inited || m.State == DsState.Error, 30f, "INIT");
            if (failure == null && m.State != DsState.Inited) failure = "INIT 失敗：" + m.ErrorText;
            if (failure != null) yield break;
            TestModeSession.Robot.SetPose(new Vector2(-1.55f, 1.1f), 0f);
            m.Start();
            yield return Until(() => m.State == DsState.Running, 10f, "START");
            if (failure != null) yield break;

            IntPtr javaH = OpenProcess(0x1000 | 0x0400, false, link.JavaPid);   // QUERY_LIMITED_INFORMATION | QUERY_INFORMATION
            IntPtr self = GetCurrentProcess();
            var samples = new List<Dictionary<string, object>>();
            float[] pattern = { 1f, -0.5f, 0.5f, -1f };   // left_stick_y 的符號：RawPad 的 y 往上為正；telemetry 的 leftY 取反
            float interval = Mathf.Min(30f, Mathf.Max(5f, soakSeconds / 10f));
            float warm = Mathf.Min(60f, soakSeconds * 0.2f);
            float start = Time.realtimeSinceStartup;   // 以真實時間為準（模擬時間可能較慢）
            int lastTimeouts = link.TimeoutCount, n = 0;
            float firstUnity = -1, firstJava = -1, lastUnity = 0, lastJava = 0;
            while (Time.realtimeSinceStartup - start < soakSeconds)
            {
                float y = pattern[n % pattern.Length];
                InputRouter.SetFake(1, new RawPad { Connected = true, LeftStick = new Vector2(0.2f * ((n % 3) - 1), y) });
                yield return new WaitForSecondsRealtime(0.6f);
                if (m.State != DsState.Running) { failure = $"soak 中 OpMode 離開 Running：{m.State} {m.ErrorText}"; break; }
                float leftY = Tel(m.Telemetry, "leftY");
                if (Mathf.Abs(Mathf.Abs(leftY) - Mathf.Abs(y)) > 0.1f) { failure = $"telemetry 沒有跟上搖桿：leftY={leftY} 預期 ±{Mathf.Abs(y)}（第 {n} 次取樣）"; break; }
                if (n == 0 || Time.realtimeSinceStartup - start >= (n) * interval)
                {
                    float uMB = WorkingSetMB(self), jMB = WorkingSetMB(javaH);
                    long managed = GC.GetTotalMemory(false);
                    samples.Add(new Dictionary<string, object> { ["t"] = Time.realtimeSinceStartup - start, ["unityMB"] = uMB, ["javaMB"] = jMB, ["managedMB"] = managed / 1048576f, ["timeouts"] = link.TimeoutCount });
                    if (Time.realtimeSinceStartup - start >= warm && firstUnity < 0) { firstUnity = uMB; firstJava = jMB; }
                    lastUnity = uMB; lastJava = jMB; n++;
                }
                yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, 2.0f));
            }
            if (javaH != IntPtr.Zero) CloseHandle(javaH);
            data["samples"] = samples; data["soakSeconds"] = soakSeconds;
            data["unityGrowthMB"] = firstUnity < 0 ? 0f : lastUnity - firstUnity; data["javaGrowthMB"] = firstJava < 0 ? 0f : lastJava - firstJava;
            data["timeouts"] = link.TimeoutCount;
            if (failure == null)
            {
                if (firstUnity >= 0 && lastUnity - firstUnity > 50f) failure = $"Unity 記憶體暖機後增長 {lastUnity - firstUnity:0} MB（上限 50）";
                else if (firstJava >= 0 && lastJava - firstJava > 100f) failure = $"Java 記憶體暖機後增長 {lastJava - firstJava:0} MB（上限 100）";
                else if (link.TimeoutCount - lastTimeouts > Mathf.Max(5f, soakSeconds * 120f * 0.01f)) failure = $"soak 期間 tick 逾時 {link.TimeoutCount - lastTimeouts} 次（上限 = 總 tick 數的 1%）";
            }
            m.Stop();
            yield return Until(() => m.State == DsState.Stopped || m.State == DsState.Error, 10f, "STOP");
        }

        static float Tel(string telemetry, string key)
        {
            foreach (var line in (telemetry ?? "").Split('\n'))
            {
                var l = line.Trim();
                if (l.StartsWith(key + " : ") && float.TryParse(l.Substring(key.Length + 3), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) return v;
            }
            return float.NaN;
        }
    }
}

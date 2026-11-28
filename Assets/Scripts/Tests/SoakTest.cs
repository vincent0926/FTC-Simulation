using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace FtcSim
{
    // 情境 -soaktest <秒>(預設 300):測試模式長時間隨機開車(自 FRC 版 SoakTest.cs 改寫)。
    // 經 InputRouter.SetFake 給 gamepad1 隨機搖桿,偶爾按 back(重置機器人)、偶爾重置球;
    // 每 15 s 記錄記憶體 / 球數 / 幀時間。通過條件:暖機後 working set 增長 < 50 MB、全程沒有球出界(每 0.5 s 檢查)。
    public class SoakTest : MonoBehaviour
    {
        const string Name = "soaktest";
        const float MaxGrowthMB = 50f, Warmup = 10f, LogEvery = 15f;
        static float total = 300f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => SimBootstrap.RegisterScenario("-" + Name, () =>
        {
            total = 300f;
            var arg = Args.Value("-" + Name);
            if (arg != null && float.TryParse(arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) && s > 0f) total = s;
            // 模擬時間可能比真實時間慢(maximumDeltaTime 限制),看門狗用真實時間:留足餘裕
            SimBootstrap.ScenarioTimeoutSeconds = total * 3f + 120f;
            InputRouter.ClearFakes();
            TestModeSession.PiecesEnabled = true;
            TestModeSession.Begin();
            new GameObject("SoakTest").AddComponent<SoakTest>();
        });

        static float MB(long bytes) => bytes / (1024f * 1024f);

        // Process.WorkingSet64 在 Unity 的 Mono 播放器裡永遠是 0,改直接問 Windows(psapi,kernel32 的 K32 版本)
        [StructLayout(LayoutKind.Sequential)]
        struct ProcessMemoryCounters
        {
            public uint cb, PageFaultCount;
            public System.UIntPtr PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage,
                QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage;
        }
        [DllImport("kernel32.dll")] static extern System.IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool K32GetProcessMemoryInfo(System.IntPtr process, out ProcessMemoryCounters counters, uint cb);

        static float WorkingSetMB()
        {
            try
            {
                var c = new ProcessMemoryCounters { cb = (uint)Marshal.SizeOf(typeof(ProcessMemoryCounters)) };
                if (K32GetProcessMemoryInfo(GetCurrentProcess(), out c, c.cb)) return MB((long)c.WorkingSetSize.ToUInt64());
            }
            catch (System.Exception) { }
            return -1f;
        }

        static float UnityReservedMB() => MB(UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong());

        IEnumerator Start()
        {
            var data = new Dictionary<string, object>();
            var fails = new List<string>();
            data["seconds"] = total;
            var car = TestModeSession.Robot;
            if (car == null || TestModeSession.Router == null)
            {
                InputRouter.ClearFakes();
                ScenarioResult.Fail(Name, "TestModeSession.Begin() did not create a robot / input router", data);
                yield break;
            }
            TestModeSession.Router.Gamepad1Source = GamepadSource.Pad1;
            TestModeSession.Router.Gamepad2Source = GamepadSource.SameAsGamepad1;

            var log = new List<string> { "t(s), managedMB, unityReservedMB, workingSetMB, pieces, robot(x,z), avgFrameMs" };
            var outsideEvents = new List<string>();
            var rng = new System.Random(9427);
            float t = 0f, nextLog = 0f, nextCheck = 0f, dirT = 0f;
            float lx = 0f, ly = 0f, rx = 0f;
            float backT = 0f;   // back 按住 0.1 s(TestModeSession 在 Update 讀,要跨過至少一幀)
            float frameAcc = 0f; int frames = 0, resetsRobot = 0, resetsPieces = 0, pieceChecks = 0;
            float baseWs = -1f, baseManaged = -1f, peakWs = 0f, lastWs = 0f, lastManaged = 0f;
            float baseReserved = -1f, lastReserved = 0f;

            while (t < total)
            {
                yield return new WaitForFixedUpdate();
                float dt = Time.fixedDeltaTime;
                t += dt;
                dirT -= dt;
                if (dirT <= 0f)
                {
                    dirT = 0.5f + (float)rng.NextDouble() * 1.5f;
                    lx = (float)(rng.NextDouble() * 2 - 1); ly = (float)(rng.NextDouble() * 2 - 1); rx = (float)(rng.NextDouble() * 2 - 1) * 0.7f;
                    if (rng.NextDouble() < 0.2) { lx = 0f; ly = 0f; rx = 0f; }   // 偶爾停住(BRAKE)
                    if (rng.NextDouble() < 0.05) { backT = 0.1f; resetsRobot++; }
                    if (rng.NextDouble() < 0.03) { TestModeSession.ResetPieces(); resetsPieces++; }
                }
                backT -= dt;
                InputRouter.SetFake(1, new RawPad { Connected = true, LeftStick = new Vector2(lx, ly), RightStick = new Vector2(rx, 0f), Select = backT > 0f });

                if (t >= nextCheck)
                {
                    nextCheck += 0.5f; pieceChecks++;
                    foreach (var p in GamePieceManager.All)
                        if (p != null && p.Body != null && !FieldZones.InsideField(p.Body.position) && outsideEvents.Count < 20)
                        {
                            var q = p.Body.position;
                            outsideEvents.Add($"t={t:0.0} {p.Kind} at ({q.x:0.000},{q.y:0.000},{q.z:0.000}) v={p.Body.linearVelocity.magnitude:0.00}");
                        }
                    var rp = car.transform.position;
                    if (Mathf.Abs(rp.x) > FieldCad.WallInner || Mathf.Abs(rp.z) > FieldCad.WallInner || rp.y < -0.05f || rp.y > 0.05f)
                        if (outsideEvents.Count < 20) outsideEvents.Add($"t={t:0.0} robot at ({rp.x:0.000},{rp.y:0.000},{rp.z:0.000})");
                }

                frameAcc += Time.unscaledDeltaTime; frames++;
                if (t >= nextLog)
                {
                    nextLog += LogEvery;
                    lastManaged = MB(System.GC.GetTotalMemory(false));
                    lastWs = WorkingSetMB();
                    lastReserved = UnityReservedMB();
                    peakWs = Mathf.Max(peakWs, lastWs);
                    if (baseWs < 0f && t >= Warmup) { baseWs = lastWs; baseManaged = lastManaged; baseReserved = lastReserved; }
                    float ms = frames > 0 ? frameAcc / frames * 1000f : 0f;
                    var rp = car.transform.position;
                    log.Add($"{t:0}, {lastManaged:0.0}, {lastReserved:0.0}, {lastWs:0.0}, {GamePieceManager.All.Count}, ({rp.x:0.00},{rp.z:0.00}), {ms:0.00}");
                    frameAcc = 0f; frames = 0;
                }
            }
            InputRouter.ClearFakes();

            lastManaged = MB(System.GC.GetTotalMemory(false));
            lastWs = WorkingSetMB();
            lastReserved = UnityReservedMB();
            if (baseWs < 0f) { baseWs = lastWs; baseManaged = lastManaged; baseReserved = lastReserved; }
            float growth = lastWs - baseWs, reservedGrowth = lastReserved - baseReserved;
            data["log"] = log;
            data["baselineWorkingSetMB"] = baseWs; data["finalWorkingSetMB"] = lastWs; data["peakWorkingSetMB"] = peakWs;
            data["workingSetGrowthMB"] = growth;
            data["baselineUnityReservedMB"] = baseReserved; data["finalUnityReservedMB"] = lastReserved; data["unityReservedGrowthMB"] = reservedGrowth;
            data["baselineManagedMB"] = baseManaged; data["finalManagedMB"] = lastManaged; data["managedGrowthMB"] = lastManaged - baseManaged;
            data["robotResets"] = resetsRobot; data["pieceResets"] = resetsPieces; data["pieceChecks"] = pieceChecks;
            data["outsideEvents"] = outsideEvents;
            data["finalPieces"] = GamePieceManager.All.Count;
            if (lastWs <= 0f || baseWs <= 0f) fails.Add("could not read process working set (K32GetProcessMemoryInfo)");
            else if (growth >= MaxGrowthMB) fails.Add($"working set grew {growth:0.0} MB (>= {MaxGrowthMB} MB)");
            if (reservedGrowth >= MaxGrowthMB) fails.Add($"Unity reserved memory grew {reservedGrowth:0.0} MB (>= {MaxGrowthMB} MB)");
            if (outsideEvents.Count > 0) fails.Add($"{outsideEvents.Count} out-of-field events (first: {outsideEvents[0]})");

            if (fails.Count == 0) ScenarioResult.Pass(Name, data);
            else ScenarioResult.Fail(Name, string.Join("; ", fails), data);
        }
    }
}

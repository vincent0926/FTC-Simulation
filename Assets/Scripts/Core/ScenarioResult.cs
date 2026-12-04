using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace FtcSim
{
    // 情境測試結果:寫 <專案根>/TestResults/<test>.json,僅 -batchmode 時 Application.Quit
    public static class ScenarioResult
    {
        class Payload { public string test; public bool passed; public string reason; public string commit; public bool dirty; public object data; }

        // 已寫出結果(看門狗用)
        public static bool Done { get; private set; }

        public static void Pass(string test, object data) => Write(test, true, null, data);
        public static void Fail(string test, string reason, object data) => Write(test, false, reason, data);

        // 建置時由 BuildTool 寫進 StreamingAssets/build-info.json（commit 與工作樹是否有未提交變更）；編輯器內執行時沒有，回報 unknown
        static (string, bool) BuildInfo()
        {
            try
            {
                var f = Path.Combine(Application.streamingAssetsPath, "build-info.json");
                if (File.Exists(f))
                {
                    var o = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(f));
                    return ((string)o["commit"] ?? "unknown", (bool?)o["dirty"] ?? true);
                }
            }
            catch (System.Exception) { }
            return ("unknown", true);
        }

        static void Write(string test, bool passed, string reason, object data)
        {
            if (Done) return; // 只寫第一個結果(例如逾時後情境才完成)
            Done = true;
            try
            {
                string root = Directory.GetParent(Application.dataPath).FullName;
                string dir = Path.Combine(root, "TestResults");
                Directory.CreateDirectory(dir);
                var (commit, dirty) = BuildInfo();
                var p = new Payload { test = test, passed = passed, reason = reason, commit = commit, dirty = dirty, data = data };
                File.WriteAllText(Path.Combine(dir, test + ".json"), JsonConvert.SerializeObject(p, Formatting.Indented));
            }
            catch (System.Exception e) { Debug.LogError("ScenarioResult write failed: " + e.Message); }
            Debug.Log($"SCENARIO {test}: {(passed ? "PASS" : "FAIL " + reason)}");
            if (Application.isBatchMode && !Application.isEditor) Application.Quit(passed ? 0 : 1);
        }
    }
}

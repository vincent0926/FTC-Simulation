using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace FtcSim
{
    // 情境測試結果:寫 <專案根>/TestResults/<test>.json,僅 -batchmode 時 Application.Quit
    public static class ScenarioResult
    {
        class Payload { public string test; public bool passed; public string reason; public object data; }

        // 已寫出結果(看門狗用)
        public static bool Done { get; private set; }

        public static void Pass(string test, object data) => Write(test, true, null, data);
        public static void Fail(string test, string reason, object data) => Write(test, false, reason, data);

        static void Write(string test, bool passed, string reason, object data)
        {
            if (Done) return; // 只寫第一個結果(例如逾時後情境才完成)
            Done = true;
            try
            {
                string root = Directory.GetParent(Application.dataPath).FullName;
                string dir = Path.Combine(root, "TestResults");
                Directory.CreateDirectory(dir);
                var p = new Payload { test = test, passed = passed, reason = reason, data = data };
                File.WriteAllText(Path.Combine(dir, test + ".json"), JsonConvert.SerializeObject(p, Formatting.Indented));
            }
            catch (System.Exception e) { Debug.LogError("ScenarioResult write failed: " + e.Message); }
            Debug.Log($"SCENARIO {test}: {(passed ? "PASS" : "FAIL " + reason)}");
            if (Application.isBatchMode && !Application.isEditor) Application.Quit(passed ? 0 : 1);
        }
    }
}

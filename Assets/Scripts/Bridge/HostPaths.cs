using System.Collections.Generic;
using System.IO;

namespace FtcSim.Bridge
{
    /// <summary>
    /// 機器人程序（Java）需要的檔案位置。開發時指向專案的 Tools/…；Task 9 打包時改指向發行資料夾。
    /// 純 C#（不依賴 UnityEngine），EditMode 可測。
    /// </summary>
    public sealed class HostPaths
    {
        public string HostClasses, FakeSdkJar, FtcLibJar, WorkDir, SampleTeamCode;
        /// <summary>Pedro 的 jar（--lib5：缺少的符號歸類為「Phase 5 實作」）。可為空。</summary>
        public List<string> PedroJars = new List<string>();
        /// <summary>發行版資料夾名稱（exe 旁邊的 host/）。</summary>
        public const string PackagedDir = "host";
        public static readonly string[] PedroJarNames = { "pedro-core.jar", "pedro-revhub.jar", "pedro-tuning.jar" };
        /// <summary>null = 一切就緒；否則是給使用者看的原因。</summary>
        public string Error;
        public bool Available => Error == null;

        /// <summary>--lib 順序：假 SDK 必須放第一個。</summary>
        public List<string> Libs => new List<string> { FakeSdkJar, FtcLibJar };

        /// <summary>
        /// 從 start 往上最多 5 層找含 Tools/robot-host 的資料夾（編輯器：Assets/.. ；建置的 exe：Build/FTC-Sim/.. 再往上）。
        /// 環境變數 FTCSIM_ROOT 優先。找不到回傳 start（之後 ForProjectRoot 會給出明確錯誤）。
        /// </summary>
        public static string FindRoot(string start)
        {
            var env = System.Environment.GetEnvironmentVariable("FTCSIM_ROOT");
            if (!string.IsNullOrEmpty(env) && Directory.Exists(Path.Combine(env, "Tools", "robot-host"))) return env;
            var d = new DirectoryInfo(start);
            for (int i = 0; i < 5 && d != null; i++, d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "Tools", "robot-host"))) return d.FullName;
            return start;
        }

        /// <summary>發行版：exeDir/host/{classes, fake-sdk.jar, libs/*.jar, sample-teamcode/good}。</summary>
        public static HostPaths ForPackaged(string exeDir, string workDir = null)
        {
            var h = Path.Combine(exeDir, PackagedDir);
            var p = new HostPaths
            {
                HostClasses = Path.Combine(h, "classes"),
                FakeSdkJar = Path.Combine(h, "fake-sdk.jar"),
                FtcLibJar = Path.Combine(h, "libs", "ftclib-core.jar"),
                SampleTeamCode = Path.Combine(h, "sample-teamcode", "good"),
                WorkDir = workDir ?? Path.Combine(Path.GetTempPath(), "ftcsim-work"),
            };
            foreach (var n in PedroJarNames) { var j = Path.Combine(h, "libs", n); if (File.Exists(j)) p.PedroJars.Add(j); }
            p.Validate("發行資料夾不完整：重新解壓縮 zip");
            return p;
        }

        /// <summary>優先用 exe 旁的 host/（發行版），沒有才往上找專案根目錄（開發）。</summary>
        public static HostPaths Resolve(string exeDir, string projectStart, string workDir = null)
        {
            if (Directory.Exists(Path.Combine(exeDir, PackagedDir, "classes"))) return ForPackaged(exeDir, workDir);
            return ForProjectRoot(FindRoot(projectStart), workDir);
        }

        void Validate(string hint)
        {
            if (!Directory.Exists(HostClasses)) Error = "找不到機器人程序（" + hint + "）";
            else if (!File.Exists(FakeSdkJar)) Error = "找不到假 FTC SDK（" + hint + "）";
            else if (!File.Exists(FtcLibJar)) Error = "找不到 FTCLib（" + hint + "）";
        }

        public static HostPaths ForProjectRoot(string root, string workDir = null)
        {
            var p = new HostPaths
            {
                HostClasses = Path.Combine(root, "Tools", "robot-host", "out", "classes"),
                FakeSdkJar = Path.Combine(root, "Tools", "fake-sdk", "out", "fake-sdk.jar"),
                FtcLibJar = Path.Combine(root, "Tools", "sdk-ref", "ftclib-core.jar"),
                SampleTeamCode = Path.Combine(root, "Tools", "sample-teamcode", "good"),
                WorkDir = workDir ?? Path.Combine(Path.GetTempPath(), "ftcsim-work"),
            };
            var sdkRef = Path.Combine(root, "Tools", "sdk-ref");
            foreach (var n in PedroJarNames) { var j = Path.Combine(sdkRef, n); if (File.Exists(j)) p.PedroJars.Add(j); }
            if (!Directory.Exists(p.HostClasses)) p.Error = "找不到機器人程序：請先執行 Tools/robot-host/build.ps1";
            else if (!File.Exists(p.FakeSdkJar)) p.Error = "找不到假 FTC SDK：請先執行 Tools/fake-sdk/build.ps1";
            else if (!File.Exists(p.FtcLibJar)) p.Error = "找不到 FTCLib：請先執行 Tools/extract-sdk.ps1";
            return p;
        }
    }
}

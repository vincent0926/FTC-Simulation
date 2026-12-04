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
        /// <summary>null = 一切就緒；否則是給使用者看的原因。</summary>
        public string Error;
        public bool Available => Error == null;

        /// <summary>--lib 順序：假 SDK 必須放第一個。</summary>
        public List<string> Libs => new List<string> { FakeSdkJar, FtcLibJar };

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
            if (!Directory.Exists(p.HostClasses)) p.Error = "找不到機器人程序：請先執行 Tools/robot-host/build.ps1";
            else if (!File.Exists(p.FakeSdkJar)) p.Error = "找不到假 FTC SDK：請先執行 Tools/fake-sdk/build.ps1";
            else if (!File.Exists(p.FtcLibJar)) p.Error = "找不到 FTCLib：請先執行 Tools/extract-sdk.ps1";
            return p;
        }
    }
}

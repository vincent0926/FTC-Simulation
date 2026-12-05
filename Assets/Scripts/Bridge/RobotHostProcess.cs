using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace FtcSim.Bridge
{
    /// <summary>啟動與結束 Java 機器人程序。Dispose 時一定 kill，避免孤兒程序；Java 端也會在斷線時自行退出。</summary>
    public sealed class RobotHostProcess : IDisposable
    {
        Process process;
        readonly StringBuilder log = new StringBuilder();
        public string Log { get { lock (log) return log.ToString(); } }
        public bool HasExited => process == null || process.HasExited;
        public int Id => process?.Id ?? -1;

        /// <summary>找 java.exe：JAVA_HOME → PATH。找不到回傳 null（畫面應顯示「找不到 JDK」）。</summary>
        // C:\Program Files\Java\jdk-*：取版本號最大的（字串排序夠用，jdk-8… jdk-26 之間差異由使用者的 JAVA_HOME 覆寫）
        static string FindInstalledJdk()
        {
            try
            {
                var root = Path.Combine(Environment.GetEnvironmentVariable("ProgramFiles") ?? @"C:\Program Files", "Java");
                if (!Directory.Exists(root)) return null;
                string best = null; int bestVer = -1;
                foreach (var d in Directory.GetDirectories(root, "jdk-*"))
                {
                    var name = Path.GetFileName(d).Substring(4);
                    int dot = name.IndexOfAny(new[] { '.', '-', '+' });
                    if (!int.TryParse(dot > 0 ? name.Substring(0, dot) : name, out var ver)) continue;
                    var exe = Path.Combine(d, "bin", "java.exe");
                    if (File.Exists(exe) && ver > bestVer) { best = exe; bestVer = ver; }
                }
                return best;
            }
            catch (Exception) { return null; }
        }

        public static string FindJava()
        {
            var home = Environment.GetEnvironmentVariable("JAVA_HOME");
            if (!string.IsNullOrEmpty(home))
            {
                var p = Path.Combine(home, "bin", "java.exe");
                if (File.Exists(p)) return p;
            }
            var path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var dir in path.Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(dir)) continue;
                try
                {
                    var p = Path.Combine(dir.Trim('"'), "java.exe");
                    if (!File.Exists(p)) continue;
                    // Oracle 的 javapath 只是轉呼叫的小程式（會多一層子程序，連記憶體量測、程序樹都不準）：改找它指向的真 JDK
                    if (p.IndexOf("Common Files", StringComparison.OrdinalIgnoreCase) >= 0 && p.IndexOf("javapath", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var real = FindInstalledJdk();
                        if (real != null) return real;
                    }
                    return p;
                }
                catch (ArgumentException) { }
            }
            return null;
        }

        public void Start(string javaExe, string classpath, int port, string mainClass = "com.ftcsim.host.Main") =>
            Start(javaExe, classpath, port, null, null, mainClass);

        /// <summary>libs：--lib 的 jar（假 SDK 放第一個）；work：編譯輸出資料夾。</summary>
        public void Start(string javaExe, string classpath, int port, System.Collections.Generic.IEnumerable<string> libs, string work,
            string mainClass = "com.ftcsim.host.Main", System.Collections.Generic.IEnumerable<string> libs5 = null)
        {
            var args = new StringBuilder($"-cp \"{classpath}\" {mainClass} --port {port}");
            if (libs != null) foreach (var l in libs) args.Append(" --lib \"").Append(l).Append('"');
            if (libs5 != null) foreach (var l in libs5) args.Append(" --lib5 \"").Append(l).Append('"');
            if (!string.IsNullOrEmpty(work)) args.Append(" --work \"").Append(work).Append('"');
            var psi = new ProcessStartInfo(javaExe, args.ToString())
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            process = Process.Start(psi);
            process.OutputDataReceived += (s, e) => { if (e.Data != null) lock (log) log.AppendLine(e.Data); };
            process.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (log) log.AppendLine(e.Data); };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }

        public bool WaitForExit(int ms) => process == null || process.WaitForExit(ms);

        public void Dispose()
        {
            try { if (process != null && !process.HasExited) process.Kill(); } catch (Exception) { }
            try { process?.Dispose(); } catch (Exception) { }
            process = null;
        }
    }
}

using System;

namespace FtcSim
{
    // 命令列參數輔助:Has("-foo")、Value("-foo") 取其後一個參數
    public static class Args
    {
        public static bool Has(string flag) => Array.IndexOf(Environment.GetCommandLineArgs(), flag) >= 0;

        public static string Value(string flag)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, flag);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }
    }
}

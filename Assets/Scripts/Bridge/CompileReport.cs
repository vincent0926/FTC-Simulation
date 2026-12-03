using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace FtcSim.Bridge
{
    /// <summary>把 COMPILE_RESULT 整理成 Driver Station 面板上顯示的文字，並判斷哪些 OpMode 不能 INIT。</summary>
    public static class CompileReport
    {
        /// <summary>javac 錯誤一行一筆：「檔名:行:欄  訊息」。javac 訊息本身是英文。</summary>
        public static string Format(Protocol.CompileResult r)
        {
            var sb = new StringBuilder();
            if (!r.Ok)
            {
                sb.AppendLine($"編譯失敗（{r.Diagnostics.Count} 個錯誤）");
                foreach (var d in r.Diagnostics)
                    sb.AppendLine(d.Line > 0 ? $"{d.File}:{d.Line}:{d.Col}  {d.Message}" : $"{d.File}  {d.Message}");
                return sb.ToString().TrimEnd();
            }
            if (r.Missing.Count == 0) return "編譯成功";

            sb.AppendLine("編譯成功，但有 OpMode 用到模擬器還沒支援的 API：");
            foreach (var g in r.Missing.GroupBy(m => m.Reason).OrderBy(g => g.Key))
            {
                sb.AppendLine(g.Key == "phase5" ? "【之後階段（Phase 5）才支援】" : "【模擬器尚未實作】");
                foreach (var key in g.Select(Describe).Distinct().OrderBy(s => s))
                    sb.AppendLine("  " + key);
            }
            return sb.ToString().TrimEnd();
        }

        static string Describe(Protocol.MissingSymbol m)
        {
            var owner = m.Owner.Replace('/', '.');
            if (string.IsNullOrEmpty(m.Member)) return owner;
            int paren = m.Member.IndexOf('(');
            int colon = m.Member.IndexOf(':');
            int cut = paren >= 0 ? paren : (colon >= 0 ? colon : m.Member.Length);
            return owner + "." + m.Member.Substring(0, cut) + (paren >= 0 ? "()" : "");
        }

        /// <summary>
        /// 回傳「按 INIT 前就知道會失敗」的 OpMode 類別名稱（dotted）。
        /// Java 端對每個 OpMode 分開掃描，缺少符號的 FromClass 就是該 OpMode（protocol.md §6）。
        /// </summary>
        public static HashSet<string> BlockedOpModes(Protocol.CompileResult r)
        {
            var blocked = new HashSet<string>();
            if (!r.Ok) return blocked;
            foreach (var m in r.Missing) blocked.Add(m.FromClass);
            return blocked;
        }

        /// <summary>某個 OpMode 缺少的符號（給 DS 面板在選到它時顯示）。</summary>
        public static List<string> MissingFor(Protocol.CompileResult r, string className) =>
            r.Missing.Where(m => m.FromClass == className).Select(Describe).Distinct().OrderBy(s => s).ToList();
    }
}

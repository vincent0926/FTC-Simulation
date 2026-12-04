using System;
using System.Collections.Generic;
using System.Linq;

namespace FtcSim.Bridge
{
    public interface IDsSender { void Send(byte type, byte[] payload); }

    public enum DsState
    {
        NoCode,        // 還沒編譯過（沒有 OpMode 清單）
        Compiling,     // 已送 LIST_OPMODES，等 COMPILE_RESULT
        CompileFailed, // 編譯失敗（錯誤文字在 CompileText）
        Ready,         // 有 OpMode 清單，可 INIT
        Initing,       // 已送 INIT，等 STATE=INITED
        Inited,
        Running,
        Stopping,      // 已送 STOP，等 STATE=STOPPED
        Stopped,       // 可再 INIT
        Error,         // OpMode 例外／INIT 失敗；可再 INIT
        Disconnected,  // 機器人程序已中斷
    }

    /// <summary>
    /// Driver Station 面板的狀態機（不依賴 UnityEngine，EditMode 可測）。
    /// 狀態以 Java 回傳的 STATE 為準；本地只多維護「等待中」（Compiling / Initing / Stopping）。
    /// 所有方法都在主執行緒呼叫。
    /// </summary>
    public sealed class DriverStationModel
    {
        public const long AutonomousLimitNs = 30_000_000_000L;
        public const byte KindTeleOp = 0, KindAutonomous = 1;

        readonly IDsSender sender;
        public DriverStationModel(IDsSender sender) { this.sender = sender; }

        public DsState State { get; private set; } = DsState.NoCode;
        public string TeamCodeDir { get; set; } = "";
        public string CompileText { get; private set; } = "";
        public string Telemetry { get; private set; } = "";
        public string ErrorText { get; private set; } = "";
        public string Notice { get; private set; } = "";
        public Protocol.CompileResult LastCompile { get; private set; }
        public List<Protocol.OpModeInfo> OpModes { get; private set; } = new List<Protocol.OpModeInfo>();
        public HashSet<string> Blocked { get; private set; } = new HashSet<string>();
        public string SelectedClass { get; private set; }
        /// <summary>Autonomous 是否在 30 秒後自動 STOP。</summary>
        public bool AutoTimer { get; set; } = true;
        public long LastSimTimeNs { get; private set; }
        long runStartNs;

        public Protocol.OpModeInfo Selected => OpModes.FirstOrDefault(o => o.ClassName == SelectedClass);

        /// <summary>目前這場 OpMode 已跑的模擬秒數（只有 RUNNING 有意義）。</summary>
        public double RunSeconds => State == DsState.Running ? (LastSimTimeNs - runStartNs) / 1e9 : 0;

        /// <summary>Autonomous 剩餘秒數（不計時時回傳 -1）。</summary>
        public double AutoRemainingSeconds
        {
            get
            {
                var s = Selected;
                if (State != DsState.Running || s == null || s.Kind != KindAutonomous || !AutoTimer) return -1;
                return Math.Max(0, (AutonomousLimitNs - (LastSimTimeNs - runStartNs)) / 1e9);
            }
        }

        /// <summary>工作階段進行中（Unity 要送 TICK 的範圍）：INIT 送出後到 STOPPED / ERROR 之前。</summary>
        public bool SessionActive => State == DsState.Initing || State == DsState.Inited || State == DsState.Running || State == DsState.Stopping;

        public bool CanCompile => !SessionActive && State != DsState.Compiling && State != DsState.Disconnected && !string.IsNullOrWhiteSpace(TeamCodeDir);
        public bool CanInit => (State == DsState.Ready || State == DsState.Stopped || State == DsState.Error) && Selected != null && !Blocked.Contains(SelectedClass);
        public bool CanStart => State == DsState.Inited;
        public bool CanStop => State == DsState.Initing || State == DsState.Inited || State == DsState.Running;

        // ---------- 使用者動作 ----------

        public void Compile()
        {
            if (!CanCompile) return;
            Notice = ""; ErrorText = "";
            State = DsState.Compiling;
            sender.Send(Protocol.ListOpmodes, Protocol.EncodeString(TeamCodeDir));
        }

        public void Select(string className)
        {
            if (SessionActive) return;
            if (OpModes.Any(o => o.ClassName == className)) SelectedClass = className;
        }

        public void Init()
        {
            if (!CanInit) return;
            Telemetry = ""; ErrorText = ""; Notice = "";
            State = DsState.Initing;
            sender.Send(Protocol.Init, Protocol.EncodeString(SelectedClass));
        }

        public void Start()
        {
            if (!CanStart) return;
            sender.Send(Protocol.Start, new byte[0]);   // Java 回 STATE=RUNNING 後才切換
        }

        public void Stop()
        {
            if (!CanStop) return;
            State = DsState.Stopping;
            sender.Send(Protocol.Stop, new byte[0]);
        }

        // ---------- 來自橋接層 ----------

        public void OnDisconnected()
        {
            if (State == DsState.Disconnected) return;
            State = DsState.Disconnected;
            Notice = "機器人程序已中斷";
        }

        /// <summary>每個物理 tick 呼叫（帶本 tick 的模擬時間）。Autonomous 滿 30 秒自動 STOP。</summary>
        public void OnSimTick(long simTimeNs)
        {
            LastSimTimeNs = simTimeNs;
            if (State == DsState.Running && AutoRemainingSeconds == 0)
            {
                Notice = "Autonomous 30 秒已到，自動停止";
                Stop();
            }
        }

        public void HandleFrame(Protocol.Frame f)
        {
            switch (f.Type)
            {
                case Protocol.CompileResultType: OnCompileResult(Protocol.DecodeCompileResult(f.Payload)); break;
                case Protocol.OpmodeList: OnOpModeList(Protocol.DecodeOpModeList(f.Payload)); break;
                case Protocol.State: OnState(Protocol.DecodeState(f.Payload)); break;
                case Protocol.Telemetry: Telemetry = Protocol.DecodeString(f.Payload); break;
                case Protocol.Error: OnError(Protocol.DecodeError(f.Payload)); break;
            }
        }

        void OnCompileResult(Protocol.CompileResult r)
        {
            if (State != DsState.Compiling) return;
            LastCompile = r;
            CompileText = CompileReport.Format(r);
            Blocked = CompileReport.BlockedOpModes(r);
            if (!r.Ok)
            {
                OpModes = new List<Protocol.OpModeInfo>();
                SelectedClass = null;
                State = DsState.CompileFailed;
            }
            // 成功：等 OPMODE_LIST 才進入 Ready
        }

        void OnOpModeList(List<Protocol.OpModeInfo> list)
        {
            if (State != DsState.Compiling) return;
            OpModes = list;
            if (SelectedClass == null || list.All(o => o.ClassName != SelectedClass)) SelectedClass = list.FirstOrDefault()?.ClassName;
            State = DsState.Ready;
        }

        void OnState(int s)
        {
            if (State == DsState.Disconnected) return;
            switch (s)
            {
                case 1: if (State == DsState.Initing) State = DsState.Inited; break;
                case 2: if (State == DsState.Inited) { State = DsState.Running; runStartNs = LastSimTimeNs; } break;
                case 3:
                    if (SessionActive)
                    {
                        State = DsState.Stopped;
                        PreselectTeleOpAfterAuto();
                    }
                    break;
                case 4: State = DsState.Error; break;   // 任何時候（包含 INIT 失敗）
            }
        }

        void OnError(Protocol.ErrorMsg e)
        {
            switch (e.Kind)
            {
                case "exception": ErrorText = "OpMode 發生例外：\n" + e.Message + "\n" + e.StackTrace; break;
                case "stuck": ErrorText = "OpMode 在 STOP 後仍沒有結束（可能有不檢查 opModeIsActive() 的死迴圈）。\n該執行緒已被放棄；建議重新啟動機器人程序。"; break;
                default: ErrorText = $"內部錯誤（{e.Kind}）：\n" + e.Message + "\n" + e.StackTrace; break;
            }
        }

        // Autonomous 結束後，依 preselectTeleOp 自動選好接著要跑的 TeleOp（名稱比對）
        void PreselectTeleOpAfterAuto()
        {
            var s = Selected;
            if (s == null || s.Kind != KindAutonomous || string.IsNullOrEmpty(s.PreselectTeleOp)) return;
            var next = OpModes.FirstOrDefault(o => o.Kind == KindTeleOp && (o.Name == s.PreselectTeleOp || o.ClassName == s.PreselectTeleOp));
            if (next != null) SelectedClass = next.ClassName;
        }

        /// <summary>依 group 分組，群組與組內都依名稱排序；Disabled 的在 Java 端已排除。</summary>
        public List<IGrouping<string, Protocol.OpModeInfo>> Groups() =>
            OpModes.GroupBy(o => string.IsNullOrEmpty(o.Group) ? "" : o.Group).OrderBy(g => g.Key).Select(g => g).ToList();
    }
}

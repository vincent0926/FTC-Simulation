using System.Linq;
using System.Collections.Generic;
using FtcSim.Bridge;
using NUnit.Framework;

namespace FtcSim.Tests
{
    public class DriverStationModelTests
    {
        class Sent : IDsSender
        {
            public readonly List<(byte type, byte[] payload)> L = new List<(byte, byte[])>();
            public void Send(byte type, byte[] payload) => L.Add((type, payload));
            public byte LastType => L[L.Count - 1].type;
        }

        static Protocol.Frame F(byte type, byte[] p) => new Protocol.Frame(type, p);
        static Protocol.Frame StateF(int s) => F(Protocol.State, Protocol.EncodeState(s));

        static Protocol.OpModeInfo Op(string cls, string name, string group, byte kind, string pre = "") =>
            new Protocol.OpModeInfo { ClassName = cls, Name = name, Group = group, Kind = kind, PreselectTeleOp = pre };

        static (DriverStationModel m, Sent s) Ready(params Protocol.OpModeInfo[] ops)
        {
            var s = new Sent();
            var m = new DriverStationModel(s) { TeamCodeDir = "C:/team" };
            m.Compile();
            m.HandleFrame(F(Protocol.CompileResultType, Protocol.EncodeCompileResult(new Protocol.CompileResult { Ok = true })));
            m.HandleFrame(F(Protocol.OpmodeList, Protocol.EncodeOpModeList(new List<Protocol.OpModeInfo>(ops))));
            return (m, s);
        }

        [Test]
        public void Compile_NeedsDir_AndGoesThroughCompiling()
        {
            var s = new Sent();
            var m = new DriverStationModel(s);
            m.Compile();
            Assert.AreEqual(0, s.L.Count);                        // 沒選資料夾不能編譯
            m.TeamCodeDir = "C:/team";
            m.Compile();
            Assert.AreEqual(DsState.Compiling, m.State);
            Assert.AreEqual(Protocol.ListOpmodes, s.LastType);
            Assert.AreEqual("C:/team", Protocol.DecodeString(s.L[0].payload));
        }

        [Test]
        public void CompileFailure_ShowsErrors_AndBlocksInit()
        {
            var s = new Sent();
            var m = new DriverStationModel(s) { TeamCodeDir = "C:/team" };
            m.Compile();
            var r = new Protocol.CompileResult { Ok = false };
            r.Diagnostics.Add(new Protocol.Diagnostic { File = "A.java", Line = 3, Col = 5, Message = "boom" });
            m.HandleFrame(F(Protocol.CompileResultType, Protocol.EncodeCompileResult(r)));
            Assert.AreEqual(DsState.CompileFailed, m.State);
            StringAssert.Contains("A.java:3:5", m.CompileText);
            Assert.IsFalse(m.CanInit);
        }

        [Test]
        public void OpModeList_GroupsAndSelectsFirst()
        {
            var (m, _) = Ready(Op("p.B", "B", "G2", 0), Op("p.A", "A", "G1", 0), Op("p.C", "C", "G1", 1));
            Assert.AreEqual(DsState.Ready, m.State);
            var g = m.Groups();
            Assert.AreEqual(2, g.Count);
            Assert.AreEqual("G1", g[0].Key);
            Assert.AreEqual(2, g[0].Count());
            Assert.IsNotNull(m.Selected);
        }

        [Test]
        public void FullLifecycle_FollowsJavaStates()
        {
            var (m, s) = Ready(Op("p.A", "A", "G", 0));
            s.L.Clear();
            m.Init();
            Assert.AreEqual(DsState.Initing, m.State);
            Assert.AreEqual(Protocol.Init, s.LastType);
            Assert.AreEqual("p.A", Protocol.DecodeString(s.L[0].payload));
            Assert.IsFalse(m.CanStart);                           // 還沒收到 INITED
            m.HandleFrame(StateF(1));
            Assert.AreEqual(DsState.Inited, m.State);
            Assert.IsTrue(m.CanStart);
            m.Start();
            Assert.AreEqual(DsState.Inited, m.State);             // 等 Java 的 RUNNING 才切
            m.HandleFrame(StateF(2));
            Assert.AreEqual(DsState.Running, m.State);
            m.Stop();
            Assert.AreEqual(DsState.Stopping, m.State);
            Assert.AreEqual(Protocol.Stop, s.LastType);
            m.HandleFrame(StateF(3));
            Assert.AreEqual(DsState.Stopped, m.State);
            Assert.IsTrue(m.CanInit);                             // 可以再 INIT
        }

        [Test]
        public void BlockedOpMode_CannotInit()
        {
            var s = new Sent();
            var m = new DriverStationModel(s) { TeamCodeDir = "C:/team" };
            m.Compile();
            var r = new Protocol.CompileResult { Ok = true };
            r.Missing.Add(new Protocol.MissingSymbol { FromClass = "p.Bad", Owner = "x/Y", Member = "", Reason = "notImplemented" });
            m.HandleFrame(F(Protocol.CompileResultType, Protocol.EncodeCompileResult(r)));
            m.HandleFrame(F(Protocol.OpmodeList, Protocol.EncodeOpModeList(new List<Protocol.OpModeInfo> { Op("p.Bad", "Bad", "G", 0), Op("p.Ok", "Ok", "G", 0) })));
            m.Select("p.Bad");
            Assert.IsFalse(m.CanInit);
            m.Select("p.Ok");
            Assert.IsTrue(m.CanInit);
        }

        [Test]
        public void Error_Exception_ShowsStackTrace_AndAllowsReInit()
        {
            var (m, _) = Ready(Op("p.A", "A", "G", 0));
            m.Init(); m.HandleFrame(StateF(1)); m.Start(); m.HandleFrame(StateF(2));
            m.HandleFrame(F(Protocol.Error, Protocol.EncodeError(new Protocol.ErrorMsg { Kind = "exception", Message = "java.lang.IllegalStateException: 壞了", StackTrace = "at p.A.runOpMode(A.java:9)" })));
            m.HandleFrame(StateF(4));
            Assert.AreEqual(DsState.Error, m.State);
            StringAssert.Contains("壞了", m.ErrorText);
            StringAssert.Contains("A.java:9", m.ErrorText);
            Assert.IsTrue(m.CanInit);
            Assert.IsFalse(m.SessionActive);
        }

        [Test]
        public void InitFailure_FromInitingStraightToError()
        {
            var (m, _) = Ready(Op("p.A", "A", "G", 0));
            m.Init();
            m.HandleFrame(F(Protocol.Error, Protocol.EncodeError(new Protocol.ErrorMsg { Kind = "internal", Message = "找不到 SimSession", StackTrace = "" })));
            m.HandleFrame(StateF(4));
            Assert.AreEqual(DsState.Error, m.State);
            StringAssert.Contains("找不到 SimSession", m.ErrorText);
        }

        [Test]
        public void StuckError_ExplainsDeadLoop()
        {
            var (m, _) = Ready(Op("p.A", "A", "G", 0));
            m.Init(); m.HandleFrame(StateF(1)); m.Start(); m.HandleFrame(StateF(2)); m.Stop();
            m.HandleFrame(F(Protocol.Error, Protocol.EncodeError(new Protocol.ErrorMsg { Kind = "stuck", Message = "", StackTrace = "" })));
            m.HandleFrame(StateF(3));
            StringAssert.Contains("死迴圈", m.ErrorText);
            Assert.AreEqual(DsState.Stopped, m.State);
        }

        [Test]
        public void Telemetry_ReplacedOnEveryUpdate_AndClearedOnInit()
        {
            var (m, _) = Ready(Op("p.A", "A", "G", 0));
            m.Init(); m.HandleFrame(StateF(1));
            m.HandleFrame(F(Protocol.Telemetry, Protocol.EncodeString("y : 1")));
            m.HandleFrame(F(Protocol.Telemetry, Protocol.EncodeString("y : 2")));
            Assert.AreEqual("y : 2", m.Telemetry);
            m.HandleFrame(StateF(3));
            m.Init();
            Assert.AreEqual("", m.Telemetry);
        }

        [Test]
        public void Autonomous_AutoStopsAfter30SimSeconds_AndPreselectsTeleOp()
        {
            var (m, s) = Ready(Op("p.Auto", "Auto", "G", 1, "T"), Op("p.Tele", "T", "G", 0));
            m.Select("p.Auto");
            m.Init(); m.HandleFrame(StateF(1));
            m.OnSimTick(5_000_000_000L);
            m.Start(); m.HandleFrame(StateF(2));              // 在 5 s 開始
            m.OnSimTick(34_900_000_000L);
            Assert.AreEqual(DsState.Running, m.State);
            Assert.AreEqual(0.1, m.AutoRemainingSeconds, 1e-6);
            s.L.Clear();
            m.OnSimTick(35_000_000_000L);
            Assert.AreEqual(DsState.Stopping, m.State);
            Assert.AreEqual(Protocol.Stop, s.LastType);
            m.HandleFrame(StateF(3));
            Assert.AreEqual("p.Tele", m.SelectedClass);         // preselectTeleOp
        }

        [Test]
        public void TeleOp_NeverAutoStops_AndAutoTimerCanBeDisabled()
        {
            var (m, _) = Ready(Op("p.Tele", "T", "G", 0), Op("p.Auto", "A", "G", 1));
            m.Init(); m.HandleFrame(StateF(1)); m.Start(); m.HandleFrame(StateF(2));
            m.OnSimTick(100_000_000_000L);
            Assert.AreEqual(DsState.Running, m.State);
            m.Stop(); m.HandleFrame(StateF(3));
            m.Select("p.Auto"); m.AutoTimer = false;
            m.Init(); m.HandleFrame(StateF(1)); m.Start(); m.HandleFrame(StateF(2));
            m.OnSimTick(300_000_000_000L);
            Assert.AreEqual(DsState.Running, m.State);
        }

        [Test]
        public void Disconnected_ShowsMessage_AndIgnoresLaterStates()
        {
            var (m, _) = Ready(Op("p.A", "A", "G", 0));
            m.Init(); m.HandleFrame(StateF(1));
            m.OnDisconnected();
            Assert.AreEqual(DsState.Disconnected, m.State);
            StringAssert.Contains("已中斷", m.Notice);
            m.HandleFrame(StateF(2));
            Assert.AreEqual(DsState.Disconnected, m.State);
            Assert.IsFalse(m.CanInit);
        }

        [Test]
        public void CannotRecompileOrChangeSelection_WhileSessionActive()
        {
            var (m, s) = Ready(Op("p.A", "A", "G", 0), Op("p.B", "B", "G", 0));
            m.Init(); m.HandleFrame(StateF(1));
            s.L.Clear();
            m.Compile();
            m.Select("p.B");
            Assert.AreEqual(0, s.L.Count);
            Assert.AreEqual("p.A", m.SelectedClass);
            Assert.IsFalse(m.CanCompile);
        }

        [Test]
        public void InitWhileNotReady_DoesNothing()
        {
            var s = new Sent();
            var m = new DriverStationModel(s) { TeamCodeDir = "C:/team" };
            m.Init(); m.Start(); m.Stop();
            Assert.AreEqual(0, s.L.Count);
        }
    }
}

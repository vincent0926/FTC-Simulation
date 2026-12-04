using System;
using System.Diagnostics;
using System.IO;
using FtcSim.Bridge;
using NUnit.Framework;
using UnityEngine;

namespace FtcSim.Tests
{
    /// <summary>用真的 Java 機器人程序（假 SDK＋FTCLib＋範例 TeamCode），經 BridgeServer 與 DriverStationModel 走完整流程。</summary>
    public class RobotHostIntegrationTests
    {
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        sealed class Rig : IDisposable, IDsSender
        {
            public BridgeServer Srv = new BridgeServer(4, 500);
            public RobotHostProcess Host = new RobotHostProcess();
            public DriverStationModel Model;
            public uint TickIndex;
            public Rig(HostPaths paths)
            {
                Model = new DriverStationModel(this) { TeamCodeDir = paths.SampleTeamCode };
                int port = Srv.Listen();
                Host.Start(RobotHostProcess.FindJava(), paths.HostClasses, port, paths.Libs, Path.Combine(paths.WorkDir, "it-" + Guid.NewGuid().ToString("N")));
                Assert.IsTrue(Srv.WaitForClient(15000), "Java 沒連上。log:\n" + Host.Log);
            }
            public void Send(byte type, byte[] payload) => Srv.Send(type, payload);

            public void Drain() { while (Srv.Inbox.TryDequeue(out var f)) Model.HandleFrame(f); }

            public void WaitFor(Func<bool> cond, string what, int ms = 60000)
            {
                var sw = Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < ms)
                {
                    Drain();
                    if (cond()) return;
                    System.Threading.Thread.Sleep(5);
                }
                Assert.Fail($"逾時：{what}（狀態 {Model.State}）\n錯誤：{Model.ErrorText}\n編譯：{Model.CompileText}\nJava log:\n{Host.Log}");
            }

            public Protocol.MotorsMsg Tick(float leftY)
            {
                var t = new Protocol.TickMsg { TickIndex = TickIndex, SimTimeNs = TickIndex * 1_000_000_000L / 120 };
                t.Gamepad1 = new Protocol.GamepadBlock { Connected = true, Ly = leftY };
                TickIndex++;
                Model.OnSimTick(t.SimTimeNs);
                var m = Srv.Tick(t);
                Drain();
                return m;
            }

            public void Dispose() { Srv.Dispose(); Host.Dispose(); }
        }

        static HostPaths PathsOrIgnore()
        {
            if (RobotHostProcess.FindJava() == null) Assert.Ignore("本機沒有 JDK");
            var p = HostPaths.ForProjectRoot(Root);
            if (!p.Available) Assert.Ignore(p.Error);
            return p;
        }

        void RunForwardScenario(string className)
        {
            using (var rig = new Rig(PathsOrIgnore()))
            {
                rig.Model.Compile();
                rig.WaitFor(() => rig.Model.State == DsState.Ready, "編譯完成");
                Assert.IsNotNull(rig.Model.OpModes.Find(o => o.ClassName == className), "OpMode 清單沒有 " + className);
                rig.Model.Select(className);
                rig.Model.Init();
                rig.WaitFor(() => rig.Model.State == DsState.Inited, "INIT 完成");
                rig.Model.Start();
                rig.WaitFor(() => rig.Model.State == DsState.Running, "START 完成");

                Protocol.MotorsMsg m = null;
                for (int i = 0; i < 60; i++) { m = rig.Tick(-1f); if (m.Motors[0].Power != 0f) break; }
                Assert.IsFalse(rig.Srv.LastTickTimedOut, "TICK 逾時");
                Assert.AreEqual(1f, m.Motors[0].Power, 1e-4, "FL");
                Assert.AreEqual(-1f, m.Motors[1].Power, 1e-4, "FR（右側 REVERSE，mountSign 在 Unity 端套用）");
                Assert.AreEqual(1f, m.Motors[2].Power, 1e-4, "BL");
                Assert.AreEqual(-1f, m.Motors[3].Power, 1e-4, "BR");
                StringAssert.Contains("", rig.Model.Telemetry);

                rig.Model.Stop();
                rig.WaitFor(() => rig.Model.State == DsState.Stopped, "STOP 完成");
                Assert.AreEqual(0f, rig.Tick(-1f).Motors[0].Power, "STOP 後馬達歸零");
            }
        }

        [Test, Timeout(120000)]
        public void RealJava_LinearOpMode_DrivesForward() => RunForwardScenario("org.firstinspires.ftc.teamcode.sample.LinearMecanumTeleOp");

        [Test, Timeout(120000)]
        public void RealJava_FtcLibCommandOpMode_DrivesForward() => RunForwardScenario("org.firstinspires.ftc.teamcode.sample.FtcLibMecanumTeleOp");

        [Test, Timeout(120000)]
        public void RealJava_CompileError_ShowsFileAndLine()
        {
            using (var rig = new Rig(PathsOrIgnore()))
            {
                rig.Model.TeamCodeDir = Path.Combine(Root, "Tools", "sample-teamcode", "bad-compile");
                rig.Model.Compile();
                rig.WaitFor(() => rig.Model.State == DsState.CompileFailed, "編譯失敗");
                StringAssert.Contains(".java:", rig.Model.CompileText);
            }
        }

        [Test, Timeout(120000)]
        public void RealJava_Exception_ShowsStackTrace_AndZeroesPower()
        {
            using (var rig = new Rig(PathsOrIgnore()))
            {
                rig.Model.TeamCodeDir = Path.Combine(Root, "Tools", "sample-teamcode", "throws");
                rig.Model.Compile();
                rig.WaitFor(() => rig.Model.State == DsState.Ready, "編譯完成");
                rig.Model.Init();
                rig.WaitFor(() => rig.Model.State == DsState.Inited, "INIT 完成");
                rig.Model.Start();
                rig.WaitFor(() => rig.Model.State == DsState.Running, "START 完成");
                for (int i = 0; i < 200 && rig.Model.State == DsState.Running; i++) rig.Tick(0f);
                rig.WaitFor(() => rig.Model.State == DsState.Error, "OpMode 丟例外後進入 ERROR");
                StringAssert.Contains("故意丟出的例外", rig.Model.ErrorText);
                Assert.AreEqual(0f, rig.Tick(0f).Motors[0].Power);
            }
        }
    }
}

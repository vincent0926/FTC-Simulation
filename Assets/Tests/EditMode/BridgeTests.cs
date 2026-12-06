using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using FtcSim.Bridge;
using NUnit.Framework;
using UnityEngine;

namespace FtcSim.Tests
{
    public class BridgeTests
    {
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        static string Hex(byte[] b)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        static Dictionary<string, string> Golden()
        {
            var d = new Dictionary<string, string>();
            foreach (var line in File.ReadAllLines(Path.Combine(Root, "docs", "spec", "protocol-golden.hex")))
            {
                var p = line.Split(' ');
                if (p.Length == 2) d[p[0]] = p[1];
            }
            return d;
        }

        // ---- 與 Java 共用的 golden bytes ----

        [Test]
        public void Golden_Hello() =>
            Assert.AreEqual(Golden()["HELLO"], Hex(Protocol.FrameBytes(Protocol.Hello, Protocol.EncodeHello())));

        [Test]
        public void Golden_Tick()
        {
            var t = new Protocol.TickMsg { TickIndex = 1, SimTimeNs = 8333333L };
            t.Gamepad1 = new Protocol.GamepadBlock { Connected = true, Ly = -1f };
            t.Battery = 12.5f;
            Assert.AreEqual(Golden()["TICK"], Hex(Protocol.FrameBytes(Protocol.TickType, Protocol.EncodeTick(t))));
        }

        [Test]
        public void Golden_Motors()
        {
            float[] p = { 0.5f, -0.5f, 0.25f, 0f };
            var m = new Protocol.MotorsMsg { TickIndex = 1, Motors = new Protocol.MotorCmd[4] };
            for (int i = 0; i < 4; i++) m.Motors[i] = new Protocol.MotorCmd { Power = p[i], RunMode = 1 };
            Assert.AreEqual(Golden()["MOTORS"], Hex(Protocol.FrameBytes(Protocol.MotorsType, Protocol.EncodeMotors(m))));
        }

        [Test]
        public void Golden_Hardware()
        {
            var l = new System.Collections.Generic.List<Protocol.AuxDevice>
            {
                new Protocol.AuxDevice { Name = "intake", Kind = Protocol.AuxMotor, TicksPerRev = 537.7, MaxRpm = 312 },
                new Protocol.AuxDevice { Name = "compression", Kind = Protocol.AuxServo },
            };
            Assert.AreEqual(Golden()["HARDWARE"], Hex(Protocol.FrameBytes(Protocol.HardwareType, Protocol.EncodeHardware(l))));
        }

        [Test]
        public void Golden_AuxTick()
        {
            var t = new Protocol.AuxTickMsg { TickIndex = 1, Ticks = new double[] { 10, 0 }, Vel = new double[] { -2.5, 0 } };
            Assert.AreEqual(Golden()["AUX_TICK"], Hex(Protocol.FrameBytes(Protocol.AuxTickType, Protocol.EncodeAuxTick(t))));
        }

        [Test]
        public void Hardware_AndAuxTick_RoundTrip()
        {
            var l = Protocol.DecodeHardware(Protocol.EncodeHardware(new[] { new Protocol.AuxDevice { Name = "flywheel", Kind = 0, TicksPerRev = 28, MaxRpm = 6000 } }));
            Assert.AreEqual("flywheel", l[0].Name);
            Assert.AreEqual(6000, l[0].MaxRpm);
            var a = Protocol.DecodeAuxTick(Protocol.EncodeAuxTick(new Protocol.AuxTickMsg { TickIndex = 5, Ticks = new double[] { 1, 2 }, Vel = new double[] { 3, 4 } }));
            Assert.AreEqual(5u, a.TickIndex);
            Assert.AreEqual(4.0, a.Vel[1]);
        }

        [Test]
        public void Golden_CompileResult()
        {
            var c = new Protocol.CompileResult { Ok = false };
            c.Diagnostics.Add(new Protocol.Diagnostic { File = "Bad.java", Line = 10, Col = 5, Message = "型別錯誤" });
            Assert.AreEqual(Golden()["COMPILE_RESULT"], Hex(Protocol.FrameBytes(Protocol.CompileResultType, Protocol.EncodeCompileResult(c))));
        }

        [Test]
        public void Golden_DecodesToSameValues()
        {
            var hex = Golden()["TICK"];
            var bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            using (var ms = new MemoryStream(bytes))
            {
                Assert.IsTrue(Protocol.TryReadFrame(ms, out var f));
                var t = Protocol.DecodeTick(f.Payload);
                Assert.AreEqual(1u, t.TickIndex);
                Assert.AreEqual(8333333L, t.SimTimeNs);
                Assert.IsTrue(t.Gamepad1.Connected);
                Assert.AreEqual(-1f, t.Gamepad1.Ly);
                Assert.AreEqual(12.5f, t.Battery);
            }
        }

        [Test]
        public void Frame_TooLarge_Rejected()
        {
            using (var ms = new MemoryStream(new byte[] { 0xFF, 0xFF, 0xFF, 0x7F, 1 }))
                Assert.Throws<Protocol.ProtocolException>(() => Protocol.TryReadFrame(ms, out _));
        }

        [Test]
        public void Frame_Truncated_Rejected()
        {
            using (var ms = new MemoryStream(new byte[] { 5, 0, 0, 0, 1, 2 }))
                Assert.Throws<EndOfStreamException>(() => Protocol.TryReadFrame(ms, out _));
        }

        // ---- BridgeServer：用假 Java 端（TcpClient）測 ----

        sealed class FakeJava : IDisposable
        {
            public readonly TcpClient Client;
            public readonly NetworkStream S;
            public FakeJava(int port)
            {
                Client = new TcpClient();
                Client.Connect(IPAddress.Loopback, port);
                S = Client.GetStream();
                var b = Protocol.FrameBytes(Protocol.Hello, Protocol.EncodeHello());
                S.Write(b, 0, b.Length);
            }
            public void ReadHello() { Protocol.TryReadFrame(S, out var f); Assert.AreEqual(Protocol.Hello, f.Type); }
            public Protocol.Frame Read() { Protocol.TryReadFrame(S, out var f); return f; }
            public void SendMotors(uint idx, float power)
            {
                var m = new Protocol.MotorsMsg { TickIndex = idx, Motors = new Protocol.MotorCmd[4] };
                for (int i = 0; i < 4; i++) m.Motors[i].Power = power;
                var b = Protocol.FrameBytes(Protocol.MotorsType, Protocol.EncodeMotors(m));
                S.Write(b, 0, b.Length);
            }
            public void Dispose() { try { Client.Close(); } catch (Exception) { } }
        }

        static (BridgeServer srv, FakeJava java) Connected(int timeoutMs = 50)
        {
            var srv = new BridgeServer(4, timeoutMs);
            int port = srv.Listen();
            var java = new FakeJava(port);
            Assert.IsTrue(srv.WaitForClient(3000), "Java 沒連上");
            java.ReadHello();
            return (srv, java);
        }

        [Test]
        public void Tick_ReturnsMotorsFromJava()
        {
            var (srv, java) = Connected(500);
            using (srv) using (java)
            {
                var echo = new Thread(() =>
                {
                    var f = java.Read();
                    var tick = Protocol.DecodeTick(f.Payload);
                    java.SendMotors(tick.TickIndex, 0.75f);
                }) { IsBackground = true };
                echo.Start();
                var m = srv.Tick(new Protocol.TickMsg { TickIndex = 5, SimTimeNs = 1 });
                Assert.IsFalse(srv.LastTickTimedOut);
                Assert.AreEqual(5u, m.TickIndex);
                Assert.AreEqual(0.75f, m.Motors[0].Power);
            }
        }

        [Test]
        public void Timeout_ZeroesPower()
        {
            var (srv, java) = Connected(50);
            using (srv) using (java)
            {
                // 先讓它拿到一次非零，之後 Java 不再回應 → 必須歸零，不能沿用最後值
                var t = new Thread(() => { var f = java.Read(); java.SendMotors(Protocol.DecodeTick(f.Payload).TickIndex, 1f); }) { IsBackground = true };
                t.Start();
                var first = srv.Tick(new Protocol.TickMsg { TickIndex = 1 });
                Assert.AreEqual(1f, first.Motors[0].Power);

                var sw = Stopwatch.StartNew();
                var m = srv.Tick(new Protocol.TickMsg { TickIndex = 2 });
                sw.Stop();
                Assert.IsTrue(srv.LastTickTimedOut);
                Assert.AreEqual(1, srv.TimeoutCount);
                foreach (var c in m.Motors) Assert.AreEqual(0f, c.Power);
                Assert.Less(sw.ElapsedMilliseconds, 400, "逾時時間遠超過設定值");
            }
        }

        [Test]
        public void Disconnect_ZeroesPowerImmediately()
        {
            var (srv, java) = Connected(2000);
            using (srv)
            {
                java.Dispose();   // Java 崩潰
                var deadline = Stopwatch.StartNew();
                while (srv.Connected && deadline.ElapsedMilliseconds < 2000) Thread.Sleep(5);
                Assert.IsFalse(srv.Connected, "斷線沒被偵測到");
                var sw = Stopwatch.StartNew();
                var m = srv.Tick(new Protocol.TickMsg { TickIndex = 9 });
                Assert.Less(sw.ElapsedMilliseconds, 100, "斷線後 Tick 不該等逾時");
                foreach (var c in m.Motors) Assert.AreEqual(0f, c.Power);
            }
        }

        [Test]
        public void Tick_InterleavedFramesBeforeMotors_StillMatches()
        {
            var (srv, java) = Connected(500);
            using (srv) using (java)
            {
                var t = new Thread(() =>
                {
                    var tick = Protocol.DecodeTick(java.Read().Payload);
                    var tel = Protocol.FrameBytes(Protocol.Telemetry, Protocol.EncodeString("y : 1"));
                    var st = Protocol.FrameBytes(Protocol.State, Protocol.EncodeState(2));
                    java.S.Write(tel, 0, tel.Length); java.S.Write(st, 0, st.Length);
                    java.SendMotors(tick.TickIndex, 0.5f);
                }) { IsBackground = true };
                t.Start();
                var m = srv.Tick(new Protocol.TickMsg { TickIndex = 7 });
                Assert.IsFalse(srv.LastTickTimedOut);
                Assert.AreEqual(0.5f, m.Motors[0].Power);
                Assert.AreEqual(2, srv.Inbox.Count);   // TELEMETRY、STATE 進 Inbox，沒有被當成錯誤
            }
        }

        [Test]
        public void Tick_StaleMotorsAreIgnored_UsesCurrentTick()
        {
            var (srv, java) = Connected(500);
            using (srv) using (java)
            {
                var t = new Thread(() =>
                {
                    var tick = Protocol.DecodeTick(java.Read().Payload);
                    java.SendMotors(tick.TickIndex - 1, 0.1f);   // 上一個 tick 晚到的回應
                    java.SendMotors(tick.TickIndex, 0.9f);
                }) { IsBackground = true };
                t.Start();
                var m = srv.Tick(new Protocol.TickMsg { TickIndex = 10 });
                Assert.AreEqual(10u, m.TickIndex);
                Assert.AreEqual(0.9f, m.Motors[0].Power);
            }
        }

        [Test]
        public void ResetSession_DiscardsOldMotors()
        {
            var (srv, java) = Connected(50);
            using (srv) using (java)
            {
                var t = new Thread(() => { var f = java.Read(); java.SendMotors(Protocol.DecodeTick(f.Payload).TickIndex, 1f); }) { IsBackground = true };
                t.Start();
                srv.Tick(new Protocol.TickMsg { TickIndex = 100 });
                srv.ResetSession();
                var m = srv.Tick(new Protocol.TickMsg { TickIndex = 0 });   // INIT 後 tick 編號歸零；舊的 index=100 不能當回應
                Assert.IsTrue(srv.LastTickTimedOut);
                Assert.AreEqual(0f, m.Motors[0].Power);
            }
        }

        [Test]
        public void VersionMismatch_Throws()
        {
            var srv = new BridgeServer();
            using (srv)
            {
                int port = srv.Listen();
                using (var c = new TcpClient())
                {
                    c.Connect(IPAddress.Loopback, port);
                    var b = Protocol.FrameBytes(Protocol.Hello, new byte[] { 99, 0 });
                    c.GetStream().Write(b, 0, b.Length);
                    Assert.Throws<Protocol.ProtocolException>(() => srv.WaitForClient(3000));
                }
            }
        }

        [Test]
        public void NotConnected_TickReturnsZero()
        {
            using (var srv = new BridgeServer())
            {
                var m = srv.Tick(new Protocol.TickMsg { TickIndex = 1 });
                Assert.AreEqual(4, m.Motors.Length);
                Assert.AreEqual(0f, m.Motors[0].Power);
            }
        }

        // ---- 真的 Java 程序 ----

        [Test]
        public void FindJava_ReturnsExistingFile()
        {
            var java = RobotHostProcess.FindJava();
            if (java == null) Assert.Ignore("本機沒有 JDK");
            Assert.IsTrue(File.Exists(java));
        }

        [Test]
        public void RealJava_ConnectsAndExitsWhenServerCloses()
        {
            var java = RobotHostProcess.FindJava();
            if (java == null) Assert.Ignore("本機沒有 JDK");
            var classes = Path.Combine(Root, "Tools", "robot-host", "out", "classes");
            if (!Directory.Exists(classes)) Assert.Ignore("先執行 Tools/robot-host/build.ps1");

            var srv = new BridgeServer();
            var host = new RobotHostProcess();
            try
            {
                int port = srv.Listen();
                host.Start(java, classes, port);
                Assert.IsTrue(srv.WaitForClient(15000), "Java 沒連上。log:\n" + host.Log);
                Assert.IsFalse(host.HasExited);
                srv.Dispose();   // 模擬 Unity 關閉
                Assert.IsTrue(host.WaitForExit(5000), "Unity 斷線後 Java 沒有自己結束");
            }
            finally { srv.Dispose(); host.Dispose(); }
        }

        [Test]
        public void HostPaths_Resolve_PrefersPackagedOverProjectRoot()
        {
            var t = Path.Combine(Path.GetTempPath(), "ftcsim-hp-" + Guid.NewGuid().ToString("N"));
            try
            {
                var h = Path.Combine(t, "host");
                Directory.CreateDirectory(Path.Combine(h, "classes")); Directory.CreateDirectory(Path.Combine(h, "libs"));
                File.WriteAllText(Path.Combine(h, "fake-sdk.jar"), ""); File.WriteAllText(Path.Combine(h, "libs", "ftclib-core.jar"), "");
                File.WriteAllText(Path.Combine(h, "libs", "pedro-core.jar"), "");
                var p = HostPaths.Resolve(t, Root);   // Root 是專案：Tools/ 也在，但必須優先用 host/
                Assert.IsTrue(p.Available, p.Error);
                Assert.IsTrue(p.FakeSdkJar.StartsWith(h), p.FakeSdkJar);
                Assert.AreEqual(1, p.PedroJars.Count);
            }
            finally { try { Directory.Delete(t, true); } catch (IOException) { } }
        }

        [Test]
        public void HostPaths_Packaged_IncompleteReportsError()
        {
            var t = Path.Combine(Path.GetTempPath(), "ftcsim-hp-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(t, "host", "classes"));
                var p = HostPaths.Resolve(t, Root);
                Assert.IsFalse(p.Available);
                StringAssert.Contains("發行資料夾不完整", p.Error);
            }
            finally { try { Directory.Delete(t, true); } catch (IOException) { } }
        }

        [Test]
        public void HostPaths_ProjectRoot_IncludesPedroJars()
        {
            var p = HostPaths.ForProjectRoot(Root);
            if (!File.Exists(Path.Combine(Root, "Tools", "sdk-ref", "pedro-core.jar"))) Assert.Ignore("沒有 Pedro jar");
            Assert.GreaterOrEqual(p.PedroJars.Count, 1);
        }
    }
}

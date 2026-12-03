using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace FtcSim.Bridge
{
    /// <summary>
    /// Unity 端的橋接伺服器：監聽 127.0.0.1:隨機埠，接受 Java 機器人程序的連線並做 HELLO 交握。
    /// Tick() 每個物理 tick 送出 TICK 並等對應的 MOTORS；逾時或斷線一律回傳功率歸零（不沿用最後值）。
    /// 不依賴 UnityEngine，可在 EditMode 測試。
    /// </summary>
    public sealed class BridgeServer : IDisposable
    {
        public readonly int TickTimeoutMs;
        public int Port { get; private set; }
        public bool Connected => client != null && !disconnected;
        /// <summary>最近一次 Tick() 是否逾時（沒等到 MOTORS）。</summary>
        public bool LastTickTimedOut { get; private set; }
        public int TimeoutCount { get; private set; }
        /// <summary>非 MOTORS 的框架（STATE、TELEMETRY、ERROR、COMPILE_RESULT…），主執行緒取用。</summary>
        public readonly ConcurrentQueue<Protocol.Frame> Inbox = new ConcurrentQueue<Protocol.Frame>();

        readonly int motorCount;
        TcpListener listener;
        TcpClient client;
        NetworkStream stream;
        Thread reader;
        volatile bool disconnected;
        volatile bool disposed;
        readonly object motorLock = new object();
        Protocol.MotorsMsg latestMotors;
        readonly object sendLock = new object();

        public BridgeServer(int motorCount = 4, int tickTimeoutMs = 50)
        {
            this.motorCount = motorCount;
            TickTimeoutMs = tickTimeoutMs;
        }

        public int Listen()
        {
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start(1);
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            return Port;
        }

        /// <summary>等 Java 連入並完成 HELLO 交握。版本不符丟例外。</summary>
        public bool WaitForClient(int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (listener.Pending()) break;
                Thread.Sleep(5);
            }
            if (!listener.Pending()) return false;

            client = listener.AcceptTcpClient();
            client.NoDelay = true;
            stream = client.GetStream();
            stream.ReadTimeout = Math.Max(1000, timeoutMs);
            if (!Protocol.TryReadFrame(stream, out var hello) || hello.Type != Protocol.Hello)
                throw new Protocol.ProtocolException("handshake: 沒收到 HELLO");
            int v = Protocol.DecodeHello(hello.Payload);
            Send(Protocol.Hello, Protocol.EncodeHello());
            if (v != Protocol.Version) throw new Protocol.ProtocolException($"協定版本不符：Java={v}，Unity={Protocol.Version}");
            stream.ReadTimeout = Timeout.Infinite;

            reader = new Thread(ReadLoop) { IsBackground = true, Name = "BridgeReader" };
            reader.Start();
            return true;
        }

        void ReadLoop()
        {
            try
            {
                while (!disposed && Protocol.TryReadFrame(stream, out var f))
                {
                    if (f.Type == Protocol.MotorsType)
                    {
                        var m = Protocol.DecodeMotors(f.Payload);
                        lock (motorLock)
                        {
                            latestMotors = m;
                            Monitor.PulseAll(motorLock);
                        }
                    }
                    else Inbox.Enqueue(f);
                }
            }
            catch (Exception) { /* 連線中斷或協定錯誤：視同斷線 */ }
            finally
            {
                disconnected = true;
                lock (motorLock) Monitor.PulseAll(motorLock);
            }
        }

        public void Send(byte type, byte[] payload)
        {
            if (stream == null || disconnected) return;
            var bytes = Protocol.FrameBytes(type, payload);
            lock (sendLock)
            {
                try { stream.Write(bytes, 0, bytes.Length); stream.Flush(); }
                catch (Exception) { disconnected = true; }
            }
        }

        /// <summary>INIT 時呼叫：tick 編號歸零，丟棄舊的 MOTORS。</summary>
        public void ResetSession() { lock (motorLock) latestMotors = null; }

        public Protocol.MotorsMsg ZeroMotors(uint tickIndex)
        {
            var m = new Protocol.MotorsMsg { TickIndex = tickIndex, Motors = new Protocol.MotorCmd[motorCount] };
            return m;
        }

        /// <summary>送出 TICK 並等 MOTORS。逾時、斷線、未連線：回傳功率全為 0 的指令。</summary>
        public Protocol.MotorsMsg Tick(Protocol.TickMsg tick)
        {
            LastTickTimedOut = false;
            if (!Connected) return ZeroMotors(tick.TickIndex);

            Send(Protocol.TickType, Protocol.EncodeTick(tick));
            var sw = Stopwatch.StartNew();
            lock (motorLock)
            {
                while (!disconnected && (latestMotors == null || latestMotors.TickIndex < tick.TickIndex))
                {
                    long left = TickTimeoutMs - sw.ElapsedMilliseconds;
                    if (left <= 0)
                    {
                        LastTickTimedOut = true;
                        TimeoutCount++;
                        return ZeroMotors(tick.TickIndex);
                    }
                    Monitor.Wait(motorLock, (int)left);
                }
                if (disconnected) return ZeroMotors(tick.TickIndex);
                return latestMotors;
            }
        }

        public void Dispose()
        {
            disposed = true;
            disconnected = true;
            try { stream?.Close(); } catch (Exception) { }
            try { client?.Close(); } catch (Exception) { }
            try { listener?.Stop(); } catch (Exception) { }
            lock (motorLock) Monitor.PulseAll(motorLock);
        }
    }
}

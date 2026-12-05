using System;
using System.IO;
using System.Threading;
using UnityEngine;

namespace FtcSim.Bridge
{
    /// <summary>
    /// Unity 端驅動層：持有 Java 機器人程序、BridgeServer 與 DriverStationModel。
    /// 工作階段進行中（INIT 送出到 STOPPED / ERROR）每個物理 tick 送一次 TICK、等 MOTORS 並寫進底盤。
    /// 排在 MecanumChassis 之前執行，同一個物理步驟就用得到這個 tick 的功率。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class RobotLink : MonoBehaviour, IDsSender
    {
        public enum HostStatus { Off, Starting, Ready, Failed }

        public const int TicksPerSecond = 120;

        public DriverStationModel Model { get; private set; }
        public HostStatus Status { get; private set; } = HostStatus.Off;
        public string StatusText { get; private set; } = "";
        public string HostLog => host != null ? host.Log : "";
        public bool TickTimedOut { get; private set; }
        public int TimeoutCount => srv != null ? srv.TimeoutCount : 0;
        public int JavaPid => host != null ? host.Id : -1;
        public bool Enabled => Status != HostStatus.Off;

        public MecanumChassis Chassis;
        public InputRouter Router;

        BridgeServer srv;
        RobotHostProcess host;
        HostPaths paths;
        public HostPaths Paths => paths;
        volatile int startResult;   // 0 進行中、1 成功、2 失敗
        volatile string startError;
        uint tickIndex;
        bool wasActive;
        readonly double[] encBase = new double[4];   // 工作階段（INIT）起點的底盤編碼器／朝向：感測器一律「自 INIT 起算」，與真 hub 開機歸零一致
        float yawBase;

        public void Send(byte type, byte[] payload) { if (srv != null && Status == HostStatus.Ready) srv.Send(type, payload); }

        /// <summary>啟動 Java 機器人程序（背景等它連線，不卡畫面）。</summary>
        public void Enable()
        {
            if (Enabled) return;
            Model = new DriverStationModel(this) { TeamCodeDir = PlayerPrefs.GetString("teamcode", "") };
            var java = RobotHostProcess.FindJava();
            if (java == null) { Fail("找不到 JDK：請安裝 JDK 24 以上（要完整 JDK，不是只有 JRE）並設定 JAVA_HOME"); return; }
            paths = HostPaths.Resolve(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), Path.GetFullPath(Path.Combine(Application.dataPath, "..")));
            if (!paths.Available) { Fail(paths.Error); return; }
            if (string.IsNullOrWhiteSpace(Model.TeamCodeDir)) Model.TeamCodeDir = paths.SampleTeamCode;

            srv = new BridgeServer();
            host = new RobotHostProcess();
            int port = srv.Listen();
            host.Start(java, paths.HostClasses, port, paths.Libs, paths.WorkDir, libs5: paths.PedroJars);
            Status = HostStatus.Starting; StatusText = "正在啟動機器人程序…";
            startResult = 0;
            var s = srv; var h = host;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { startResult = s.WaitForClient(15000) ? 1 : 2; if (startResult == 2) startError = "機器人程序沒有連上"; }
                catch (Exception e) { startResult = 2; startError = e.Message; }
            });
        }

        /// <summary>輪子角速度（rad/s，正 = 推車往前）→ 編碼器速度（ticks/s，已套 mountSign、未套 Direction）。</summary>
        public static double EncoderVelTicksPerSec(float wheelOmegaRad, double ticksPerRev, float gearRatio, float mountSign) =>
            wheelOmegaRad / (2.0 * Math.PI) * ticksPerRev * gearRatio * mountSign;

        /// <summary>ZeroPowerBehavior → 底盤 Brake。內建車四輪共用一個設定，取 FL；沒有馬達資料時維持 BRAKE（protocol.md §4）。</summary>
        public static bool BrakeFrom(Protocol.MotorsMsg m) => m.Motors.Length == 0 || m.Motors[0].ZeroPower == 0;

        /// <summary>朝向相對於 INIT 起點，包回 [-π, π]。</summary>
        public static float RelativeYaw(float heading, float baseHeading)
        {
            double d = (heading - baseHeading) % (2 * Math.PI);
            if (d > Math.PI) d -= 2 * Math.PI; else if (d < -Math.PI) d += 2 * Math.PI;
            return (float)d;
        }

        void Fail(string why) { Status = HostStatus.Failed; StatusText = why; }

        /// <summary>關閉：送 STOP、SHUTDOWN，結束 Java，輪子功率歸零（交還給內建開車）。</summary>
        public void Disable()
        {
            if (srv != null && Status == HostStatus.Ready)
            {
                srv.Send(Protocol.Stop, new byte[0]);
                srv.Send(Protocol.Shutdown, new byte[0]);
            }
            Teardown();
            Status = HostStatus.Off; StatusText = "";
            if (Chassis != null) for (int i = 0; i < 4; i++) Chassis.WheelPower[i] = 0f;
        }

        void Teardown()
        {
            try { srv?.Dispose(); } catch (Exception) { }
            try { host?.WaitForExit(500); host?.Dispose(); } catch (Exception) { }
            srv = null; host = null;
        }

        void OnDestroy() { if (Enabled) Disable(); }
        void OnApplicationQuit() { if (Enabled) Disable(); }

        void Update()
        {
            if (Status == HostStatus.Starting)
            {
                if (startResult == 1) { Status = HostStatus.Ready; StatusText = "機器人程序已連線"; }
                else if (startResult == 2 || host.HasExited)
                {
                    Fail((startError ?? "機器人程序啟動失敗") + (host != null && host.Log.Length > 0 ? "\n" + host.Log : ""));
                    Teardown();
                }
                return;
            }
            if (Status != HostStatus.Ready) return;
            Drain();
            if ((host.HasExited || !srv.Connected) && Model.State != DsState.Disconnected) Model.OnDisconnected();
        }

        void Drain() { while (srv.Inbox.TryDequeue(out var f)) Model.HandleFrame(f); }

        void FixedUpdate()
        {
            if (Chassis == null) return;
            if (Status != HostStatus.Ready)
            {
                if (Enabled) for (int i = 0; i < 4; i++) Chassis.WheelPower[i] = 0f;   // 啟動中／失敗：內建開車已讓位，輪子保持 0
                return;
            }
            Drain();
            bool active = Model.SessionActive;
            if (active && !wasActive)
            {
                tickIndex = 0; srv.ResetSession();
                for (int i = 0; i < 4; i++) encBase[i] = Chassis.EncoderTicks[i];
                yawBase = Chassis.HeadingRad;
            }   // 剛送出 INIT：tick 編號歸零
            wasActive = active;
            if (!active)
            {
                for (int i = 0; i < 4; i++) Chassis.WheelPower[i] = 0f;
                return;
            }

            long simNs = tickIndex * 1_000_000_000L / TicksPerSecond;
            var tick = new Protocol.TickMsg
            {
                TickIndex = tickIndex,
                SimTimeNs = simNs,
                Gamepad1 = GamepadMapper.ToBlock(Router != null ? Router.Read(1) : default),
                Gamepad2 = GamepadMapper.ToBlock(Router != null ? Router.Read(2) : default),
                Yaw = RelativeYaw(Chassis.HeadingRad, yawBase),
                YawRate = Chassis.OmegaRad,
            };
            var spec = MotorCatalog.Get(Chassis.MotorId);
            for (int i = 0; i < 4; i++)
            {
                tick.EncoderTicks[i] = (Chassis.EncoderTicks[i] - encBase[i]) * MountSign.Value[i];   // Direction 由假 SDK 處理
                tick.EncoderVel[i] = EncoderVelTicksPerSec(Chassis.WheelOmega[i], spec.TicksPerRev, Chassis.GearRatio, MountSign.Value[i]);
            }
            tick.Battery = Chassis.BatteryVoltage;
            tickIndex++;
            Model.OnSimTick(simNs);

            var m = srv.Tick(tick);
            TickTimedOut = srv.LastTickTimedOut;
            Drain();
            for (int i = 0; i < 4 && i < m.Motors.Length; i++) Chassis.WheelPower[i] = Mathf.Clamp(m.Motors[i].Power, -1f, 1f) * MountSign.Value[i];
            Chassis.Brake = BrakeFrom(m);
        }
    }
}

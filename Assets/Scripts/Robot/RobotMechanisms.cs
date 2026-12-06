using System.Collections.Generic;
using FtcSim.Bridge;
using UnityEngine;

namespace FtcSim
{
    /// <summary>吸球／存球／發射（做法 B）。裝置由 RobotConfig 的零件決定，名稱就是程式裡的 hardwareMap 名稱。</summary>
    [DefaultExecutionOrder(-50)]
    public class RobotMechanisms : MonoBehaviour, IAuxHardware
    {
        class Dev
        {
            public Protocol.AuxDevice Info; public PartConfig Part;
            public RollerMotor Motor; public float ServoPos = -1f;
            public Transform Visual; public Quaternion Rest; public float Angle;
        }

        readonly List<Dev> devs = new List<Dev>();
        readonly List<Protocol.AuxDevice> infos = new List<Protocol.AuxDevice>();
        RobotConfig cfg;
        MecanumChassis chassis;
        Dev intake, flywheel, feeder, compression;
        float sinceFire = 10f;

        public BallStorage Storage { get; private set; }
        public int Version { get; private set; }
        public IList<Protocol.AuxDevice> Devices => infos;
        public int Launched { get; private set; }
        public int Intaken { get; private set; }
        public float FlywheelOmega => flywheel?.Motor.Omega ?? 0f;
        public float LastExitSpeed { get; private set; }

        public static RobotMechanisms Attach(GameObject robot, RobotConfig config, LoadedRobotModel model, MecanumChassis ch)
        {
            var m = robot.AddComponent<RobotMechanisms>();
            m.Build(config, model, ch);
            return m;
        }

        void Build(RobotConfig config, LoadedRobotModel model, MecanumChassis ch)
        {
            cfg = config; chassis = ch;
            Storage = new BallStorage(config.Capacity);
            foreach (var p in config.Parts)
            {
                if (p.Role != PartRole.Intake && p.Role != PartRole.Flywheel && p.Role != PartRole.Feeder && p.Role != PartRole.Servo) continue;
                var d = new Dev { Part = p };
                var t = model?.Find(p.NodePath);
                if (t != null) { d.Visual = t; d.Rest = t.localRotation; }
                if (p.Role == PartRole.Servo)
                {
                    d.Info = new Protocol.AuxDevice { Name = p.HardwareName, Kind = Protocol.AuxServo };
                    if (compression == null) compression = d;
                }
                else
                {
                    var spec = MotorCatalog.Get(p.MotorId);
                    float j = p.Role == PartRole.Flywheel ? config.FlywheelInertiaKgM2 : (p.Role == PartRole.Intake ? 0.0005f : 0.0003f);
                    d.Motor = new RollerMotor(spec, p.GearRatio, j);
                    d.Info = new Protocol.AuxDevice { Name = p.HardwareName, Kind = Protocol.AuxMotor, TicksPerRev = spec.TicksPerRev, MaxRpm = spec.FreeSpeedRpm };
                    if (p.Role == PartRole.Intake && intake == null) intake = d;
                    else if (p.Role == PartRole.Flywheel && flywheel == null) flywheel = d;
                    else if (p.Role == PartRole.Feeder && feeder == null) feeder = d;
                }
                devs.Add(d); infos.Add(d.Info);
            }
            Version++;
        }

        // ---------- IAuxHardware ----------
        public void ReadEncoders(double[] ticks, double[] vel)
        {
            for (int i = 0; i < devs.Count && i < ticks.Length; i++)
            {
                var m = devs[i].Motor;
                ticks[i] = m != null ? m.Ticks : 0.0;
                vel[i] = m != null ? m.TicksPerSec : 0.0;
            }
        }

        public void Apply(Protocol.MotorCmd[] cmds, int offset)
        {
            for (int i = 0; i < devs.Count; i++)
            {
                int k = offset + i;
                if (k >= cmds.Length) { Zero(devs[i]); continue; }
                var d = devs[i];
                if (d.Motor != null) { d.Motor.Power = Mathf.Clamp(cmds[k].Power, -1f, 1f); d.Motor.Brake = cmds[k].ZeroPower == 0; }
                else if (cmds[k].Power >= 0f) d.ServoPos = Mathf.Clamp01(cmds[k].Power);
            }
        }

        public void ZeroAll() { foreach (var d in devs) Zero(d); }
        static void Zero(Dev d) { if (d.Motor != null) { d.Motor.Power = 0f; d.Motor.Brake = true; } }

        /// <summary>目前壓縮量伺服對應的效率（沒有伺服時 1）。</summary>
        public float CurrentEfficiency =>
            compression == null || compression.ServoPos < 0f ? (cfg.CompressionEfficiency(180f))
            : cfg.CompressionEfficiency(MechanismMath.ServoAngle(compression.ServoPos));

        // ---------- 物理 ----------
        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            float v = chassis != null ? chassis.BatteryVoltage : 12.5f;
            sinceFire += dt;
            foreach (var d in devs) if (d.Motor != null) d.Motor.Step(dt, v);
            TryIntake();
            TryLaunch();
        }

        static float Dir(Dev d) => d.Part.Reversed ? -1f : 1f;

        void TryIntake()
        {
            if (intake == null || Storage.Full) return;
            if (!MechanismMath.CanIntake(intake.Motor.Omega * Dir(intake), intake.Part.RadiusM, Storage.Full)) return;
            var tr = transform;
            Vector3 half = cfg.IntakeSize * 0.5f;
            var all = GamePieceManager.All;
            for (int i = all.Count - 1; i >= 0 && !Storage.Full; i--)
            {
                var p = all[i];
                if (p == null || p.Body == null) continue;
                Vector3 local = tr.InverseTransformPoint(p.Body.position) - cfg.IntakeCenter;
                if (Mathf.Abs(local.x) > half.x + p.Radius || Mathf.Abs(local.y) > half.y + p.Radius || Mathf.Abs(local.z) > half.z + p.Radius) continue;
                if (Storage.TryAdd(p.Kind, p.Body.mass)) { Intaken++; GamePieceManager.Remove(p); }
            }
        }

        void TryLaunch()
        {
            if (flywheel == null || feeder == null) return;
            float fwOmega = flywheel.Motor.Omega * Dir(flywheel);
            if (!MechanismMath.CanLaunch(feeder.Motor.Power * Dir(feeder), fwOmega, flywheel.Part.RadiusM, Storage.Count, sinceFire)) return;
            if (feeder.Motor.Power * Dir(feeder) < 0f || fwOmega < 0f) return;   // 反轉 = 不出球
            if (!Storage.TryTake(out var s)) return;
            sinceFire = 0f;
            float speed = MechanismMath.ExitSpeed(fwOmega, flywheel.Part.RadiusM, CurrentEfficiency);
            LastExitSpeed = speed;
            var tr = transform;
            Vector3 dir = tr.TransformDirection(cfg.LauncherDirection.normalized);
            Vector3 pos = tr.TransformPoint(cfg.LauncherPosition);
            Vector3 vel = dir * speed + (chassis != null ? chassis.Body.linearVelocity : Vector3.zero);
            GamePieceManager.Spawn(s.Kind, pos, vel);
            flywheel.Motor.DrainEnergy(MechanismMath.KineticEnergy(s.Mass, speed));
            Launched++;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            foreach (var d in devs)
            {
                if (d.Visual == null) continue;
                if (d.Motor != null)
                {
                    d.Angle = (d.Angle + d.Motor.Omega * Mathf.Rad2Deg * dt) % 360f;
                    d.Visual.localRotation = d.Rest * Quaternion.AngleAxis(d.Angle, d.Part.SpinAxis);
                }
                else if (d.ServoPos >= 0f)
                    d.Visual.localRotation = d.Rest * Quaternion.AngleAxis(MechanismMath.ServoAngle(d.ServoPos), d.Part.SpinAxis);
            }
        }
    }
}

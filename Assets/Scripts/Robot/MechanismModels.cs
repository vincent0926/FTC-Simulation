using System;
using System.Collections.Generic;

namespace FtcSim
{
    /// <summary>吸球滾輪／飛輪／送球輪的馬達 + 轉動慣量。正功率 → ω 為正（輸出軸，rad/s）。</summary>
    public class RollerMotor
    {
        readonly DcMotorModel model;
        public readonly double TicksPerRev;
        public readonly float GearRatio;
        public readonly float Inertia;       // 輸出軸端的轉動慣量 kg·m²
        public float Omega;                  // rad/s
        public double Ticks;                 // 累計編碼器（馬達端，ticks）
        public float Power;
        public bool Brake;

        public RollerMotor(MotorSpec spec, float gearRatio, float inertia)
        {
            model = new DcMotorModel(spec, gearRatio);
            TicksPerRev = spec.TicksPerRev; GearRatio = gearRatio; Inertia = Math.Max(1e-6f, inertia);
        }

        /// <summary>解析積分：轉矩 = a − c·ω（線性馬達），ω 以指數趨近 a/c，dt 多大都穩定。</summary>
        public void Step(float dt, float voltage)
        {
            model.Power = Power; model.Brake = Brake; model.Voltage = voltage;
            float a = model.Torque(0f);
            float c = (a - model.Torque(1f));
            if (c <= 1e-9f) { Omega += a / Inertia * dt; }
            else
            {
                float winf = a / c;
                Omega = winf + (Omega - winf) * (float)Math.Exp(-c * dt / Inertia);
            }
            Ticks += Omega * dt / (2.0 * Math.PI) * GearRatio * TicksPerRev;
        }

        /// <summary>馬達端速度 ticks/s。</summary>
        public double TicksPerSec => Omega / (2.0 * Math.PI) * GearRatio * TicksPerRev;

        /// <summary>發射一顆球帶走的動能（J）→ 轉速下降，不會變號。</summary>
        public void DrainEnergy(float joules)
        {
            float e = 0.5f * Inertia * Omega * Omega - joules;
            Omega = e <= 0f ? 0f : (float)Math.Sqrt(2f * e / Inertia) * Math.Sign(Omega);
        }
    }

    /// <summary>機器人內的存球：球從畫面收起，只記顏色序列與容量。</summary>
    public class BallStorage
    {
        public struct Stored { public GamePieceKind Kind; public float Mass; }
        readonly List<Stored> balls = new List<Stored>();
        public int Capacity;
        public BallStorage(int capacity) { Capacity = capacity; }
        public int Count => balls.Count;
        public bool Full => balls.Count >= Capacity;
        public IReadOnlyList<Stored> Balls => balls;

        public bool TryAdd(GamePieceKind kind, float mass)
        {
            if (Full) return false;
            balls.Add(new Stored { Kind = kind, Mass = mass });
            return true;
        }

        /// <summary>先進先出。</summary>
        public bool TryTake(out Stored s)
        {
            if (balls.Count == 0) { s = default; return false; }
            s = balls[0]; balls.RemoveAt(0);
            return true;
        }

        public void Clear() => balls.Clear();
    }

    public static class MechanismMath
    {
        public const float IntakeMinSurfaceSpeed = 1.0f;   // m/s，滾輪面速度低於這個吸不進
        public const float LaunchMinSurfaceSpeed = 3.0f;   // m/s，飛輪面速度低於這個送球不會出球
        public const float FeederMinPower = 0.1f;
        public const float FireIntervalSec = 0.25f;

        /// <summary>伺服位置 [0,1] → 角度（180° 伺服）。</summary>
        public static float ServoAngle(float position) => Math.Max(0f, Math.Min(1f, position)) * 180f;

        /// <summary>出球速度 = 飛輪面速度 × 壓縮量效率。</summary>
        public static float ExitSpeed(float flywheelOmega, float wheelRadius, float efficiency) =>
            Math.Abs(flywheelOmega) * wheelRadius * efficiency;

        public static float KineticEnergy(float mass, float speed) => 0.5f * mass * speed * speed;

        public static bool CanIntake(float rollerOmega, float radius, bool full) => !full && rollerOmega * radius >= IntakeMinSurfaceSpeed;

        public static bool CanLaunch(float feederPower, float flywheelOmega, float radius, int stored, float sinceLastFire) =>
            stored > 0 && Math.Abs(feederPower) >= FeederMinPower && Math.Abs(flywheelOmega) * radius >= LaunchMinSurfaceSpeed
            && sinceLastFire >= FireIntervalSec;
    }
}

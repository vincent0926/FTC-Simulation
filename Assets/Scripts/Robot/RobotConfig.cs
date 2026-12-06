using System;
using System.Collections.Generic;
using UnityEngine;

namespace FtcSim
{
    public enum PartRole { Cosmetic, Wheel, Intake, Flywheel, Feeder, Servo }
    public enum WheelCorner { None, FrontLeft, FrontRight, BackLeft, BackRight }

    /// <summary>One GLB node mapped to a role. Keyed by node path ("Chassis/Wheel_FL"), never by index.</summary>
    [Serializable]
    public class PartConfig
    {
        public string NodePath;
        public PartRole Role;
        public WheelCorner Corner;
        public string HardwareName;   // e.g. "intake"
        public string MotorId = "gobilda-5203-312";
        public float GearRatio = 1f;
        public bool Reversed;
        public float RadiusM = 0.0485f; // wheel / roller / flywheel radius
        public Vector3 SpinAxis = Vector3.right; // local axis the part rotates about
    }

    [Serializable]
    public class CompressionPoint { public float Angle; public float Efficiency; }

    [Serializable]
    public class RobotConfig
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        public string Name = "robot";
        public string GlbFile;               // relative to this JSON
        public float ModelScale = 1f;        // import correction
        public Vector3 ModelRotationEuler;   // import correction (degrees)
        public float MassKg = 12f;
        public Vector3 CollisionCenter;      // robot-local, metres
        public Vector3 CollisionSize = new Vector3(0.4572f, 0.4572f, 0.4572f); // 18 in cube
        public bool AutoCollision = true;
        public Vector3 IntakeCenter;         // robot-local
        public Vector3 IntakeSize = new Vector3(0.3f, 0.15f, 0.12f);
        public Vector3 LauncherPosition;     // robot-local
        public Vector3 LauncherDirection = Vector3.forward;
        public int Capacity = 3;
        public float FlywheelInertiaKgM2 = 0.0004f;
        public List<PartConfig> Parts = new List<PartConfig>();
        public List<CompressionPoint> Compression = DefaultCompression();

        public static List<CompressionPoint> DefaultCompression() => new List<CompressionPoint>
        {
            new CompressionPoint { Angle = 0f, Efficiency = 0.3f },
            new CompressionPoint { Angle = 180f, Efficiency = 1.0f },
        };

        /// <summary>Piecewise-linear lookup of launch efficiency for a servo angle in degrees; clamps at the ends.</summary>
        public float CompressionEfficiency(float angleDeg)
        {
            var t = Compression;
            if (t == null || t.Count == 0) return 1f;
            var s = new List<CompressionPoint>(t);
            s.Sort((a, b) => a.Angle.CompareTo(b.Angle));
            if (angleDeg <= s[0].Angle) return s[0].Efficiency;
            for (int i = 1; i < s.Count; i++)
            {
                if (angleDeg <= s[i].Angle)
                {
                    float span = s[i].Angle - s[i - 1].Angle;
                    if (span <= 0f) return s[i].Efficiency;
                    float f = (angleDeg - s[i - 1].Angle) / span;
                    return Mathf.Lerp(s[i - 1].Efficiency, s[i].Efficiency, f);
                }
            }
            return s[s.Count - 1].Efficiency;
        }

        public PartConfig FindPart(string nodePath) => Parts.Find(p => p.NodePath == nodePath);
        public PartConfig FindByHardware(string name) => Parts.Find(p => p.HardwareName == name);

        /// <summary>Returns human-readable problems; empty list means usable.</summary>
        public List<string> Validate()
        {
            var errs = new List<string>();
            var seen = new HashSet<string>();
            var corners = new HashSet<WheelCorner>();
            foreach (var p in Parts)
            {
                if (string.IsNullOrEmpty(p.NodePath)) errs.Add("part with empty NodePath");
                if (p.Role != PartRole.Cosmetic && p.Role != PartRole.Wheel && string.IsNullOrEmpty(p.HardwareName))
                    errs.Add($"{p.NodePath}: role {p.Role} needs a hardware name");
                if (!string.IsNullOrEmpty(p.HardwareName) && !seen.Add(p.HardwareName))
                    errs.Add($"duplicate hardware name '{p.HardwareName}'");
                if (p.Role == PartRole.Wheel && p.Corner == WheelCorner.None) errs.Add($"{p.NodePath}: wheel needs a corner");
                if (p.Role == PartRole.Wheel && p.Corner != WheelCorner.None && !corners.Add(p.Corner))
                    errs.Add($"two wheels on corner {p.Corner}");
                // 這一版 Java 端的底盤馬達固定是 goBILDA 5203 312 rpm（537.7 tick/rev）、左右鏡像安裝；其他設定會讓速度與 tick 對不起來
                if (p.Role == PartRole.Wheel && p.MotorId != "gobilda-5203-312") errs.Add($"{p.NodePath}: drive wheels must use gobilda-5203-312 in this version (host drive motors are fixed)");
                if (p.Role == PartRole.Wheel && !Mathf.Approximately(p.GearRatio, 1f)) errs.Add($"{p.NodePath}: drive wheel gear ratio must be 1 in this version");
                if (p.Role == PartRole.Wheel && p.Reversed) errs.Add($"{p.NodePath}: reversing a drive wheel is not supported yet (use setDirection in the program)");
                if (p.GearRatio <= 0f) errs.Add($"{p.NodePath}: gear ratio must be > 0");
            }
            if (Capacity < 0) errs.Add("capacity must be >= 0");
            return errs;
        }

        public string ToJson() => JsonUtility.ToJson(this, true);

        public static RobotConfig FromJson(string json)
        {
            var c = JsonUtility.FromJson<RobotConfig>(json);
            if (c == null) throw new ArgumentException("not a robot config");
            if (c.Version > CurrentVersion) throw new ArgumentException($"config version {c.Version} is newer than supported {CurrentVersion}");
            if (c.Compression == null || c.Compression.Count == 0) c.Compression = DefaultCompression();
            return c;
        }

        public static RobotConfig Load(string path)
        {
            var c = FromJson(System.IO.File.ReadAllText(path));
            return c;
        }

        public void Save(string path) => System.IO.File.WriteAllText(path, ToJson());
    }
}

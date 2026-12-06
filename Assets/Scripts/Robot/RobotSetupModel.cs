using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FtcSim
{
    /// <summary>機器人設定頁的編輯邏輯（不含畫面），方便單元測試。</summary>
    public static class RobotSetupModel
    {
        static readonly PartRole[] Roles = (PartRole[])Enum.GetValues(typeof(PartRole));
        static readonly WheelCorner[] Corners = (WheelCorner[])Enum.GetValues(typeof(WheelCorner));

        /// <summary>零件的設定；沒有就建立一筆（預設純外觀，從設定移除即可回到外觀）。</summary>
        public static PartConfig GetOrAdd(RobotConfig cfg, string nodePath)
        {
            var p = cfg.FindPart(nodePath);
            if (p != null) return p;
            p = new PartConfig { NodePath = nodePath, Role = PartRole.Cosmetic };
            cfg.Parts.Add(p);
            return p;
        }

        /// <summary>切換角色；換到新角色時補上合理預設（硬體名稱、馬達、半徑）。</summary>
        public static void CycleRole(RobotConfig cfg, PartConfig p)
        {
            p.Role = Roles[(Array.IndexOf(Roles, p.Role) + 1) % Roles.Length];
            ApplyRoleDefaults(cfg, p);
        }

        public static void ApplyRoleDefaults(RobotConfig cfg, PartConfig p)
        {
            switch (p.Role)
            {
                case PartRole.Wheel: p.HardwareName = ""; p.MotorId = "gobilda-5203-312"; p.RadiusM = 0.048f; break;
                case PartRole.Intake: Default(cfg, p, "intake", "gobilda-5203-1150", 0.03f); break;
                case PartRole.Flywheel: Default(cfg, p, "flywheel", "gobilda-5203-6000", 0.048f); break;
                case PartRole.Feeder: Default(cfg, p, "feeder", "rev-core-hex", 0.02f); break;
                case PartRole.Servo: Default(cfg, p, "compression", "", 0f); break;
                default: p.HardwareName = ""; p.Corner = WheelCorner.None; break;
            }
            if (p.Role != PartRole.Wheel) p.Corner = WheelCorner.None;
        }

        static void Default(RobotConfig cfg, PartConfig p, string name, string motor, float radius)
        {
            bool taken = cfg.Parts.Exists(o => o != p && o.HardwareName == name);
            p.HardwareName = taken ? "" : name;
            p.MotorId = motor; p.RadiusM = radius;
        }

        public static void CycleCorner(PartConfig p) => p.Corner = Corners[(Array.IndexOf(Corners, p.Corner) + 1) % Corners.Length];

        public static void CycleMotor(PartConfig p)
        {
            var ids = MotorCatalog.Ids.ToList();
            int i = ids.IndexOf(p.MotorId);
            p.MotorId = ids[(i + 1 + ids.Count) % ids.Count];
        }

        public static void Remove(RobotConfig cfg, string nodePath) => cfg.Parts.RemoveAll(p => p.NodePath == nodePath);

        public static bool TryFloat(string s, out float v) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !float.IsNaN(v) && !float.IsInfinity(v);

        public static string Fmt(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

        public static void AddCompressionRow(RobotConfig cfg) =>
            cfg.Compression.Add(new CompressionPoint { Angle = cfg.Compression.Count > 0 ? cfg.Compression.Max(c => c.Angle) + 10f : 0f, Efficiency = 1f });

        public static void RemoveCompressionRow(RobotConfig cfg, int index)
        {
            if (cfg.Compression.Count > 1 && index >= 0 && index < cfg.Compression.Count) cfg.Compression.RemoveAt(index);
        }

        /// <summary>新 GLB 還沒有設定檔時，自動猜一份起點：名稱含 wheel / 輪 的零件先標成輪子的候選（不指定角落，由使用者確認）。</summary>
        public static RobotConfig NewForGlb(string glbFileName)
        {
            return new RobotConfig { Name = System.IO.Path.GetFileNameWithoutExtension(glbFileName), GlbFile = glbFileName };
        }
    }
}

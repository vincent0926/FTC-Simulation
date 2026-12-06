using System.Collections.Generic;
using UnityEngine;

namespace FtcSim
{
    /// <summary>Robot built from a GLB model plus a RobotConfig. Same physics (MecanumChassis) as BuiltinRobot.</summary>
    public class ConfiguredRobot : MonoBehaviour
    {
        public MecanumChassis Chassis { get; private set; }
        public RobotConfig Config { get; private set; }
        public LoadedRobotModel Model { get; private set; }
        public RobotMechanisms Mechanisms { get; private set; }
        public readonly List<string> Warnings = new List<string>();

        class Spinner { public Transform T; public Quaternion Rest; public Vector3 Axis; public int Wheel = -1; public float Sign = 1f; public PartConfig Part; }
        readonly List<Spinner> spinners = new List<Spinner>();

        public struct Geometry { public float HalfTrack, HalfWheelbase; public bool Complete; }

        /// <summary>Half track / half wheelbase from wheel positions in robot space (x = right, z = forward), indexed by corner FL FR BL BR.</summary>
        public static Geometry DeriveGeometry(Vector3?[] wheelPos)
        {
            var g = new Geometry { HalfTrack = 0.190f, HalfWheelbase = 0.168f };
            float sx = 0, sz = 0; int n = 0;
            foreach (var p in wheelPos) if (p.HasValue) { sx += Mathf.Abs(p.Value.x); sz += Mathf.Abs(p.Value.z); n++; }
            if (n > 0) { g.HalfTrack = sx / n; g.HalfWheelbase = sz / n; }
            g.Complete = n == 4;
            return g;
        }

        public static int CornerIndex(WheelCorner c) => c switch
        {
            WheelCorner.FrontLeft => 0, WheelCorner.FrontRight => 1, WheelCorner.BackLeft => 2, WheelCorner.BackRight => 3, _ => -1,
        };

        public static ConfiguredRobot Create(LoadedRobotModel model, RobotConfig cfg, Alliance alliance)
        {
            var go = new GameObject("ConfiguredRobot");
            var rb = go.AddComponent<Rigidbody>();
            var robot = go.AddComponent<ConfiguredRobot>();
            robot.Config = cfg; robot.Model = model;

            // 模型放在車身下:原點 = 車中心,高度讓最低點貼地
            model.Root.transform.SetParent(go.transform, false);
            var b0 = RobotModelLoader.ComputeBounds(go.transform, go.transform);   // 含縮放與旋轉（go 此時在世界原點）
            var lp = model.Root.transform.localPosition;
            lp.y -= b0.min.y;   // 只在 Y 方向抬到地面
            model.Root.transform.localPosition = lp;
            var bounds = RobotModelLoader.ComputeBounds(go.transform, go.transform);

            var col = go.AddComponent<BoxCollider>();
            if (cfg.AutoCollision) { col.center = bounds.center; col.size = bounds.size; }
            else { col.center = cfg.CollisionCenter; col.size = cfg.CollisionSize; }
            col.sharedMaterial = new PhysicsMaterial("robot")
            {
                staticFriction = 0f, dynamicFriction = 0f, bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum,
            };

            var ch = go.AddComponent<MecanumChassis>();
            robot.Chassis = ch;
            ch.Mass = cfg.MassKg;
            robot.Setup(go.transform, ch, cfg, model);
            robot.Mechanisms = RobotMechanisms.Attach(go, cfg, model, ch);

            BuiltinRobot.StartPose(alliance, out var xz, out var h);
            ch.SetPose(xz, h);
            return robot;
        }

        void Setup(Transform robotRoot, MecanumChassis ch, RobotConfig cfg, LoadedRobotModel model)
        {
            var wheelPos = new Vector3?[4];
            PartConfig firstWheel = null;
            foreach (var p in cfg.Parts)
            {
                var t = model.Find(p.NodePath);
                if (t == null) { Warnings.Add($"part '{p.NodePath}' not found in model (model has: {string.Join(", ", model.Parts.GetRange(0, Mathf.Min(8, model.Parts.Count)).ConvertAll(x => x.Path))})"); continue; }
                if (p.Role == PartRole.Wheel)
                {
                    int i = CornerIndex(p.Corner);
                    if (i < 0) continue;
                    var wb = RendererCenterLocal(robotRoot, t);
                    wheelPos[i] = wb;
                    if (firstWheel == null) firstWheel = p;
                    spinners.Add(new Spinner { T = t, Rest = t.localRotation, Axis = p.SpinAxis, Wheel = i, Sign = p.Reversed ? -1f : 1f, Part = p });
                }
                else if (p.Role == PartRole.Intake || p.Role == PartRole.Flywheel || p.Role == PartRole.Feeder)
                {
                    spinners.Add(new Spinner { T = t, Rest = t.localRotation, Axis = p.SpinAxis, Sign = p.Reversed ? -1f : 1f, Part = p });
                }
            }
            var g = DeriveGeometry(wheelPos);
            if (!g.Complete) Warnings.Add("not all four wheels are mapped; using default track/wheelbase");
            ch.HalfTrack = g.HalfTrack; ch.HalfWheelbase = g.HalfWheelbase;
            if (firstWheel != null)
            {
                ch.WheelRadius = firstWheel.RadiusM;
                ch.MotorId = firstWheel.MotorId;
                ch.GearRatio = firstWheel.GearRatio;
            }
            foreach (var w in model.Warnings) Warnings.Add(w);
        }

        static Vector3 RendererCenterLocal(Transform root, Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return root.InverseTransformPoint(t.position);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return root.InverseTransformPoint(b.center);
        }

        void LateUpdate()
        {
            var ch = Chassis;
            if (ch == null || ch.EncoderTicks == null) return;
            var spec = MotorCatalog.Get(ch.MotorId);
            foreach (var s in spinners)
            {
                if (s.T == null || s.Wheel < 0) continue;
                double rev = ch.EncoderTicks[s.Wheel] / (spec.TicksPerRev * ch.GearRatio);
                float deg = (float)(rev % 1.0 * 360.0) * s.Sign;
                s.T.localRotation = s.Rest * Quaternion.AngleAxis(deg, s.Axis);
            }
        }
    }
}

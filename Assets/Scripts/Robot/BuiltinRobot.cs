using UnityEngine;

namespace FtcSim
{
    // 內建機器人(階段 1):18 × 18 in 方塊車身 + 四個麥克納姆輪外觀,物理在 MecanumChassis。
    //
    // 起始位置(本專案定義,手冊未規定測試模式起點):
    //   紅方:車尾貼紅方聯盟牆(場地 -X)、離牆 5 mm,左右置中 → 車中心 (x, z) = (-(WallInner − 0.2286 − 0.005), 0) = (-1.559, 0),
    //         車頭朝 +X(朝場內),HeadingRad = 0。
    //   藍方:點對稱 (x, z) → (−x, −z),車頭朝 -X(HeadingRad = π)。
    //   預載 4 顆 POLLEN 放在車子左側(紅方 +Z 側)地上,見 GamePieceManager.PreloadPositions。
    public class BuiltinRobot : MonoBehaviour
    {
        public const float Size = 0.4572f;            // 18 in
        public const float HalfSize = Size / 2f;
        public const float BodyHeight = 0.15f;         // 碰撞體高度
        public const float WallGap = 0.005f;

        public MecanumChassis Chassis { get; private set; }
        readonly Transform[] wheels = new Transform[4];

        public static void StartPose(Alliance a, out Vector2 xz, out float headingRad)
        {
            float x = -(FieldCad.WallInner - HalfSize - WallGap);
            if (a == Alliance.Red) { xz = new Vector2(x, 0f); headingRad = 0f; }
            else { xz = new Vector2(-x, 0f); headingRad = Mathf.PI; }
        }

        static readonly Color BodyColor = new Color(0.20f, 0.21f, 0.24f);
        static readonly Color PlateColor = new Color(0.55f, 0.57f, 0.62f);
        static readonly Color WheelColor = new Color(0.08f, 0.08f, 0.09f);
        static readonly Color HubColor = new Color(0.75f, 0.60f, 0.15f);

        public static BuiltinRobot Create(Alliance alliance)
        {
            var go = new GameObject("BuiltinRobot");
            // 碰撞體:無摩擦(地面摩擦由 MecanumChassis 給)、不彈
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, BodyHeight / 2f + 0.002f, 0f);
            col.size = new Vector3(Size, BodyHeight, Size);
            col.sharedMaterial = new PhysicsMaterial("robot")
            {
                staticFriction = 0f, dynamicFriction = 0f, bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum,
            };
            go.AddComponent<Rigidbody>();
            var robot = go.AddComponent<BuiltinRobot>();
            robot.Chassis = go.AddComponent<MecanumChassis>();
            robot.BuildVisuals(alliance);
            StartPose(alliance, out var xz, out var h);
            robot.Chassis.SetPose(xz, h);
            return robot;
        }

        static GameObject VisualBox(string name, Transform parent, Vector3 center, Vector3 size, Color c)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = center;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = FieldBuilder.MakeMat(c);
            return g;
        }

        void BuildVisuals(Alliance alliance)
        {
            var t = transform;   // 本地 +Z = 車頭、+X = 車右
            var allianceColor = alliance == Alliance.Red ? new Color(0.85f, 0.15f, 0.15f) : new Color(0.15f, 0.35f, 0.90f);
            var ch = Chassis;
            float frameW = 2f * (ch.HalfTrack - 0.03f);                // 車架夾在左右輪之間
            // 底板與左右側板
            VisualBox("Base", t, new Vector3(0f, 0.035f, 0f), new Vector3(frameW, 0.012f, Size - 0.01f), PlateColor);
            VisualBox("SideL", t, new Vector3(-frameW / 2f, 0.07f, 0f), new Vector3(0.012f, 0.07f, Size), BodyColor);
            VisualBox("SideR", t, new Vector3(frameW / 2f, 0.07f, 0f), new Vector3(0.012f, 0.07f, Size), BodyColor);
            // 上層(電控)與前方保險桿(聯盟色,標出車頭)
            VisualBox("Deck", t, new Vector3(0f, 0.13f, -0.03f), new Vector3(frameW - 0.02f, 0.04f, Size - 0.12f), BodyColor);
            VisualBox("Bumper", t, new Vector3(0f, 0.06f, HalfSize - 0.015f), new Vector3(Size, 0.07f, 0.03f), allianceColor);
            VisualBox("Arrow", t, new Vector3(0f, 0.152f, 0.08f), new Vector3(0.04f, 0.004f, 0.16f), allianceColor);
            VisualBox("Rear", t, new Vector3(0f, 0.06f, -HalfSize + 0.01f), new Vector3(frameW, 0.05f, 0.02f), BodyColor);

            // 輪子:FL, FR, BL, BR
            float r = ch.WheelRadius;
            float[] side = { -1f, 1f, -1f, 1f };   // -1 = 左(本地 -X)
            float[] fore = { 1f, 1f, -1f, -1f };
            for (int i = 0; i < 4; i++)
            {
                var pivot = new GameObject("Wheel" + i).transform;
                pivot.SetParent(t, false);
                pivot.localPosition = new Vector3(side[i] * ch.HalfTrack, r, fore[i] * ch.HalfWheelbase);
                var tire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);   // 圓柱軸 = 本地 Y → 轉成左右向
                Object.Destroy(tire.GetComponent<Collider>());
                tire.transform.SetParent(pivot, false);
                tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                tire.transform.localScale = new Vector3(2f * r, 0.019f, 2f * r);
                tire.GetComponent<Renderer>().sharedMaterial = FieldBuilder.MakeMat(WheelColor);
                // 斜紋(看得出輪子在轉、也看得出 X 型滾子方向)
                var stripe = VisualBox("Roller", pivot, Vector3.zero, new Vector3(0.042f, 0.012f, 2f * r + 0.004f), HubColor);
                bool slashLeft = i == 0 || i == 3;   // X 型:FL/BR 一組、FR/BL 一組
                stripe.transform.localRotation = Quaternion.Euler(0f, slashLeft ? 45f : -45f, 0f);
                wheels[i] = pivot;
            }
        }

        void LateUpdate()
        {
            var ch = Chassis;
            if (ch == null || ch.EncoderTicks == null) return;
            var spec = MotorCatalog.Get(ch.MotorId);
            for (int i = 0; i < 4; i++)
            {
                if (wheels[i] == null) continue;
                double rev = ch.EncoderTicks[i] / (spec.TicksPerRev * ch.GearRatio);
                float deg = (float)(rev % 1.0 * 360.0);
                wheels[i].localRotation = Quaternion.Euler(deg, 0f, 0f);   // 繞本地 X(左右軸),正轉 = 往前滾
            }
        }
    }
}

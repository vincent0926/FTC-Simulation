using System.Collections.Generic;
using UnityEngine;

namespace FtcSim
{
    // HIVE 本體(會翻的部分):HingeJoint 繞 FieldBuilder.HivePivot(a),角度限制 ±停止角(CAD 開場傾角 30°),
    // 過中心扭矩 τ = HiveOverCenterTorque · sign(angle) 維持雙穩態,外加 HiveDamping 黏滯阻尼(阻尼器)。
    // 每個 FixedUpdate 把角度餵給 HiveTipDetector。
    //
    // 座標與 CELL 編號(依 docs/field-measurements.md 與場地設定指南 11.1):
    //   HIVE 本地 +X = 鉸鏈軸(= 場地 +X)、+Z = 長軸。CELL 0 在本地 -Z 端(場地 -Z = 觀眾側),CELL 1 在 +Z 端(計分台側)。
    //   AngleDeg > 0 = +Z 端抬高 = CELL 1 朝上;< 0 = CELL 0 朝上(和 HiveTipDetector 的 -stop = CELL 0、+stop = CELL 1 一致)。
    //   紅方:開場 CELL 0(觀眾側)朝上,角度 -30°;朝下的 CELL 1 指向遠端牆的 FLOWER 0 (-0.594, +1.728)。
    //   藍方:開場 CELL 1(計分台側)朝上,角度 +30°;朝下的 CELL 0 指向觀眾側牆的 FLOWER 1 (+0.594, -1.728)。
    //   →「指向 FLOWER 的 CELL 朝下」。
    //   「靠同色聯盟區那側」= 紅方 CELL 的 -X 側壁、藍方的 +X 側壁(CAD 預擺 NECTAR 也在這側)。
    public class Hive : MonoBehaviour
    {
        public Alliance Alliance;
        public HiveTipDetector Detector;
        public float AngleDeg;
        public int UpCell => Detector != null ? Detector.UpCell : MatchStartUpCell(Alliance);

        public Rigidbody Body { get; private set; }
        public HingeJoint Joint { get; private set; }

        static readonly Hive[] instances = new Hive[2];

        public static Hive Get(Alliance a) => instances[(int)a];

        // CELL 0 在本地 -Z、CELL 1 在本地 +Z
        public static float CellSign(int cell) => cell == 0 ? -1f : 1f;
        public static int MatchStartUpCell(Alliance a) => a == Alliance.Red ? 0 : 1;
        public static float MatchStartAngle(Alliance a) => a == Alliance.Red ? -FieldCad.HiveStopAngleDeg : FieldCad.HiveStopAngleDeg;

        // 角度(本專案定義,+ = +Z 端抬高)→ 剛體旋轉。Unity 繞 +X 正轉會讓 +Z 往下,所以取負號。
        static Quaternion RotationFor(float angleDeg) => Quaternion.Euler(-angleDeg, 0f, 0f);

        static Vector3 PivotPosition(Alliance a)
        {
            var p = FieldBuilder.HivePivot(a);
            return p != null ? p.position : new Vector3((a == Alliance.Red ? -1f : 1f) * FieldCad.HivePivotX, FieldCad.HivePivotY, 0f);
        }

        public static Vector3 MatchStartLocalToWorld(Alliance a, Vector3 local) => PivotPosition(a) + RotationFor(MatchStartAngle(a)) * local;

        // 開場朝上 CELL 的 3 顆 NECTAR(本地座標):貼後壁、坐在地板上、從同色聯盟側的側壁開始並排
        public static IEnumerable<Vector3> MatchStartNectarLocal(Alliance a, float r, float gap)
        {
            float sx = a == Alliance.Red ? -1f : 1f;
            float sz = CellSign(MatchStartUpCell(a));
            for (int i = 0; i < 3; i++)
            {
                float x = sx * (FieldCad.HiveCellInnerHalfX - r - gap - i * (2f * r + gap));
                yield return new Vector3(x, FieldCad.HiveFloorY + r + gap, sz * (FieldCad.HiveBackSkinZ + r + gap));
            }
        }

        // 兩個 HIVE 都還沒建(或場地重建後被刪)就建立;需要 FieldBuilder 已建場地
        public static void EnsureBuilt()
        {
            foreach (var a in new[] { Alliance.Red, Alliance.Blue })
            {
                var h = instances[(int)a];
                // 場地重建後舊 HIVE 會隨舊 Root 刪掉(Destroy 延到幀尾,這一幀它還不是 null),一併視為不存在
                bool stale = h != null && FieldBuilder.Root != null && h.transform.parent != FieldBuilder.Root;
                if (h == null || stale) instances[(int)a] = Create(a);
            }
        }

        public static void ResetAllToMatchStart()
        {
            foreach (var h in instances) if (h != null) h.ResetToMatchStart();
        }

        static readonly Color RedSkin = new Color(0.80f, 0.20f, 0.20f);
        static readonly Color BlueSkin = new Color(0.20f, 0.35f, 0.85f);
        static readonly Color Rib = new Color(0.25f, 0.25f, 0.28f);

        static Hive Create(Alliance a)
        {
            var go = new GameObject("Hive_" + a);
            if (FieldBuilder.Root != null) go.transform.SetParent(FieldBuilder.Root, false);
            var pivot = PivotPosition(a);
            go.transform.SetPositionAndRotation(pivot, Quaternion.identity);   // 先水平建立:HingeJoint 的角度限制以建立時的姿勢為 0°

            var skin = FieldBuilder.MakeMat(a == Alliance.Red ? RedSkin : BlueSkin);
            var rib = FieldBuilder.MakeMat(Rib);
            const float t = 0.02f;   // 碰撞體厚度(往 CELL 外側加厚,內面 = CAD 量測面)
            float hx = FieldCad.HiveCellInnerHalfX, oz = FieldCad.HiveOpeningZ, fy = FieldCad.HiveFloorY, ry = FieldCad.HiveRoofY;
            var cols = new List<Collider>();
            // 地板、頂板:整條長軸
            cols.Add(Part(go.transform, "Floor", new Vector3(0f, fy - t / 2f, 0f), new Vector3(2f * (hx + t), t, 2f * oz), skin));
            cols.Add(Part(go.transform, "Roof", new Vector3(0f, ry + t / 2f, 0f), new Vector3(2f * (hx + t), t, 2f * oz), skin));
            // 兩側壁
            for (int s = -1; s <= 1; s += 2)
                cols.Add(Part(go.transform, "Side", new Vector3(s * (hx + t / 2f), (fy + ry) / 2f, 0f), new Vector3(t, ry - fy, 2f * oz), rib));
            // 兩片後壁(CELL 0 / CELL 1 各一),兩片之間是樞軸機構
            for (int s = -1; s <= 1; s += 2)
                cols.Add(Part(go.transform, "BackSkin", new Vector3(0f, (fy + ry) / 2f, s * (FieldCad.HiveBackSkinZ - t / 2f)), new Vector3(2f * hx, ry - fy, t), skin));

            // HIVE 本體不和支架碰撞:實物的支架穿過樞軸處的空隙,停止位由角度限制(阻尼器頂到支架)代表
            if (FieldBuilder.Root != null)
            {
                var frame = FieldBuilder.Root.Find("HiveFrame");
                if (frame != null)
                    foreach (var fc in frame.GetComponentsInChildren<Collider>())
                        foreach (var c in cols) Physics.IgnoreCollision(c, fc, true);
            }

            var rb = go.AddComponent<Rigidbody>();
            float m = PhysicsConfig.Current.HiveMass;
            rb.mass = m;
            rb.useGravity = true;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;                       // 阻尼全部由 HiveDamping 給
            rb.centerOfMass = Vector3.zero;               // 質心放在樞軸:本體自重不產生扭矩,雙穩態只由過中心扭矩決定
            float L = 2f * oz, H = ry - fy + 2f * t, W = 2f * (hx + t);
            rb.inertiaTensor = new Vector3(m * (L * L + H * H) / 12f, m * (L * L + W * W) / 12f, m * (W * W + H * H) / 12f);
            rb.inertiaTensorRotation = Quaternion.identity;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.maxAngularVelocity = 50f;

            var j = go.AddComponent<HingeJoint>();
            j.autoConfigureConnectedAnchor = false;
            j.anchor = Vector3.zero;
            j.axis = Vector3.right;
            j.connectedAnchor = pivot;                    // 連到世界
            j.useLimits = true;
            j.limits = new JointLimits { min = -FieldCad.HiveStopAngleDeg, max = FieldCad.HiveStopAngleDeg, bounciness = 0f, bounceMinVelocity = 0.2f, contactDistance = 0f };
            j.enablePreprocessing = false;

            var h = go.AddComponent<Hive>();
            h.Alliance = a;
            h.Body = rb;
            h.Joint = j;
            h.ResetToMatchStart();
            return h;
        }

        static Collider Part(Transform parent, string name, Vector3 center, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.GetComponent<Collider>();
        }

        // 回到開場姿勢、速度歸零、TIP 計數歸零
        public void ResetToMatchStart()
        {
            var rot = RotationFor(MatchStartAngle(Alliance));
            var pos = PivotPosition(Alliance);
            transform.SetPositionAndRotation(pos, rot);
            if (Body != null)
            {
                Body.position = pos;
                Body.rotation = rot;
                Body.linearVelocity = Vector3.zero;
                Body.angularVelocity = Vector3.zero;
            }
            Detector = new HiveTipDetector(FieldCad.HiveStopAngleDeg);
            AngleDeg = MeasureAngle();
            Detector.Update(AngleDeg);   // 第一個樣本在停止位:設定 UpCell,不算 TIP
        }

        float MeasureAngle()
        {
            var fwd = (Body != null ? Body.rotation : transform.rotation) * Vector3.forward;
            return Mathf.Atan2(fwd.y, fwd.z) * Mathf.Rad2Deg;
        }

        void FixedUpdate()
        {
            if (Body == null) return;
            AngleDeg = MeasureAngle();
            Detector?.Update(AngleDeg);

            var cfg = PhysicsConfig.Current;
            var axis = transform.right;                                     // 鉸鏈軸(世界)
            float omega = -Vector3.Dot(Body.angularVelocity, axis);         // 本專案角度的角速度(rad/s,+ = +Z 端往上)
            float tau = cfg.HiveOverCenterTorque * (AngleDeg >= 0f ? 1f : -1f) - cfg.HiveDamping * omega;
            Body.AddTorque(-axis * tau, ForceMode.Force);                   // 換回 Unity 的旋轉方向
        }

        // CELL 內部(本地座標):|x| ≤ 內寬/2、後壁 ≤ |z| ≤ 開口、地板 ≤ y ≤ 頂板
        public bool InCell(int cell, Vector3 world)
        {
            var p = transform.InverseTransformPoint(world);
            float z = p.z * CellSign(cell);
            return Mathf.Abs(p.x) <= FieldCad.HiveCellInnerHalfX && z >= FieldCad.HiveBackSkinZ && z <= FieldCad.HiveOpeningZ
                && p.y >= FieldCad.HiveFloorY && p.y <= FieldCad.HiveRoofY;
        }

        public IEnumerable<GamePiece> PiecesInCell(int cell)
        {
            foreach (var p in GamePieceManager.All)
                if (p != null && p.Body != null && InCell(cell, p.Body.position)) yield return p;
        }

        public IEnumerable<GamePiece> PiecesInUpCell() => PiecesInCell(UpCell);
    }
}

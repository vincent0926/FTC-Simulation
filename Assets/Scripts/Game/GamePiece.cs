using UnityEngine;

namespace FtcSim
{
    // POLLEN / NECTAR 剛體球(自 FRC 版 Fuel.cs 改寫)。尺寸、質量、摩擦、彈性、滾動阻力全部讀 PhysicsConfig。
    // 由 GamePieceManager.Spawn 建立。
    public class GamePiece : MonoBehaviour
    {
        public GamePieceKind Kind;
        public Rigidbody Body;

        float radius;
        float rollingResistance;

        // 上一個物理步的支撐接觸(法向量朝上的接觸)平均法向量;沒有接觸 = zero
        Vector3 supportNormal;
        Vector3 supportAccum;
        Vector3 supportVelAccum;     // 支撐物在接觸點的速度(靜態碰撞體 = 0;HIVE、機器人會動)
        Vector3 supportAngVelAccum;
        int supportCount;

        internal void Init(GamePieceKind kind, Rigidbody body, PieceParams p)
        {
            Kind = kind;
            Body = body;
            radius = p.Diameter / 2f;
            rollingResistance = p.RollingResistance;
        }

        // 滾動阻力(FRC 版做法:每個物理步直接修正被支撐球的速度,因為 PhysX 的球沒有滾動阻力)。
        // 這裡改成物理的庫侖式滾動阻力:沿支撐面的減速度 = RollingResistance · g,減到 0 為止(不會反向)。
        // 角速度按同比例縮小,保持「滾而不滑」,否則摩擦會把角動量又轉回線速度。
        // 速度都相對於支撐物(在會動的 HIVE 裡,球停住 = 跟著 HIVE 動,不是在世界座標停住)。
        void FixedUpdate()
        {
            // 取上一步碰撞回呼累積的支撐接觸
            int n = supportCount;
            supportNormal = n > 0 ? (supportAccum / n).normalized : Vector3.zero;
            Vector3 supportVel = n > 0 ? supportVelAccum / n : Vector3.zero;
            Vector3 supportAngVel = n > 0 ? supportAngVelAccum / n : Vector3.zero;
            supportAccum = supportVelAccum = supportAngVelAccum = Vector3.zero;
            supportCount = 0;

            if (Body == null || Body.isKinematic || supportNormal == Vector3.zero || rollingResistance <= 0f) return;
            Vector3 v = Body.linearVelocity - supportVel;
            Vector3 vt = v - supportNormal * Vector3.Dot(v, supportNormal);
            float speed = vt.magnitude;
            float dv = rollingResistance * Physics.gravity.magnitude * supportNormal.y * Time.fixedDeltaTime;
            Vector3 w = Body.angularVelocity - supportAngVel;
            if (speed <= dv)
            {
                Body.linearVelocity = supportVel + (v - vt);
                Body.angularVelocity = supportAngVel;   // 相對支撐物停止滾動
            }
            else
            {
                float k = (speed - dv) / speed;
                Body.linearVelocity = supportVel + v - vt * (1f - k);
                Body.angularVelocity = supportAngVel + w * k;
            }
        }

        void OnCollisionStay(Collision c) => AccumulateSupport(c);
        void OnCollisionEnter(Collision c) => AccumulateSupport(c);

        void AccumulateSupport(Collision c)
        {
            int n = c.contactCount;
            for (int i = 0; i < n; i++)
            {
                var cp = c.GetContact(i);
                var nrm = cp.normal;   // 指向這顆球
                if (nrm.y <= 0.3f) continue;
                supportAccum += nrm;
                supportCount++;
                var other = c.rigidbody;   // 對方的剛體(靜態碰撞體為 null)
                if (other != null)
                {
                    supportVelAccum += other.GetPointVelocity(cp.point);
                    supportAngVelAccum += other.angularVelocity;
                }
            }
        }

        public float Radius => radius;
    }
}

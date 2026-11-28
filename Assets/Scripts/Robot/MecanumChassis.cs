using UnityEngine;

namespace FtcSim
{
    // 內建麥克納姆底盤的物理(任務 8)。輪子順序 FL, FR, BL, BR。
    //
    // 座標:機器人 +x 前、+y 左、逆時針為正(和 FTC / Pedro 一致)。HeadingRad = 車頭相對場地 +X、從上往下看逆時針為正。
    //   車頭方向(場地)= (cos h, 0, sin h),車左 = (-sin h, 0, cos h);transform.forward = 車頭、transform.right = 車右。
    //
    // 每個 FixedUpdate(準靜態輪胎模型,輪面速度 = 該輪接地點沿驅動方向的速度):
    //   1) 由車身速度 (vx, vy, ω) 用 MecanumKinematics.Inverse 算四輪輪面速度 → 輪子角速度
    //   2) DcMotorModel 依功率、BRAKE、角速度算扭矩 → 輪面力 F = τ / r
    //   3) 每輪 |F| ≤ TileFriction · m·g / 4(超過 = 打滑,力被限制)
    //   4) 合成機身力與力矩(MecanumKinematics 的轉置):Fx = ΣF、Fy = −F_FL + F_FR + F_BL − F_BR、
    //      τ = (lx+ly)(−F_FL + F_FR − F_BL + F_BR),施加在 Rigidbody 質心
    //   5) 滾動阻力(physics.json robotRollingResistance)讓 FLOAT 滑行會停
    //   6) 編碼器依輪子轉角累積(tick = 輪圈數 × 齒比 × 馬達 tick/rev;階段 2 給 Java 端讀)
    // 車身碰撞體無摩擦(地面摩擦全部由這個模型給),X/Z 轉動鎖住(不翻車)。
    [RequireComponent(typeof(Rigidbody))]
    public class MecanumChassis : MonoBehaviour
    {
        public float[] WheelPower = new float[4];   // FL, FR, BL, BR;[-1, 1]
        public bool Brake = true;                    // 隊上程式用 BRAKE
        public float WheelRadius = 0.052f;           // goBILDA 104 mm 麥克納姆輪
        public string MotorId = "gobilda-5203-312";
        public float GearRatio = 1f;                 // 馬達輸出軸 : 輪子
        public float Mass = 12f;
        public float HalfWheelbase = 0.168f;         // lx:輪軸到車中心(前後)
        public float HalfTrack = 0.190f;             // ly:輪子到車中心(左右)
        public float BatteryVoltage = 12.5f;

        public Vector3 Velocity;                     // 場地座標(m/s)
        public float HeadingRad;
        public float OmegaRad;                       // 逆時針為正(rad/s)
        public double[] EncoderTicks = new double[4];
        public readonly float[] WheelOmega = new float[4];   // 輪子角速度 rad/s(正 = 推車往前)
        public readonly float[] WheelForce = new float[4];   // 輪面力 N(已限制)
        public readonly bool[] WheelSlipping = new bool[4];

        public Rigidbody Body { get; private set; }
        DcMotorModel[] motors;
        MotorSpec spec;
        string builtFor;
        float builtGear;

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
            ConfigureBody();
        }

        void ConfigureBody()
        {
            Body.mass = Mass;
            Body.useGravity = true;
            Body.linearDamping = 0f;
            Body.angularDamping = 0f;
            Body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.centerOfMass = new Vector3(0f, 0.04f, 0f);
        }

        void EnsureMotors()
        {
            if (motors != null && builtFor == MotorId && builtGear == GearRatio) return;
            spec = MotorCatalog.Get(MotorId);   // 共用物件,只讀
            motors = new DcMotorModel[4];
            for (int i = 0; i < 4; i++) motors[i] = new DcMotorModel(spec, GearRatio);
            builtFor = MotorId; builtGear = GearRatio;
        }

        public static Vector3 ForwardOf(float h) => new Vector3(Mathf.Cos(h), 0f, Mathf.Sin(h));
        public static Vector3 LeftOf(float h) => new Vector3(-Mathf.Sin(h), 0f, Mathf.Cos(h));
        public static Quaternion RotationFor(float headingRad) => Quaternion.Euler(0f, 90f - headingRad * Mathf.Rad2Deg, 0f);

        public void SetPose(Vector2 xz, float headingRad)
        {
            if (Body == null) Body = GetComponent<Rigidbody>();
            var pos = new Vector3(xz.x, 0.001f, xz.y);
            var rot = RotationFor(headingRad);
            transform.SetPositionAndRotation(pos, rot);
            Body.position = pos;
            Body.rotation = rot;
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Body.WakeUp();
            Velocity = Vector3.zero; OmegaRad = 0f; HeadingRad = headingRad;
            for (int i = 0; i < 4; i++) { WheelOmega[i] = 0f; WheelForce[i] = 0f; }
        }

        void UpdateState()
        {
            var f = Body.rotation * Vector3.forward;
            HeadingRad = Mathf.Atan2(f.z, f.x);
            Velocity = Body.linearVelocity;
            OmegaRad = -Body.angularVelocity.y;   // Unity 繞 +Y 正轉 = 從上往下看順時針
        }

        void FixedUpdate()
        {
            EnsureMotors();
            if (Body.mass != Mass) Body.mass = Mass;
            UpdateState();
            float dt = Time.fixedDeltaTime;
            float h = HeadingRad;
            Vector3 fwd = ForwardOf(h), left = LeftOf(h);
            float vx = Vector3.Dot(Velocity, fwd), vy = Vector3.Dot(Velocity, left);
            float k = HalfWheelbase + HalfTrack;

            var rim = MecanumKinematics.Inverse(vx, vy, OmegaRad, HalfWheelbase, HalfTrack);
            float[] rims = { rim.fl, rim.fr, rim.bl, rim.br };
            float g = Physics.gravity.magnitude;
            float cap = PhysicsConfig.Current.TileFriction * Mass * g / 4f;

            for (int i = 0; i < 4; i++)
            {
                var m = motors[i];
                m.Power = WheelPower != null && i < WheelPower.Length ? WheelPower[i] : 0f;
                m.Brake = Brake;
                m.Voltage = BatteryVoltage;
                float w = rims[i] / WheelRadius;
                float force = m.Torque(w) / WheelRadius;
                WheelSlipping[i] = Mathf.Abs(force) > cap;
                WheelForce[i] = Mathf.Clamp(force, -cap, cap);
                WheelOmega[i] = w;
                EncoderTicks[i] += w * dt / (2.0 * Mathf.PI) * GearRatio * spec.TicksPerRev;
            }

            float fx = WheelForce[0] + WheelForce[1] + WheelForce[2] + WheelForce[3];
            float fy = -WheelForce[0] + WheelForce[1] + WheelForce[2] - WheelForce[3];
            float tz = k * (-WheelForce[0] + WheelForce[1] - WheelForce[2] + WheelForce[3]);

            Vector3 force3 = fwd * fx + left * fy;
            // 滾動阻力:庫侖式,這一步最多把水平速度減到 0(不會反向)
            Vector3 vh = new Vector3(Velocity.x, 0f, Velocity.z);
            float rr = PhysicsConfig.Current.RobotRollingResistance * Mass * g;
            float vmag = vh.magnitude;
            if (vmag > 1e-4f) force3 -= vh / vmag * Mathf.Min(rr, Mass * vmag / dt);
            // 轉動也一樣:四輪各 rr/4,力臂約 lx+ly
            float iz = Body.inertiaTensor.y;
            if (Mathf.Abs(OmegaRad) > 1e-4f) tz -= Mathf.Sign(OmegaRad) * Mathf.Min(rr * k, iz * Mathf.Abs(OmegaRad) / dt);

            Body.AddForce(force3, ForceMode.Force);
            Body.AddTorque(new Vector3(0f, -tz, 0f), ForceMode.Force);
        }
    }
}

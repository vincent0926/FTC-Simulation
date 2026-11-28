using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FtcSim
{
    // 情境 -drivetest:內建麥克納姆車(任務 8)。全部經由 InputRouter.SetFake 模擬 gamepad1,走和真實手把一樣的路徑
    // (TestModeSession 讀 gamepad1 → MecanumKinematics.DrivePowers → MecanumChassis)。
    //  1) 全速向前 2 s:最高速度在 0.052·312·2π/60 = 1.70 m/s 的 80%–105%,航向漂移 < 3°
    //  2) 全速向左平移 2 s:側向速度 > 0、前進分量 < 10%
    //  3) 原地旋轉(右搖桿往左 = 逆時針):ω > 0 且位移 < 0.1 m
    //  4) 放開搖桿(BRAKE):0.5 s 內速度 < 0.1 m/s
    //  5) 全速撞牆 3 s(正面、斜 30°):機器人留在場內、無穿牆
    //  6) 推球:開進一堆 POLLEN 不被卡住(3 s 內前進 > 0.5 m)
    // 場地內一條直線最長約 3.13 m(牆內 3.586 m − 車長 0.457 m),全速 2 s 約要 3.3 m:
    // 1) 2) 的量測窗在車頭離牆 3 cm 前結束(結果檔記錄 windowEnd),避免撞牆污染最高速度與漂移。
    public class DriveTest : MonoBehaviour
    {
        const string Name = "drivetest";
        const float ExpectedTopSpeed = 0.052f * 312f * 2f * Mathf.PI / 60f;   // 1.699 m/s
        const float Half = 0.2286f;                                            // 18 in / 2

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => SimBootstrap.RegisterScenario("-" + Name, () =>
        {
            SimBootstrap.ScenarioTimeoutSeconds = 120f;
            InputRouter.ClearFakes();
            TestModeSession.PiecesEnabled = false;   // 只測車;推球那段自己生球
            TestModeSession.Begin();
            new GameObject("DriveTest").AddComponent<DriveTest>();
        });

        static RawPad Pad(float lx, float ly, float rx) => new RawPad { Connected = true, LeftStick = new Vector2(lx, ly), RightStick = new Vector2(rx, 0f) };
        static readonly RawPad Idle = Pad(0f, 0f, 0f);

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
        }

        static float Horizontal(Vector3 v) => new Vector2(v.x, v.z).magnitude;
        static Vector3 Fwd(float h) => new Vector3(Mathf.Cos(h), 0f, Mathf.Sin(h));
        static Vector3 Left(float h) => new Vector3(-Mathf.Sin(h), 0f, Mathf.Cos(h));
        static float WrapDeg(float d) { d %= 360f; if (d > 180f) d -= 360f; if (d < -180f) d += 360f; return d; }

        MecanumChassis car;

        IEnumerator Place(float x, float z, float headingDeg)
        {
            InputRouter.SetFake(1, Idle);
            car.SetPose(new Vector2(x, z), headingDeg * Mathf.Deg2Rad);
            yield return Wait(0.3f);
        }

        // 機器人四角都在牆內面以內(容許 1 cm 數值穿透)且沒有被擠到地墊上方
        static bool Inside(MecanumChassis c, out string why)
        {
            var t = c.transform;
            float lim = FieldCad.WallInner + 0.01f;
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -1f, 1f })
                {
                    var p = t.TransformPoint(new Vector3(sx * Half, 0f, sz * Half));
                    if (Mathf.Abs(p.x) > lim || Mathf.Abs(p.z) > lim) { why = $"corner at ({p.x:0.000},{p.z:0.000})"; return false; }
                }
            if (t.position.y > 0.05f || t.position.y < -0.05f) { why = $"robot y={t.position.y:0.000}"; return false; }
            why = null;
            return true;
        }

        IEnumerator Start()
        {
            var data = new Dictionary<string, object>();
            var fails = new List<string>();
            data["expectedTopSpeed"] = ExpectedTopSpeed;
            data["physicsWarnings"] = SimBootstrap.PhysicsWarnings;

            car = TestModeSession.Robot;
            if (car == null || TestModeSession.Router == null)
            {
                InputRouter.ClearFakes();
                ScenarioResult.Fail(Name, "TestModeSession.Begin() did not create a robot / input router", data);
                yield break;
            }
            TestModeSession.Router.Gamepad1Source = GamepadSource.Pad1;   // 不受使用者存的設定影響
            TestModeSession.Router.Gamepad2Source = GamepadSource.SameAsGamepad1;
            data["mass"] = car.Mass; data["wheelRadius"] = car.WheelRadius; data["motor"] = car.MotorId; data["gearRatio"] = car.GearRatio;
            data["tileFriction"] = PhysicsConfig.Current.TileFriction;
            yield return Wait(0.5f);

            // ---------- 1) 全速向前 ----------
            {
                yield return Place(-1.55f, 1.1f, 0f);
                float h0 = car.HeadingRad, maxV = 0f, drift = 0f, t = 0f;
                InputRouter.SetFake(1, Pad(0f, 1f, 0f));
                for (; t < 2f; t += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    if (car.transform.position.x + Half > FieldCad.WallInner - 0.03f) break;
                    maxV = Mathf.Max(maxV, Horizontal(car.Velocity));
                    drift = Mathf.Max(drift, Mathf.Abs(WrapDeg((car.HeadingRad - h0) * Mathf.Rad2Deg)));
                }
                InputRouter.SetFake(1, Idle);
                float ratio = maxV / ExpectedTopSpeed;
                data["forward_maxSpeed"] = maxV; data["forward_ratio"] = ratio; data["forward_driftDeg"] = drift; data["forward_windowEnd"] = t;
                data["forward_wheelPower"] = (float[])car.WheelPower.Clone();
                if (ratio < 0.80f || ratio > 1.05f) fails.Add($"forward top speed {maxV:0.000} m/s = {ratio * 100f:0.0}% of {ExpectedTopSpeed:0.000} (want 80–105%)");
                if (drift >= 3f) fails.Add($"forward heading drift {drift:0.00}° >= 3°");
                if (t < 1.5f) fails.Add($"forward window only {t:0.00} s");
            }

            // ---------- 2) 全速向左平移 ----------
            {
                yield return Place(-1.1f, -1.55f, 0f);   // 朝 +X,左 = +Z
                float h = car.HeadingRad, maxLat = 0f, t = 0f;
                var p0 = car.transform.position;
                InputRouter.SetFake(1, Pad(-1f, 0f, 0f));
                for (; t < 2f; t += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    if (car.transform.position.z + Half > FieldCad.WallInner - 0.03f) break;
                    maxLat = Mathf.Max(maxLat, Vector3.Dot(car.Velocity, Left(h)));
                }
                InputRouter.SetFake(1, Idle);
                var d = car.transform.position - p0;
                float lat = Vector3.Dot(d, Left(h)), fwd = Vector3.Dot(d, Fwd(h));
                data["strafe_lateral"] = lat; data["strafe_forward"] = fwd; data["strafe_maxLateralSpeed"] = maxLat; data["strafe_windowEnd"] = t;
                data["strafe_headingChangeDeg"] = WrapDeg((car.HeadingRad - h) * Mathf.Rad2Deg);
                if (lat <= 0f || maxLat <= 0f) fails.Add($"strafe left: lateral displacement {lat:0.000} m / speed {maxLat:0.000} not > 0");
                else if (Mathf.Abs(fwd) >= 0.1f * lat) fails.Add($"strafe left: forward component {fwd:0.000} m >= 10% of lateral {lat:0.000} m");
            }

            // ---------- 3) 原地旋轉 ----------
            {
                yield return Place(-1.1f, 1.0f, 0f);
                var p0 = car.transform.position;
                float prev = car.HeadingRad, total = 0f, maxDisp = 0f, t = 0f;
                InputRouter.SetFake(1, Pad(0f, 0f, -1f));   // 右搖桿往左 → turn = -1 → 逆時針
                for (; t < 2f; t += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    total += WrapDeg((car.HeadingRad - prev) * Mathf.Rad2Deg); prev = car.HeadingRad;
                    maxDisp = Mathf.Max(maxDisp, Horizontal(car.transform.position - p0));
                }
                InputRouter.SetFake(1, Idle);
                float omega = total * Mathf.Deg2Rad / t;
                data["rotate_meanOmega"] = omega; data["rotate_totalDeg"] = total; data["rotate_maxDisplacement"] = maxDisp;
                if (omega <= 0f) fails.Add($"rotate: mean omega {omega:0.000} rad/s not > 0 (CCW)");
                if (maxDisp >= 0.1f) fails.Add($"rotate: displacement {maxDisp:0.000} m >= 0.1 m");
            }

            // ---------- 4) 放開搖桿(BRAKE) ----------
            {
                yield return Place(-1.55f, 1.1f, 0f);
                InputRouter.SetFake(1, Pad(0f, 1f, 0f));
                yield return Wait(1.0f);
                float v0 = Horizontal(car.Velocity), t = 0f;
                InputRouter.SetFake(1, Idle);
                for (; t < 2f && Horizontal(car.Velocity) >= 0.1f; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
                data["brake_speedAtRelease"] = v0; data["brake_timeToBelow0.1"] = t; data["brake_flag"] = car.Brake;
                if (v0 < 1.0f) fails.Add($"brake: only reached {v0:0.000} m/s before release");
                if (t > 0.5f) fails.Add($"brake: took {t:0.000} s to drop below 0.1 m/s (want ≤ 0.5 s)");
            }

            // ---------- 5) 全速撞牆 3 s ----------
            foreach (var run in new[] { (x: 0.9f, z: 1.1f, deg: 0f, tag: "wallStraight"), (x: 0.8f, z: -1.2f, deg: 30f, tag: "wallAngled") })
            {
                yield return Place(run.x, run.z, run.deg);
                InputRouter.SetFake(1, Pad(0f, 1f, 0f));
                string why = null; float maxX = -9f;
                for (float t = 0; t < 3f; t += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    maxX = Mathf.Max(maxX, car.transform.position.x);
                    if (why == null && !Inside(car, out why)) why = $"t={t:0.00}: {why}";
                }
                InputRouter.SetFake(1, Idle);
                data[run.tag + "_maxCenterX"] = maxX;
                data[run.tag + "_final"] = $"({car.transform.position.x:0.000},{car.transform.position.y:0.000},{car.transform.position.z:0.000}) heading={car.HeadingRad * Mathf.Rad2Deg:0.0}°";
                if (why != null) fails.Add($"{run.tag}: robot left the field ({why})");
            }

            // ---------- 6) 推一堆 POLLEN ----------
            {
                yield return Place(-1.5f, 1.1f, 0f);
                float r = PhysicsConfig.Current.Piece(GamePieceKind.Pollen).Diameter / 2f;
                int spawned = 0;
                for (int i = 0; i < 4; i++)
                    for (int j = 0; j < 4; j++)
                    {
                        var pos = new Vector3(-1.5f + Half + 0.03f + r + i * (2f * r + 0.003f), r + 0.002f, 1.1f + (j - 1.5f) * (2f * r + 0.003f));
                        if (GamePieceManager.Spawn(GamePieceKind.Pollen, pos, Vector3.zero) != null) spawned++;
                    }
                yield return Wait(0.5f);
                float x0 = car.transform.position.x, adv = 0f;
                InputRouter.SetFake(1, Pad(0f, 1f, 0f));
                for (float t = 0; t < 3f; t += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    adv = Mathf.Max(adv, car.transform.position.x - x0);
                }
                InputRouter.SetFake(1, Idle);
                yield return Wait(1f);
                int outside = 0;
                foreach (var p in GamePieceManager.All) if (p != null && p.Body != null && !FieldZones.InsideField(p.Body.position)) outside++;
                data["push_spawned"] = spawned; data["push_advance"] = adv; data["push_outside"] = outside;
                if (spawned != 16) fails.Add($"push: spawned {spawned} POLLEN != 16");
                if (adv <= 0.5f) fails.Add($"push: advanced only {adv:0.000} m in 3 s (want > 0.5 m)");
                if (outside > 0) fails.Add($"push: {outside} POLLEN left the field");
            }

            InputRouter.ClearFakes();
            if (fails.Count == 0) ScenarioResult.Pass(Name, data);
            else ScenarioResult.Fail(Name, string.Join("; ", fails), data);
        }
    }
}

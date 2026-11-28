using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FtcSim
{
    // 情境 -fieldtest:場地碰撞體與區域判定(任務 4)。
    // 球用單純的球體剛體(尺寸/質量取自 PhysicsConfig),不依賴之後的 GamePiece。
    public class FieldTest : MonoBehaviour
    {
        const string Name = "fieldtest";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => SimBootstrap.RegisterScenario("-" + Name, () =>
        {
            FieldBuilder.Build();
            new GameObject("FieldTest").AddComponent<FieldTest>();
        });

        static Rigidbody SpawnBall(GamePieceKind kind, Vector3 pos, Vector3 vel)
        {
            var p = PhysicsConfig.Current.Piece(kind);
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "TestBall_" + kind;
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * p.Diameter;
            var col = go.GetComponent<SphereCollider>();
            col.sharedMaterial = new PhysicsMaterial("ball")
            {
                bounciness = p.Bounciness, staticFriction = p.StaticFriction, dynamicFriction = p.DynamicFriction,
                bounceCombine = PhysicsMaterialCombine.Maximum, frictionCombine = PhysicsMaterialCombine.Average,
            };
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = p.Mass;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.linearVelocity = vel;
            return rb;
        }

        IEnumerator Start()
        {
            var data = new Dictionary<string, object>();
            var fails = new List<string>();

            // 1) 8 個方向各一顆 POLLEN 以 6 m/s 撞牆,3 s 後全部仍在場內
            var wallBalls = new List<Rigidbody>();
            float r = PhysicsConfig.Current.Piece(GamePieceKind.Pollen).Diameter / 2f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                wallBalls.Add(SpawnBall(GamePieceKind.Pollen, dir * 1.0f + Vector3.up * (r + 0.01f), dir * 6f));
            }
            for (float t = 0; t < 3f; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
            var wallResult = new List<string>();
            for (int i = 0; i < 8; i++)
            {
                var p = wallBalls[i].position;
                bool inside = FieldZones.InsideField(p);
                wallResult.Add($"dir{i * 45} pos=({p.x:0.000},{p.y:0.000},{p.z:0.000}) inside={inside}");
                if (!inside) fails.Add($"wall ball dir {i * 45} left field at {p}");
                Destroy(wallBalls[i].gameObject);
            }
            data["wall"] = wallResult;

            // 2) 每個 FLOWER 上開口正上方放 POLLEN / NECTAR,1 s 內進入計分範圍
            var flowers = FieldBuilder.Flowers;
            data["flowerCount"] = flowers == null ? 0 : flowers.Length;
            if (flowers == null || flowers.Length != 4) fails.Add("FieldBuilder.Flowers must have 4 entries");
            else
                foreach (var kind in new[] { GamePieceKind.Pollen, GamePieceKind.NectarRed })
                {
                    var balls = new Rigidbody[4];
                    var hit = new float[4];
                    for (int f = 0; f < 4; f++)
                    {
                        hit[f] = -1f;
                        float pr = PhysicsConfig.Current.Piece(kind).Diameter / 2f;
                        balls[f] = SpawnBall(kind, flowers[f].position + Vector3.up * (pr + 0.02f), Vector3.zero);
                    }
                    for (float t = 0; t < 1f; t += Time.fixedDeltaTime)
                    {
                        yield return new WaitForFixedUpdate();
                        for (int f = 0; f < 4; f++)
                            if (hit[f] < 0f && FieldZones.InFlowerScoringVolume(f, balls[f].position)) hit[f] = t;
                    }
                    var res = new List<string>();
                    for (int f = 0; f < 4; f++)
                    {
                        var p = balls[f].position;
                        res.Add($"flower{f} enteredAt={hit[f]:0.000}s final=({p.x:0.000},{p.y:0.000},{p.z:0.000})");
                        if (hit[f] < 0f) fails.Add($"{kind} never entered flower {f} scoring volume (final {p})");
                        Destroy(balls[f].gameObject);
                    }
                    data["flower_" + kind] = res;
                }

            // 3) 區域判定
            var redLz = FieldZones.LoadingZoneCenter(Alliance.Red);
            var redGarden = FieldZones.GardenCenter(Alliance.Red);
            var zone = new Dictionary<string, bool>
            {
                ["InLoadingZone(Red, redLZ)"] = FieldZones.InLoadingZone(Alliance.Red, redLz),
                ["InLoadingZone(Blue, redLZ)"] = FieldZones.InLoadingZone(Alliance.Blue, redLz),
                ["InGarden(Red, redGarden)"] = FieldZones.InGarden(Alliance.Red, redGarden),
                ["InGarden(Blue, redGarden)"] = FieldZones.InGarden(Alliance.Blue, redGarden),
                ["InsideField(origin+0.1)"] = FieldZones.InsideField(new Vector3(0f, 0.1f, 0f)),
                ["InsideField(outside wall)"] = FieldZones.InsideField(new Vector3(FieldSpec.FieldSize, 0.1f, 0f)),
            };
            data["zones"] = zone;
            data["redLoadingZoneCenter"] = $"({redLz.x:0.000},{redLz.z:0.000})";
            data["redGardenCenter"] = $"({redGarden.x:0.000},{redGarden.z:0.000})";
            if (!zone["InLoadingZone(Red, redLZ)"]) fails.Add("InLoadingZone(Red, red LZ center) should be true");
            if (zone["InLoadingZone(Blue, redLZ)"]) fails.Add("InLoadingZone(Blue, red LZ center) should be false");
            if (!zone["InGarden(Red, redGarden)"]) fails.Add("InGarden(Red, red garden center) should be true");
            if (zone["InGarden(Blue, redGarden)"]) fails.Add("InGarden(Blue, red garden center) should be false");
            if (!zone["InsideField(origin+0.1)"] || zone["InsideField(outside wall)"]) fails.Add("InsideField basic check failed");

            // 4) HIVE 樞軸
            var pivots = new List<string>();
            foreach (var a in new[] { Alliance.Red, Alliance.Blue })
            {
                var pv = FieldBuilder.HivePivot(a);
                if (pv == null) { fails.Add("HivePivot(" + a + ") is null"); continue; }
                pivots.Add($"{a} pos=({pv.position.x:0.000},{pv.position.y:0.000},{pv.position.z:0.000}) axis={pv.right}");
                if (Mathf.Abs(pv.position.y - FieldSpec.HivePivotHeight) > FieldSpec.In(1)) fails.Add($"HivePivot({a}) height {pv.position.y:0.000} != manual {FieldSpec.HivePivotHeight:0.000}");
            }
            data["hivePivots"] = pivots;

            // 5) 官方外觀模型(-boxfield 時略過):載入並檢查和碰撞體對齊(FLOWER 管、HIVE 樞軸墊片的外框中心)
            if (Args.Has("-boxfield")) data["model"] = "skipped (-boxfield)";
            else
            {
                SimBootstrap.ScenarioTimeoutSeconds = 180f;   // 32 MB glb 載入較久
                float t0 = Time.realtimeSinceStartup;
                var task = FieldModel.LoadAsync();
                while (!task.IsCompleted) yield return null;
                data["modelLoadSeconds"] = Time.realtimeSinceStartup - t0;
                data["model"] = FieldModel.LastLog;
                if (task.IsFaulted || !task.Result) fails.Add("field model failed to load: " + FieldModel.LastLog + (task.Exception != null ? " " + task.Exception.GetBaseException().Message : ""));
                else
                {
                    var align = new List<string>();
                    for (int f = 0; f < 4; f++)
                    {
                        var b = FieldModel.BoundsOf($"Flower Assembly <{f + 1}> / am-5862");
                        var axis = FieldCad.FlowerAxis[f];
                        if (!b.HasValue) { fails.Add($"model has no Flower <{f + 1}> pipe"); continue; }
                        float err = new Vector2(b.Value.center.x - axis.x, b.Value.center.z - axis.z).magnitude;
                        align.Add($"flower{f} modelPipe=({b.Value.center.x:0.0000},{b.Value.center.z:0.0000}) err={err * 1000f:0.0}mm");
                        if (err > 0.01f) fails.Add($"model flower {f} misaligned by {err:0.000} m");
                    }
                    foreach (var a in new[] { Alliance.Red, Alliance.Blue })
                    {
                        var b = FieldModel.BoundsOf($"{a} Hive <1> / am-1696");
                        var pv = FieldBuilder.HivePivot(a);
                        if (!b.HasValue || pv == null) { fails.Add($"model has no {a} hive pivot spacer"); continue; }
                        float err = (b.Value.center - pv.position).magnitude;
                        align.Add($"{a} hive modelPivot=({b.Value.center.x:0.0000},{b.Value.center.y:0.0000},{b.Value.center.z:0.0000}) err={err * 1000f:0.0}mm");
                        if (err > 0.01f) fails.Add($"model {a} hive pivot misaligned by {err:0.000} m");
                    }
                    data["modelAlignment"] = align;
                }
            }

            if (fails.Count == 0) ScenarioResult.Pass(Name, data);
            else ScenarioResult.Fail(Name, string.Join("; ", fails), data);
        }
    }
}

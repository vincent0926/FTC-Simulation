using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FtcSim
{
    // 情境 -balltest:開場擺放(任務 5)。ResetToMatchStart(true) 後 5 s 檢查數量、在場內、靜止;
    // 再以 3 m/s 把 20 顆 POLLEN 射向牆角與 FLOWER,10 s 後全部在場內且靜止。
    public class BallTest : MonoBehaviour
    {
        const string Name = "balltest";
        const float StillSpeed = 0.05f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => SimBootstrap.RegisterScenario("-" + Name, () =>
        {
            SimBootstrap.ScenarioTimeoutSeconds = 120f;
            FieldBuilder.Build();
            new GameObject("BallTest").AddComponent<BallTest>();
        });

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
        }

        static string V(Vector3 p) => $"({p.x:0.000},{p.y:0.000},{p.z:0.000})";

        // 回傳不在場內 / 速度超過門檻的球
        static void Check(string phase, Dictionary<string, object> data, List<string> fails)
        {
            var outside = new List<string>();
            var moving = new List<string>();
            float maxSpeed = 0f;
            foreach (var p in GamePieceManager.All)
            {
                if (p == null || p.Body == null) { outside.Add("destroyed piece in All"); continue; }
                var pos = p.Body.position;
                float s = p.Body.linearVelocity.magnitude;
                maxSpeed = Mathf.Max(maxSpeed, s);
                if (!FieldZones.InsideField(pos)) outside.Add($"{p.Kind} at {V(pos)}");
                if (s > StillSpeed) moving.Add($"{p.Kind} at {V(pos)} v={s:0.000}");
            }
            data[phase + "_maxSpeed"] = maxSpeed;
            data[phase + "_outside"] = outside;
            data[phase + "_moving"] = moving;
            if (outside.Count > 0) fails.Add($"{phase}: {outside.Count} pieces outside field");
            if (moving.Count > 0) fails.Add($"{phase}: {moving.Count} pieces faster than {StillSpeed} m/s (max {maxSpeed:0.000})");
        }

        IEnumerator Start()
        {
            var data = new Dictionary<string, object>();
            var fails = new List<string>();

            // ---------- 1) 開場擺放 ----------
            GamePieceManager.ResetToMatchStart(true);
            yield return Wait(5f);

            int pollen = GamePieceManager.All.Count(p => p != null && p.Kind == GamePieceKind.Pollen);
            int nectarRed = GamePieceManager.All.Count(p => p != null && p.Kind == GamePieceKind.NectarRed);
            int nectarBlue = GamePieceManager.All.Count(p => p != null && p.Kind == GamePieceKind.NectarBlue);
            data["pollen"] = pollen;
            data["nectarRed"] = nectarRed;
            data["nectarBlue"] = nectarBlue;
            if (pollen != 28) fails.Add($"POLLEN count {pollen} != 28");
            if (nectarRed + nectarBlue != 6) fails.Add($"NECTAR count {nectarRed + nectarBlue} != 6");
            Check("staged", data, fails);

            // 擺放位置:每個 FLOWER 4 顆、每個 GARDEN 4 顆、每個朝上 CELL 3 顆同色 NECTAR
            var flowerCounts = new int[FieldCad.FlowerAxis.Length];
            foreach (var p in GamePieceManager.All)
                for (int f = 0; f < flowerCounts.Length; f++)
                {
                    var a = FieldCad.FlowerAxis[f];
                    var q = p.Body.position;
                    if (p.Kind == GamePieceKind.Pollen && new Vector2(q.x - a.x, q.z - a.z).magnitude < FieldCad.PipeInnerR && q.y < FieldCad.LayerCYMax)
                        flowerCounts[f]++;
                }
            data["flowerPollen"] = flowerCounts;
            for (int f = 0; f < flowerCounts.Length; f++) if (flowerCounts[f] != 4) fails.Add($"flower {f} holds {flowerCounts[f]} POLLEN != 4");
            foreach (var a in new[] { Alliance.Red, Alliance.Blue })
            {
                int g = GamePieceManager.All.Count(p => p.Kind == GamePieceKind.Pollen && FieldZones.InGarden(a, p.Body.position));
                data["garden" + a] = g;
                if (g != 4) fails.Add($"{a} garden holds {g} POLLEN != 4");
                var hive = Hive.Get(a);
                if (hive == null) { fails.Add($"Hive.Get({a}) is null"); continue; }
                var kind = a == Alliance.Red ? GamePieceKind.NectarRed : GamePieceKind.NectarBlue;
                var inCell = hive.PiecesInUpCell().ToList();
                data["hive" + a] = $"angle={hive.AngleDeg:0.00} upCell={hive.UpCell} tips={hive.Detector?.TipCount} inUpCell={inCell.Count}";
                if (inCell.Count != 3 || inCell.Any(p => p.Kind != kind)) fails.Add($"{a} up cell holds {inCell.Count} pieces, expected 3 {kind}");
            }

            // ---------- 2) 20 顆 POLLEN 以 3 m/s 射向牆角與 FLOWER ----------
            float w = FieldCad.WallInner;
            var targets = new List<Vector3>
            {
                new Vector3(-w, 0f, -w), new Vector3(w, 0f, -w), new Vector3(-w, 0f, w), new Vector3(w, 0f, w),
            };
            foreach (var a in FieldCad.FlowerAxis) targets.Add(a);
            float r = PhysicsConfig.Current.Piece(GamePieceKind.Pollen).Diameter / 2f;
            var shots = new List<string>();
            int shot = 0;
            for (int i = 0; shot < 20; i++)
            {
                var target = targets[i % targets.Count];
                int round = i / targets.Count;                       // 同一目標的第幾顆:左右錯開
                var flat = new Vector3(target.x, 0f, target.z);
                var dir = (-flat).normalized;                         // 目標 → 場地中心
                var side = Vector3.Cross(Vector3.up, dir);
                var start = flat + dir * 0.9f + side * ((round - 1) * 0.12f) + Vector3.up * (r + 0.003f);
                var vel = (new Vector3(target.x, r, target.z) - start);
                vel.y = 0f;
                vel = vel.normalized * 3f;
                var piece = GamePieceManager.Spawn(GamePieceKind.Pollen, start, vel);
                if (piece == null) { fails.Add("Spawn returned null"); break; }
                shots.Add($"from {V(start)} v={V(vel)}");
                shot++;
            }
            data["shots"] = shots;
            yield return Wait(10f);
            data["countAfterShots"] = GamePieceManager.All.Count;
            if (GamePieceManager.All.Count != 34 + 20) fails.Add($"piece count after shots {GamePieceManager.All.Count} != 54");
            Check("afterShots", data, fails);

            if (fails.Count == 0) ScenarioResult.Pass(Name, data);
            else ScenarioResult.Fail(Name, string.Join("; ", fails), data);
        }
    }
}

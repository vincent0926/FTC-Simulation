using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FtcSim
{
    // 情境 -hivetest:HIVE 雙穩態(任務 5)。
    // 開場 10 s 兩個 HIVE 都不自己翻;之後每 0.3 s 從上方以 4 m/s 對紅方朝上 CELL 射入一顆 POLLEN,
    // 30 顆內必須 TIP 一次,TIP 後原朝上 CELL 內的球要掉出來。結果檔記錄幾顆 POLLEN 造成 TIP(校正 hiveOverCenterTorque 用)。
    public class HiveTest : MonoBehaviour
    {
        const string Name = "hivetest";
        const int MaxShots = 30;
        const float ShotInterval = 0.3f, ShotSpeed = 4f, ShotHeight = 2.0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => SimBootstrap.RegisterScenario("-" + Name, () =>
        {
            SimBootstrap.ScenarioTimeoutSeconds = 150f;
            FieldBuilder.Build();
            new GameObject("HiveTest").AddComponent<HiveTest>();
        });

        // CELL 內球的重力對樞軸的扭矩(N·m,正 = 讓角度變大 = +Z 端抬高),校正 hiveOverCenterTorque 用
        static float ContentTorque(Hive h)
        {
            float tau = 0f;
            var pv = h.transform.position;
            foreach (var cell in new[] { 0, 1 })
                foreach (var p in h.PiecesInCell(cell))
                    tau += p.Body.mass * Physics.gravity.magnitude * (pv.z - p.Body.position.z);
            return tau;
        }

        // 重置後在紅方朝上 CELL 一顆一顆輕放 POLLEN(靜止生成、貼後壁一排排往開口方向),每顆等 2.5 s;
        // 角度離開停止位 > 1° 就記下第幾顆。withNectar=false 時先拿掉開場的 3 顆 NECTAR。
        static IEnumerator Gentle(bool withNectar, List<string> log, int[] result)
        {
            result[0] = -1;
            GamePieceManager.ResetToMatchStart(false);
            var h = Hive.Get(Alliance.Red);
            for (float t = 0; t < 1f; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
            if (!withNectar) foreach (var p in h.PiecesInUpCell().ToList()) GamePieceManager.Remove(p);
            int cell = h.UpCell;
            float start = h.AngleDeg, r = PhysicsConfig.Current.Piece(GamePieceKind.Pollen).Diameter / 2f, gap = 0.003f;
            var slots = new List<Vector3>();
            for (int row = 0; row < 3; row++)
                for (int j = 0; j < 6; j++)
                {
                    if (withNectar && row == 0 && j >= 3) continue;   // 第一排 -X 側是 NECTAR
                    float x = FieldCad.HiveCellInnerHalfX - r - gap - j * (2f * r + gap);
                    float z = Hive.CellSign(cell) * (FieldCad.HiveBackSkinZ + r + gap + row * (2f * r + gap));
                    slots.Add(new Vector3(x, FieldCad.HiveFloorY + r + gap, z));
                }
            for (int i = 0; i < slots.Count && result[0] < 0; i++)
            {
                GamePieceManager.Spawn(GamePieceKind.Pollen, h.transform.TransformPoint(slots[i]), Vector3.zero);
                for (float t = 0; t < 2.5f; t += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    if (Mathf.Abs(h.AngleDeg - start) > 1f) { result[0] = i + 1; break; }
                }
                log.Add($"{i + 1} pollen: angle={h.AngleDeg:0.00} inCell={h.PiecesInCell(cell).Count()} contentTorque={ContentTorque(h):0.000}");
            }
        }

        static string Describe(Hive h) => h == null ? "null" : $"angle={h.AngleDeg:0.00} upCell={h.UpCell} tips={h.Detector?.TipCount}";

        IEnumerator Start()
        {
            var data = new Dictionary<string, object>();
            var fails = new List<string>();
            data["hiveOverCenterTorque"] = PhysicsConfig.Current.HiveOverCenterTorque;
            data["hiveDamping"] = PhysicsConfig.Current.HiveDamping;
            data["hiveMass"] = PhysicsConfig.Current.HiveMass;
            data["physicsWarnings"] = SimBootstrap.PhysicsWarnings;

            GamePieceManager.ResetToMatchStart(false);
            var red = Hive.Get(Alliance.Red);
            var blue = Hive.Get(Alliance.Blue);
            if (red == null || blue == null || red.Detector == null || blue.Detector == null)
            {
                ScenarioResult.Fail(Name, "Hive.Get returned null (or no Detector) after ResetToMatchStart", data);
                yield break;
            }

            // ---------- 1) 開場 10 s 不自己翻 ----------
            float minRed = 999f, maxRed = -999f, minBlue = 999f, maxBlue = -999f;
            for (float t = 0; t < 10f; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                minRed = Mathf.Min(minRed, red.AngleDeg); maxRed = Mathf.Max(maxRed, red.AngleDeg);
                minBlue = Mathf.Min(minBlue, blue.AngleDeg); maxBlue = Mathf.Max(maxBlue, blue.AngleDeg);
            }
            data["idle_red"] = Describe(red) + $" range=[{minRed:0.00},{maxRed:0.00}]";
            data["idle_blue"] = Describe(blue) + $" range=[{minBlue:0.00},{maxBlue:0.00}]";
            if (red.Detector.TipCount != 0) fails.Add($"red HIVE tipped by itself ({red.Detector.TipCount})");
            if (blue.Detector.TipCount != 0) fails.Add($"blue HIVE tipped by itself ({blue.Detector.TipCount})");
            if (red.UpCell != 0) fails.Add($"red HIVE should start with Cell 0 (audience side) up, got {red.UpCell}");
            if (blue.UpCell != 1) fails.Add($"blue HIVE should start with Cell 1 (scoring side) up, got {blue.UpCell}");

            // ---------- 2) 每 0.3 s 射一顆 POLLEN 進紅方朝上 CELL ----------
            int upCell = red.UpCell;
            int tipShot = -1, countBeforeTip = -1;
            int leftStopShot = -1, leftStopCount = -1, overCenterShot = -1, overCenterCount = -1;
            float leftStopTorque = float.NaN;
            data["contentTorqueAtStart"] = ContentTorque(red);   // 開場 3 顆 NECTAR
            float startAngle = red.AngleDeg;
            var rng = new System.Random(9427);
            float halfX = FieldCad.HiveCellInnerHalfX - 0.06f;
            var shotLog = new List<string>();
            for (int shot = 1; shot <= MaxShots && tipShot < 0; shot++)
            {
                // CELL 開口正上方:沿長軸離樞軸 0.47 m、緊貼地板高度,x 在寬度內隨機
                float x = (float)(rng.NextDouble() * 2 - 1) * halfX;
                var mouth = red.transform.TransformPoint(new Vector3(x, -0.01f, Hive.CellSign(upCell) * 0.47f));
                var piece = GamePieceManager.Spawn(GamePieceKind.Pollen, new Vector3(mouth.x, ShotHeight, mouth.z), Vector3.down * ShotSpeed);
                if (piece == null) { fails.Add("Spawn returned null"); break; }
                for (float t = 0; t < ShotInterval; t += Time.fixedDeltaTime)
                {
                    if (red.Detector.TipCount == 0) countBeforeTip = red.PiecesInCell(upCell).Count();
                    yield return new WaitForFixedUpdate();
                    // 開始翻:離開停止位 > 3°(單顆撞擊只會晃約 1°);過中心:角度變號
                    if (leftStopShot < 0 && Mathf.Abs(red.AngleDeg - startAngle) > 3f) { leftStopShot = shot; leftStopCount = red.PiecesInCell(upCell).Count(); leftStopTorque = ContentTorque(red); }
                    if (overCenterShot < 0 && Mathf.Sign(red.AngleDeg) != Mathf.Sign(startAngle)) { overCenterShot = shot; overCenterCount = red.PiecesInCell(upCell).Count(); }
                    if (red.Detector.TipCount > 0) { tipShot = shot; break; }
                }
                shotLog.Add($"#{shot} angle={red.AngleDeg:0.00} inCell={red.PiecesInCell(upCell).Count()} contentTorque={ContentTorque(red):0.000} omega={-Vector3.Dot(red.Body.angularVelocity, red.transform.right) * Mathf.Rad2Deg:0.00}deg/s hinge={red.Joint.angle:0.00}");
            }
            data["shots"] = shotLog;
            data["pollenToTip"] = tipShot;                         // 射到第幾顆時 TIP 判定成立(到達對面停止位)
            data["pollenWhenStartedTipping"] = leftStopShot;       // 第幾顆時離開停止位 > 3°
            data["piecesInCellWhenStartedTipping"] = leftStopCount; // 含開場 3 顆 NECTAR
            data["contentTorqueWhenStartedTipping"] = leftStopTorque;
            data["pollenAtOverCenter"] = overCenterShot;
            data["piecesInCellAtOverCenter"] = overCenterCount;
            data["piecesInCellBeforeTip"] = countBeforeTip;
            if (tipShot < 0) fails.Add($"red HIVE did not tip within {MaxShots} POLLEN ({Describe(red)})");

            // ---------- 3) TIP 後原朝上 CELL 的球掉出、只算一次 TIP ----------
            if (tipShot > 0)
            {
                for (float t = 0; t < 4f; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
                int after = red.PiecesInCell(upCell).Count();
                data["piecesInCellAfterTip"] = after;
                data["afterTip_red"] = Describe(red);
                if (red.Detector.TipCount != 1) fails.Add($"red TipCount {red.Detector.TipCount} != 1");
                if (red.UpCell == upCell) fails.Add("red UpCell did not change after TIP");
                if (after >= countBeforeTip) fails.Add($"pieces did not fall out of the old up cell ({countBeforeTip} -> {after})");
            }
            data["afterTip_blue"] = Describe(blue);
            if (blue.Detector.TipCount != 0) fails.Add($"blue TipCount {blue.Detector.TipCount} != 0");

            // ---------- 4) 校正參考(不判定成敗):照場地設定指南 12.3 輕放 POLLEN 到 CELL 後壁,記錄靜態扭矩與第幾顆開始翻 ----------
            // 手冊要求:3 NECTAR + 2 POLLEN 不翻、+3 POLLEN 翻;0 NECTAR + 7 POLLEN 不翻、+8 POLLEN 翻
            var gentle3 = new List<string>(); var r3 = new int[1];
            yield return Gentle(true, gentle3, r3);
            data["gentle_3Nectar_log"] = gentle3;
            data["gentle_3Nectar_pollenToStartTipping"] = r3[0];
            var gentle0 = new List<string>(); var r0 = new int[1];
            yield return Gentle(false, gentle0, r0);
            data["gentle_0Nectar_log"] = gentle0;
            data["gentle_0Nectar_pollenToStartTipping"] = r0[0];

            if (fails.Count == 0) ScenarioResult.Pass(Name, data);
            else ScenarioResult.Fail(Name, string.Join("; ", fails), data);
        }
    }
}

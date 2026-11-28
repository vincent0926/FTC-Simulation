using System.Collections.Generic;
using UnityEngine;

namespace FtcSim
{
    // 蓋場地碰撞體與方塊外觀:地墊、四面牆、HIVE 支架、4 個 FLOWER、聯盟區/LOADING ZONE/GARDEN 膠帶。
    // 尺寸位置全部來自 FieldCad(官方 CAD 量測,見 docs/field-measurements.md)。HIVE 本體(會翻的部分)由 Hive 另建,這裡只給樞軸。
    // 官方外觀模型由 FieldModel.Load() 疊上,載入後方塊外觀隱藏、碰撞體不變。
    public static class FieldBuilder
    {
        // 每個 FLOWER 的上開口中心(y = 上環上緣);forward = 朝牆外。索引 0..3 = CAD Flower <1>..<4>
        public static Transform[] Flowers = new Transform[0];
        public static Transform Root { get; private set; }

        static readonly Transform[] hivePivots = new Transform[2];
        static readonly List<Renderer> boxVisuals = new List<Renderer>();
        static readonly Dictionary<int, Material> matCache = new Dictionary<int, Material>();

        // HIVE 樞軸:position = 樞軸中心;right(+X)= 鉸鏈軸方向;HIVE 開場傾角 ±FieldCad.HiveStopAngleDeg
        public static Transform HivePivot(Alliance a) => hivePivots[(int)a];

        static readonly Color TileColor = new Color(0.30f, 0.31f, 0.33f);
        static readonly Color TileColor2 = new Color(0.27f, 0.28f, 0.30f);
        static readonly Color WallColor = new Color(0.75f, 0.78f, 0.82f);
        static readonly Color FrameColor = new Color(0.55f, 0.57f, 0.60f);
        static readonly Color FlowerColor = new Color(0.85f, 0.82f, 0.55f);
        static readonly Color Red = new Color(0.85f, 0.15f, 0.15f);
        static readonly Color Blue = new Color(0.15f, 0.35f, 0.90f);

        public static void Build()
        {
            if (Root != null) Object.Destroy(Root.gameObject);
            boxVisuals.Clear();
            Root = new GameObject("Field").transform;

            var tileMat = new PhysicsMaterial("tile")
            {
                staticFriction = PhysicsConfig.Current.TileFriction, dynamicFriction = PhysicsConfig.Current.TileFriction,
                frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Average,
            };

            BuildFloor(tileMat);
            BuildWalls();
            BuildHiveFrame();
            BuildFlowers();
            BuildTape();
        }

        // ---------- 地墊與場外地面 ----------
        static void BuildFloor(PhysicsMaterial tileMat)
        {
            float w = FieldCad.WallInner;
            // 場內地墊:碰撞體一塊,上表面 y=0
            var floor = Box("Tiles", new Vector3(0f, -0.05f, 0f), new Vector3(2f * w + 0.2f, 0.1f, 2f * w + 0.2f), null, true);
            floor.GetComponent<Collider>().sharedMaterial = tileMat;
            // 6×6 地墊外觀:中間 4 排為 24 in,邊排裁到牆內面(場地 setup guide 7.3/7.4)
            float t = FieldSpec.TileSize;
            float[] b = { -w, -2f * t, -t, 0f, t, 2f * t, w };
            for (int i = 0; i < 6; i++)
                for (int j = 0; j < 6; j++)
                    Box($"Tile_{i}{j}", new Vector3((b[i] + b[i + 1]) / 2f, -FieldCad.TileThickness / 2f, (b[j] + b[j + 1]) / 2f),
                        new Vector3(b[i + 1] - b[i] - 0.004f, FieldCad.TileThickness, b[j + 1] - b[j] - 0.004f),
                        ((i + j) % 2 == 0) ? TileColor : TileColor2, false);
            // 場外地面(聯盟區),上表面 = 地墊底面
            Box("OuterFloor", new Vector3(0f, -FieldCad.TileThickness - 0.05f, 0f), new Vector3(9f, 0.1f, 9f), new Color(0.16f, 0.17f, 0.19f), true);
        }

        // ---------- 場邊牆(碰撞體加厚到 0.1 m 防穿模;外觀用實際厚度) ----------
        static void BuildWalls()
        {
            float w = FieldCad.WallInner, h = FieldCad.WallHeight, ct = 0.1f, len = 2f * (w + ct);
            for (int s = 0; s < 4; s++)
            {
                bool alongX = s < 2;
                float sign = (s % 2 == 0) ? -1f : 1f;
                Box("WallCollider_" + s, alongX ? new Vector3(0f, h / 2f, sign * (w + ct / 2f)) : new Vector3(sign * (w + ct / 2f), h / 2f, 0f),
                    alongX ? new Vector3(len, h, ct) : new Vector3(ct, h, len), null, true);
                float vt = FieldCad.WallThickness;
                Box("Wall_" + s, alongX ? new Vector3(0f, h / 2f, sign * (w + vt / 2f)) : new Vector3(sign * (w + vt / 2f), h / 2f, 0f),
                    alongX ? new Vector3(2f * (w + vt), h, vt) : new Vector3(vt, h, 2f * (w + vt)), WallColor, false);
            }
        }

        // ---------- HIVE 支架 ----------
        static void BuildHiveFrame()
        {
            var frame = new GameObject("HiveFrame").transform;
            frame.SetParent(Root, false);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                // 腳座(沿 Z 的長條)
                Box("FootBar", new Vector3(sx * (FieldCad.FootBarInnerX + FieldCad.FootBarOuterX) / 2f, FieldCad.FootBarHeight / 2f, 0f),
                    new Vector3(FieldCad.FootBarOuterX - FieldCad.FootBarInnerX, FieldCad.FootBarHeight, 2f * FieldCad.FootBarHalfZ), FrameColor, true, frame);
                // 兩支斜腳
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var lo = new Vector3(sx * FieldCad.LegLow.x, FieldCad.LegLow.y, sz * FieldCad.LegLow.z);
                    var hi = new Vector3(sx * FieldCad.LegHigh.x, FieldCad.LegHigh.y, sz * FieldCad.LegHigh.z);
                    var go = Box("Leg", (lo + hi) / 2f, new Vector3(FieldCad.LegSection, FieldCad.LegSection, (hi - lo).magnitude + FieldCad.LegSection), FrameColor, true, frame);
                    go.transform.rotation = Quaternion.LookRotation(hi - lo);
                }
                // 頂角(含軸座)與標示板
                Box("TopCorner", new Vector3(sx * (FieldCad.TopCornerInnerX + FieldCad.TopCornerOuterX) / 2f, (FieldCad.TopCornerYMin + FieldCad.TopCornerYMax) / 2f, 0f),
                    new Vector3(FieldCad.TopCornerOuterX - FieldCad.TopCornerInnerX, FieldCad.TopCornerYMax - FieldCad.TopCornerYMin, 2f * FieldCad.TopCornerHalfZ), FrameColor, true, frame);
                Box("Panel", new Vector3(sx * (FieldCad.PanelInnerX + FieldCad.PanelOuterX) / 2f, (FieldCad.PanelYMin + FieldCad.PanelYMax) / 2f, 0f),
                    new Vector3(FieldCad.PanelOuterX - FieldCad.PanelInnerX, FieldCad.PanelYMax - FieldCad.PanelYMin, 2f * FieldCad.PanelHalfZ), FrameColor, true, frame);
            }
            Box("TopBar", new Vector3(0f, (FieldCad.TopBarYMin + FieldCad.TopBarYMax) / 2f, 0f),
                new Vector3(2f * FieldCad.TopBarHalfX, FieldCad.TopBarYMax - FieldCad.TopBarYMin, 2f * FieldCad.TopBarHalfZ), FrameColor, true, frame);

            foreach (var a in new[] { Alliance.Red, Alliance.Blue })
            {
                var p = new GameObject("HivePivot_" + a).transform;
                p.SetParent(Root, false);
                p.SetPositionAndRotation(new Vector3((a == Alliance.Red ? -1f : 1f) * FieldCad.HivePivotX, FieldCad.HivePivotY, 0f), Quaternion.identity);
                hivePivots[(int)a] = p;
            }
        }

        // ---------- FLOWER:多邊形環狀碰撞體(內面 = CAD 孔徑) ----------
        static void BuildFlowers()
        {
            Flowers = new Transform[4];
            for (int f = 0; f < 4; f++)
            {
                var axis = FieldCad.FlowerAxis[f];
                var outward = FieldCad.FlowerOutward[f];
                var fl = new GameObject("Flower_" + f).transform;
                fl.SetParent(Root, false);
                fl.SetPositionAndRotation(axis, Quaternion.LookRotation(outward));   // 本地 +Z = 朝牆、+X = 沿牆

                const int n = 24;
                // 底環
                Ring(fl, "LayerX", FieldCad.LayerXYMin, FieldCad.LayerXYMax, _ => FieldCad.LayerXHoleR, FieldCad.FlowerRingOuterR, n, 0f, 360f);
                // 底部靠牆側擋塊(取球口在場內側,高 = 底環上緣到中環下緣)
                Ring(fl, "Peanut", FieldCad.PeanutYMin, FieldCad.PeanutYMax, _ => FieldCad.PeanutInnerR, FieldCad.PeanutOuterR, n, -67.5f, 67.5f);
                // 中環(橢圓孔:沿牆方向 0.049、朝牆方向 0.0429 → NECTAR 9.1 cm 過不去、POLLEN 7.1 cm 可通過)
                Ring(fl, "LayerB", FieldCad.LayerBYMin, FieldCad.LayerBYMax, a =>
                {
                    float c = Mathf.Cos(a * Mathf.Deg2Rad), s = Mathf.Sin(a * Mathf.Deg2Rad); // a 從朝牆方向量起:cos→朝牆、sin→沿牆
                    float ra = FieldCad.LayerBHoleRadialR, rb = FieldCad.LayerBHoleTangentR;
                    return ra * rb / Mathf.Sqrt(rb * rb * c * c + ra * ra * s * s);
                }, FieldCad.FlowerRingOuterR, n, 0f, 360f);
                // 管
                Ring(fl, "Pipe", FieldCad.PipeYMin, FieldCad.PipeYMax, _ => FieldCad.PipeInnerR, FieldCad.PipeOuterR, n, 0f, 360f);
                // 上環(上開口 = 4 in)
                Ring(fl, "LayerC", FieldCad.LayerCYMin, FieldCad.LayerCYMax, _ => FieldCad.LayerCHoleR, FieldCad.FlowerRingOuterR, n, 0f, 360f);
                // 上方靠牆側月牙擋板與兩根支柱
                Ring(fl, "Backstop", FieldCad.BackstopYMin, FieldCad.BackstopYMax, _ => FieldCad.BackstopInnerR, FieldCad.BackstopOuterR, n, -90f, 90f);
                for (int s = -1; s <= 1; s += 2)
                    Box("BackstopPost", fl.TransformPoint(new Vector3(s * FieldCad.BackstopPostR, (FieldCad.LayerCYMax + FieldCad.BackstopYMin) / 2f, 0f)),
                        new Vector3(FieldCad.BackstopPostSize, FieldCad.BackstopYMin - FieldCad.LayerCYMax, FieldCad.BackstopPostSize), FlowerColor, true, fl);

                var top = new GameObject("FlowerTop_" + f).transform;
                top.SetParent(fl, false);
                top.localPosition = new Vector3(0f, FieldCad.LayerCYMax, 0f);
                Flowers[f] = top;
            }
        }

        // 環:n 等分圓周中落在 [a0, a1](度,從本地 +Z 朝牆方向量起,往 +X)的分段,每段一個 Box;內面與圓心距離 = innerR(angle)
        static void Ring(Transform parent, string name, float y0, float y1, System.Func<float, float> innerR, float outerR, int n, float a0, float a1)
        {
            float step = 360f / n;
            for (int i = 0; i < n; i++)
            {
                float a = i * step;
                float rel = Mathf.DeltaAngle(0f, a);
                if (a1 - a0 < 359f && (rel < a0 - 0.01f || rel > a1 + 0.01f)) continue;
                float rin = innerR(a);
                float depth = outerR - rin;
                float half = outerR * Mathf.Tan(Mathf.PI / n) + 0.0005f;   // ≥ rin·tan(π/n),角落不會凸進孔內
                var dir = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0f, Mathf.Cos(a * Mathf.Deg2Rad));
                var local = dir * (rin + depth / 2f) + Vector3.up * ((y0 + y1) / 2f);
                var go = Box(name, parent.TransformPoint(local), new Vector3(2f * half, y1 - y0, depth), FlowerColor, true, parent);
                go.transform.rotation = parent.rotation * Quaternion.LookRotation(dir);
            }
        }

        // ---------- 膠帶(只有外觀,無碰撞) ----------
        static void BuildTape()
        {
            var tape = new GameObject("Tape").transform;
            tape.SetParent(Root, false);
            float tw = FieldCad.TapeWidth, y = 0.0008f;
            foreach (var a in new[] { Alliance.Red, Alliance.Blue })
            {
                float s = a == Alliance.Red ? 1f : -1f;   // 紅方座標;藍方點對稱
                var c = a == Alliance.Red ? Red : Blue;
                // LOADING ZONE:兩段沿 X 的 11 in + 一段沿 Z
                float x0 = FieldCad.LoadingZoneTapeStartX, x1 = FieldCad.LoadingZoneTapeX, z0 = FieldCad.LoadingZoneZMin, z1 = FieldCad.LoadingZoneZMax;
                TapeRect(tape, s, -x0, -x1, z0, z0 + tw, y, c);
                TapeRect(tape, s, -x0, -x1, z1 - tw, z1, y, c);
                TapeRect(tape, s, -x1 - tw, -x1, z0 + tw, z1 - tw, y, c);
                // GARDEN:2 in 寬
                TapeRect(tape, s, -FieldCad.LoadingZoneTapeStartX, -FieldCad.GardenTapeEndX, -FieldCad.GardenTapeOuterZ, -FieldCad.GardenTapeInnerZ, y, c);
                // 聯盟區(場外,地面 y = -地墊厚)
                float yo = -FieldCad.TileThickness + 0.0008f, ax0 = FieldCad.AllianceAreaInnerX, ax1 = FieldCad.AllianceAreaOuterX, hz = FieldCad.AllianceAreaHalfZ;
                TapeRect(tape, s, -ax1, -ax0, -hz, -hz + tw, yo, c);
                TapeRect(tape, s, -ax1, -ax0, hz - tw, hz, yo, c);
                TapeRect(tape, s, -ax1, -ax1 + tw, -hz + tw, hz - tw, yo, c);
            }
        }

        static void TapeRect(Transform parent, float s, float xa, float xb, float za, float zb, float y, Color c)
        {
            float xmin = Mathf.Min(xa, xb) * s, xmax = Mathf.Max(xa, xb) * s, zmin = Mathf.Min(za, zb) * s, zmax = Mathf.Max(za, zb) * s;
            Box("Tape", new Vector3((xmin + xmax) / 2f, y, (zmin + zmax) / 2f), new Vector3(Mathf.Abs(xmax - xmin), 0.0016f, Mathf.Abs(zmax - zmin)), c, false, parent);
        }

        // ---------- 工具 ----------
        static GameObject Box(string name, Vector3 center, Vector3 size, Color? color, bool collider, Transform parent = null)
        {
            GameObject go;
            if (color.HasValue)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = MakeMat(color.Value);
                boxVisuals.Add(r);
                if (!collider) Object.Destroy(go.GetComponent<Collider>());
            }
            else
            {
                go = new GameObject();
                go.AddComponent<BoxCollider>();
            }
            go.name = name;
            go.transform.SetParent(parent != null ? parent : Root, true);
            go.transform.position = center;
            go.transform.localScale = size;
            go.isStatic = true;
            return go;
        }

        // 外觀材質(同色共用);FieldModel 也用它
        public static Material MakeMat(Color c)
        {
            Color32 c32 = c;
            int key = (c32.r << 16) | (c32.g << 8) | c32.b;
            if (matCache.TryGetValue(key, out var m) && m != null) return m;
            var sh = Shader.Find("Standard");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            m = new Material(sh) { color = c };
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.25f);
            matCache[key] = m;
            return m;
        }

        // 官方模型載入後隱藏方塊外觀(碰撞體保留)
        public static void SetBoxVisuals(bool on)
        {
            foreach (var r in boxVisuals) if (r != null) r.enabled = on;
        }
    }
}

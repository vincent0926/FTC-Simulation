using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;

namespace FtcSim
{
    // 載入官方 BIOBUZZ 場地模型(FIRST 場地 CAD 轉出的 glb,見 Tools/step2glb),只換「外觀」:
    // 碰撞體仍是 FieldBuilder 依 docs/field-measurements.md 蓋的簡化形狀,物理不變。
    // 找不到檔案或帶 -boxfield 時維持方塊外觀。
    public static class FieldModel
    {
        public static string LastLog = "";
        public static bool Loaded { get; private set; }
        public static Transform Root { get; private set; }

        public static string ModelPath => Path.Combine(Application.streamingAssetsPath, "field", "BIOBUZZ.glb");

        public static async void Load()
        {
            try { await LoadAsync(); }
            catch (Exception e) { LastLog = "field error: " + e.Message; Debug.LogError("[FieldModel] " + e); }
        }

        public static async Task<bool> LoadAsync()
        {
            if (Args.Has("-boxfield")) { LastLog = "-boxfield: box visuals only"; return false; }
            if (Loaded) return true;
            string path = ModelPath;
            if (!File.Exists(path)) { LastLog = "no field model file: " + path; Debug.LogWarning("[FieldModel] " + LastLog); return false; }

            var imp = new GltfImport(null, null, null, new GLTFast.Logging.ConsoleLogger());
            if (!await imp.Load(new Uri(path).AbsoluteUri)) { LastLog = "field load failed"; return false; }
            var root = new GameObject("FieldModel");
            if (!await imp.InstantiateMainSceneAsync(root.transform)) { UnityEngine.Object.Destroy(root); LastLog = "field instantiate failed"; return false; }

            // CAD 是右手座標、Y 向上,紅方在 -X、觀眾在 +Z。glTFast 匯入時把 x 取負;
            // 再繞 Y 轉 180° → (x_cad, y, -z_cad) = 本專案場地座標(+X 觀眾右手、+Z 遠離觀眾,原點場地中心、地墊上表面 y=0)
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 180f, 0f));

            int hidden = 0, shown = 0;
            var matCache = new Dictionary<int, Material>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                // CAD 內的預擺 POLLEN / NECTAR 由模擬器自己生成,隱藏
                string nm = NameOf(r);
                if (nm.Contains("Pollen") || nm.Contains("Nectar")) { r.gameObject.SetActive(false); hidden++; continue; }
                shown++;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Color c = new Color(0.6f, 0.62f, 0.66f);
                    var m = mats[i];
                    if (m != null)
                    {
                        if (m.HasProperty("baseColorFactor")) c = m.GetColor("baseColorFactor");
                        else if (m.HasProperty("_BaseColor")) c = m.GetColor("_BaseColor");
                        else if (m.HasProperty("_Color")) c = m.GetColor("_Color");
                    }
                    c.a = 1f;
                    // 偏白/灰的顏色壓暗避免過曝;同色共用一個材質以便合批
                    if (Mathf.Max(c.r, c.g, c.b) - Mathf.Min(c.r, c.g, c.b) < 0.25f) c = new Color(c.r * 0.62f, c.g * 0.64f, c.b * 0.68f, 1f);
                    Color32 c32 = c;
                    int key = (c32.r << 16) | (c32.g << 8) | c32.b;
                    if (!matCache.TryGetValue(key, out var mat)) { mat = FieldBuilder.MakeMat(c); matCache[key] = mat; }
                    mats[i] = mat;
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = r.bounds.size.magnitude < 0.3f ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            }
            try { StaticBatchingUtility.Combine(root); } catch (Exception e) { Debug.LogWarning("[FieldModel] static batching failed: " + e.Message); }

            // 隱藏 FieldBuilder 的方塊外觀(碰撞體保留)
            FieldBuilder.SetBoxVisuals(false);

            Root = root.transform;
            Loaded = true;
            if (Args.Has("-dumpfield")) DumpField(root);
            LastLog = $"field model loaded: shown={shown} hiddenPieces={hidden}";
            Debug.Log("[FieldModel] " + LastLog);
            return true;
        }

        // 依名稱關鍵字彙總零件外框(Unity 場地座標),寫 <專案根>/TestResults/fielddump.txt,拿來對照 FieldBuilder 的碰撞體
        public static Bounds? BoundsOf(string nameContains)
        {
            if (Root == null) return null;
            Bounds b = default; bool any = false;
            foreach (var r in Root.GetComponentsInChildren<Renderer>(false))
            {
                if (NameOf(r).IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any ? b : (Bounds?)null;
        }

        // glTFast 可能把多個 primitive 放在子物件,名稱連同父物件一起比對
        static string NameOf(Renderer r) => r.transform.parent != null ? r.name + " | " + r.transform.parent.name : r.name;

        static void DumpField(GameObject root)
        {
            var sb = new StringBuilder();
            string[] keys = { "Flower Assembly <1>", "Flower Assembly <2>", "Flower Assembly <3>", "Flower Assembly <4>",
                              "Red Hive", "Blue Hive", "Frame <1>", "Soft Tiles", "Perimeter", "Gaffer Tape, Red", "Gaffer Tape, Blue" };
            foreach (var k in keys)
            {
                var b = BoundsOf(k);
                if (b.HasValue) sb.AppendLine($"{k} min=({b.Value.min.x:0.000},{b.Value.min.y:0.000},{b.Value.min.z:0.000}) max=({b.Value.max.x:0.000},{b.Value.max.y:0.000},{b.Value.max.z:0.000})");
            }
            sb.AppendLine("--- parts ---");
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
            {
                var bb = r.bounds;
                sb.AppendLine($"{NameOf(r)} min=({bb.min.x:0.000},{bb.min.y:0.000},{bb.min.z:0.000}) max=({bb.max.x:0.000},{bb.max.y:0.000},{bb.max.z:0.000})");
            }
            try
            {
                string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TestResults");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "fielddump.txt"), sb.ToString());
            }
            catch (Exception e) { Debug.LogWarning("[FieldModel] dump failed: " + e.Message); }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;

namespace FtcSim
{
    /// <summary>A node of a loaded robot model, addressed by a stable name path (never by index).</summary>
    public class ModelPart
    {
        public string Path;
        public Transform Transform;
        public bool HasRenderer;
    }

    public class LoadedRobotModel
    {
        public GameObject Root;
        public List<ModelPart> Parts = new List<ModelPart>();
        public Bounds Bounds;           // in Root local space after corrections
        public List<string> Warnings = new List<string>();
        public Transform Find(string path) { var p = Parts.Find(x => x.Path == path); return p?.Transform; }
    }

    public static class RobotModelLoader
    {
        /// <summary>
        /// Stable path of t below root: names joined by '/'. Siblings sharing a name get "#2", "#3"... in
        /// hierarchy order, so re-exporting an unchanged model gives the same paths.
        /// </summary>
        public static string PathOf(Transform root, Transform t)
        {
            var names = new List<string>();
            for (var c = t; c != null && c != root; c = c.parent)
            {
                string n = c.name;
                if (c.parent != null)
                {
                    int rank = 1;
                    for (int i = 0; i < c.parent.childCount; i++)
                    {
                        var s = c.parent.GetChild(i);
                        if (s == c) break;
                        if (s.name == n) rank++;
                    }
                    if (rank > 1) n += "#" + rank;
                }
                names.Add(n);
            }
            names.Reverse();
            return string.Join("/", names);
        }

        /// <summary>
        /// glTFast 把 glTF 的 scene 實體化成 root 底下唯一一個子物件（"Scene"）。把它拿掉，零件路徑就不含 scene 名稱
        /// （使用者在 Onshape 匯出時的 scene 名稱不是他們能控制的，不該進到存檔的路徑裡）。
        /// </summary>
        public static void UnwrapScene(Transform root)
        {
            if (root.childCount != 1) return;
            var wrap = root.GetChild(0);
            if (wrap.GetComponent<Renderer>() != null || wrap.GetComponent<MeshFilter>() != null) return;
            while (wrap.childCount > 0) wrap.GetChild(0).SetParent(root, true);
            UnityEngine.Object.DestroyImmediate(wrap.gameObject);
        }

        public static List<ModelPart> Enumerate(Transform root)
        {
            var list = new List<ModelPart>();
            void Walk(Transform t)
            {
                for (int i = 0; i < t.childCount; i++)
                {
                    var c = t.GetChild(i);
                    list.Add(new ModelPart { Path = PathOf(root, c), Transform = c, HasRenderer = c.GetComponent<Renderer>() != null });
                    Walk(c);
                }
            }
            Walk(root);
            return list;
        }

        /// <summary>Applies the config's import correction (scale, rotation) to a model root.</summary>
        public static void ApplyCorrection(Transform modelRoot, RobotConfig cfg)
        {
            modelRoot.localScale = Vector3.one * (cfg.ModelScale <= 0f ? 1f : cfg.ModelScale);
            modelRoot.localRotation = Quaternion.Euler(cfg.ModelRotationEuler);
        }

        /// <summary>
        /// 渲染器外框（含根物件自己的縮放與旋轉，單位 = 公尺）。space = null 取世界座標；否則轉到 space 的本地座標。
        /// 注意：不能用 searchRoot 自己當 space，那會把 ModelScale / ModelRotation 抵銷掉（尺寸檢查與貼地都會算錯）。
        /// </summary>
        public static Bounds ComputeBounds(Transform searchRoot, Transform space = null)
        {
            Bounds b = default; bool any = false;
            foreach (var r in searchRoot.GetComponentsInChildren<Renderer>(true))
            {
                var wb = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = space != null ? space.InverseTransformPoint(corner) : corner;
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        /// <summary>FTC robots fit an 18 in cube: flag sizes far outside that (usually a wrong-unit export).</summary>
        public static void CheckSize(LoadedRobotModel m)
        {
            float biggest = Mathf.Max(m.Bounds.size.x, m.Bounds.size.y, m.Bounds.size.z);
            if (biggest < 0.10f) m.Warnings.Add($"model is tiny ({biggest:0.000} m) - export in millimetres? try ModelScale 0.001");
            else if (biggest > 1.2f) m.Warnings.Add($"model is huge ({biggest:0.00} m) - export in millimetres? try ModelScale 0.001");
        }

        public static async Task<LoadedRobotModel> LoadAsync(string glbPath, RobotConfig cfg = null)
        {
            if (!File.Exists(glbPath)) throw new FileNotFoundException("robot model not found", glbPath);
            var imp = new GltfImport(null, null, null, new GLTFast.Logging.ConsoleLogger());
            if (!await imp.Load(new Uri(Path.GetFullPath(glbPath)).AbsoluteUri)) throw new InvalidDataException("GLB load failed: " + glbPath);
            var root = new GameObject("RobotModel");
            if (!await imp.InstantiateMainSceneAsync(root.transform))
            {
                UnityEngine.Object.Destroy(root);
                throw new InvalidDataException("GLB instantiate failed: " + glbPath);
            }
            UnwrapScene(root.transform);
            if (cfg != null) ApplyCorrection(root.transform, cfg);
            var m = new LoadedRobotModel { Root = root, Parts = Enumerate(root.transform), Bounds = ComputeBounds(root.transform) };   // root 在世界原點、無旋轉縮放：世界座標 = 機器人座標
            CheckSize(m);
            return m;
        }
    }
}

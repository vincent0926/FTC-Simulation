using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 無頭建置:Unity.exe -batchmode -quit -executeMethod BuildTool.BuildWindows
public static class BuildTool
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string OutDir = "Build/FTC-Sim";
    public const string Version = "0.1.0";
    static string ZipPath => "Build/FTC-Sim-win64-v" + Version + ".zip";
    const string ReadmePath = "Tools/使用說明.txt";

    static void EnsureScene()
    {
        if (!File.Exists(ScenePath))
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    static void IncludeShaders()
    {
        var gs = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
        var so = new SerializedObject(gs);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        foreach (var name in new[] { "Standard", "Unlit/Color", "glTF/PbrMetallicRoughness", "glTF/PbrSpecularGlossiness", "glTF/Unlit",
                                     "Shader Graphs/glTF-pbrMetallicRoughness", "Shader Graphs/glTF-pbrSpecularGlossiness", "Shader Graphs/glTF-unlit" })
        {
            var sh = Shader.Find(name);
            if (sh == null) continue;
            bool have = false;
            for (int i = 0; i < arr.arraySize; i++)
                if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) have = true;
            if (have) continue;
            arr.InsertArrayElementAtIndex(arr.arraySize);
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void BuildWindows()
    {
        EnsureScene();
        IncludeShaders();

        PlayerSettings.productName = "FTC Simulator";
        PlayerSettings.bundleVersion = Version;
        PlayerSettings.companyName = "FTC9427";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;

        Directory.CreateDirectory(OutDir);
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = OutDir + "/FTC-Sim.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("BUILD RESULT: " + report.summary.result + " errors=" + report.summary.totalErrors);
        bool ok = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
        if (ok)
        {
            try { MakeZip(); }
            catch (System.Exception e) { Debug.LogError("ZIP FAILED: " + e); ok = false; }
        }
        EditorApplication.Exit(ok ? 0 : 1);
    }

    // 不打包的東西:情境測試結果、Unity 的除錯備份資料夾、log
    static bool Skip(string rel)
    {
        string top = rel.Split('/')[0];
        return top == "TestResults" || top.Contains("_BackUpThisFolder_") || top.Contains("_DoNotShip")
            || rel.EndsWith(".log");
    }

    static void MakeZip()
    {
        if (File.Exists(ZipPath)) File.Delete(ZipPath);
        string root = Path.GetFullPath(OutDir);
        int n = 0;
        using (var zip = ZipFile.Open(ZipPath, ZipArchiveMode.Create))
        {
            foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(root.Length + 1).Replace('\\', '/');
                if (Skip(rel)) continue;
                zip.CreateEntryFromFile(f, "FTC-Sim/" + rel, System.IO.Compression.CompressionLevel.Optimal);
                n++;
            }
            if (!File.Exists(ReadmePath)) throw new FileNotFoundException("缺少使用說明", ReadmePath);
            zip.CreateEntryFromFile(ReadmePath, "FTC-Sim/使用說明.txt");
        }
        Debug.Log("ZIP: " + ZipPath + " files=" + (n + 1));
    }
}

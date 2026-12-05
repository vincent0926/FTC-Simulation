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
    public const string Version = "0.2.0";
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
        string commitAtStart = Git("rev-parse HEAD"), dirtyAtStart = Git("status --porcelain");   // 建置前取值：之後 Unity 自己改到的檔案不算
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("BUILD RESULT: " + report.summary.result + " errors=" + report.summary.totalErrors);
        bool ok = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
        if (ok)
        {
            try { WriteBuildInfo(commitAtStart, dirtyAtStart); }
            catch (System.Exception e) { Debug.LogError("BUILD INFO FAILED: " + e); ok = false; }
        }
        if (ok)
        {
            try { CopyHost(); }
            catch (System.Exception e) { Debug.LogError("COPY HOST FAILED: " + e); ok = false; }
        }
        if (ok)
        {
            try { MakeZip(); }
            catch (System.Exception e) { Debug.LogError("ZIP FAILED: " + e); ok = false; }
        }
        EditorApplication.Exit(ok ? 0 : 1);
    }

    // 把這次建置對應的 commit 寫進輸出資料夾（不寫進 Assets，免得弄髒工作樹）；情境結果 JSON 會帶上它
    static string Git(string args)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("git", args) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
        using (var p = System.Diagnostics.Process.Start(psi))
        {
            string o = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0) throw new System.Exception("git " + args + " 失敗");
            return o.Trim();
        }
    }

    static void WriteBuildInfo(string commit, string dirtyFiles)
    {
        bool dirty = dirtyFiles.Length > 0;
        if (dirty) Debug.Log("BUILD DIRTY FILES: " + dirtyFiles.Replace("\n", " | "));
        string dir = Path.Combine(OutDir, "FTC-Sim_Data", "StreamingAssets");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "build-info.json"), "{ \"commit\": \"" + commit + "\", \"dirty\": " + (dirty ? "true" : "false") + " }");
        Debug.Log("BUILD INFO: " + commit + (dirty ? " (dirty)" : ""));
    }

    // 把機器人程序（Java）執行時需要的檔案放進 OutDir/host：只放 runtime classpath 用到的，不放真 SDK jar 與測試夾具
    static void CopyHost()
    {
        string host = Path.Combine(OutDir, FtcSim.Bridge.HostPaths.PackagedDir);
        if (Directory.Exists(host)) Directory.Delete(host, true);
        string classes = "Tools/robot-host/out/classes", sdk = "Tools/fake-sdk/out/fake-sdk.jar", samples = "Tools/sample-teamcode";
        if (!Directory.Exists(classes)) throw new DirectoryNotFoundException("先執行 Tools/robot-host/build.ps1: " + classes);
        if (!File.Exists(sdk)) throw new FileNotFoundException("先執行 Tools/fake-sdk/build.ps1", sdk);
        CopyDir(classes, Path.Combine(host, "classes"));
        File.Copy(sdk, Directory.CreateDirectory(host).FullName + "/fake-sdk.jar");
        string libs = Path.Combine(host, "libs"); Directory.CreateDirectory(libs);
        var jars = new System.Collections.Generic.List<string> { "ftclib-core.jar" };
        jars.AddRange(FtcSim.Bridge.HostPaths.PedroJarNames);
        foreach (var j in jars)
        {
            string src = "Tools/sdk-ref/" + j;
            if (!File.Exists(src)) throw new FileNotFoundException("先執行 Tools/extract-sdk.ps1", src);
            File.Copy(src, Path.Combine(libs, j));
        }
        CopyDir(samples, Path.Combine(host, "sample-teamcode"));   // 含情境測試夾具（28 KB），好讓 zip 版也能跑完整測試
        Debug.Log("HOST COPIED: " + host);
    }

    static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            string dst = Path.Combine(to, f.Substring(from.Length).TrimStart('/', '\\'));
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Copy(f, dst, true);
        }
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

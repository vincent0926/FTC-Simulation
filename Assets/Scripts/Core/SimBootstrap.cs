using System;
using System.Collections.Generic;
using UnityEngine;

namespace FtcSim
{
    // 進入場景時:套用物理設定、建燈光與相機,若命令列帶有已註冊的情境旗標就執行(選單於之後的任務加入)。
    // 其他任務在自己的檔案以 [RuntimeInitializeOnLoadMethod(BeforeSceneLoad)] 呼叫 RegisterScenario("-xxxtest", start)。
    public static class SimBootstrap
    {
        static readonly Dictionary<string, Action> scenarios = new Dictionary<string, Action>();

        public static void RegisterScenario(string arg, Action start) => scenarios[arg] = start;

        public static void ConfigurePhysics()
        {
            Time.fixedDeltaTime = 1f / 120f;
            Physics.defaultSolverIterations = 8;
            Physics.defaultSolverVelocityIterations = 2;
        }

        // 情境沒有在時限內寫出結果就判定失敗,避免 batchmode 卡住(情境可在開始時調大)
        public static float ScenarioTimeoutSeconds = 60f;

        // 啟動時讀 physics.json 的警告(缺欄位、不合法值);空 = 全部讀到
        public static List<string> PhysicsWarnings = new List<string>();

        static void RunScenario(string arg, Action start)
        {
            new GameObject("ScenarioWatchdog").AddComponent<ScenarioWatchdog>().Init(arg);
            try { start(); }
            catch (Exception e) { Debug.LogException(e); ScenarioResult.Fail(arg.TrimStart('-'), "exception: " + e.Message, null); }
        }

        class ScenarioWatchdog : MonoBehaviour
        {
            string test; float startTime;
            public void Init(string arg) { test = arg.TrimStart('-'); startTime = Time.realtimeSinceStartup; }
            void Update()
            {
                if (ScenarioResult.Done) { Destroy(gameObject); return; }
                if (Time.realtimeSinceStartup - startTime > ScenarioTimeoutSeconds) { ScenarioResult.Fail(test, "timeout: no result within " + ScenarioTimeoutSeconds + " s", null); Destroy(gameObject); }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            ConfigurePhysics();
            // physics.json(估計值):缺欄位/不合法值用預設並警告
            PhysicsWarnings = PhysicsConfig.LoadFromStreamingAssets();
            if (PhysicsWarnings.Count > 0) Debug.LogWarning("[physics.json] " + string.Join(", ", PhysicsWarnings));

            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            light.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.75f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.44f, 0.50f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.19f, 0.22f);

            var camObj = Camera.main != null ? Camera.main.gameObject : new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camObj.tag = "MainCamera";
            var cam = camObj.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.12f, 0.16f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            camObj.transform.SetPositionAndRotation(new Vector3(0f, 6f, -6f), Quaternion.Euler(45f, 0f, 0f));

            var rig = camObj.AddComponent<CameraRig>();
            rig.Orbit = true;

            foreach (var kv in scenarios)
                if (Args.Has(kv.Key)) { RunScenario(kv.Key, kv.Value); return; }

            // 沒有情境旗標:畫質設定、超取樣、場地(選單背景)、主選單
            SettingsStore.Apply();
            if (!Application.isBatchMode) camObj.AddComponent<SuperSample>();
            FieldBuilder.Build();
            FieldModel.Load();
            GamePieceManager.ResetToMatchStart(false);
            new GameObject("Menu").AddComponent<MenuSystem>();
        }
    }
}

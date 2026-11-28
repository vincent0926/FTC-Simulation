using UnityEngine;

namespace FtcSim
{
    // 使用者設定(PlayerPrefs),自 FRC 版 SettingsStore.cs 移植。
    // 拿掉 FRC 專用的最高車速 / 加速度選項;新增 gamepad1 / gamepad2 來源(設計文件 5.2:預設 gamepad1 = 第一支手把、gamepad2 = 同 gamepad1)。
    public static class SettingsStore
    {
        public static readonly int[] FpsOptions = { 30, 60, 90, 120, 144 };   // 不提供不限(會讓顯卡、CPU 滿載)

        public static int FpsIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("fps2", 1), 0, FpsOptions.Length - 1);
            set { PlayerPrefs.SetInt("fps2", value); PlayerPrefs.Save(); }
        }
        public static readonly float[] RenderScales = { 1.0f, 1.25f, 1.5f, 2.0f };   // 超取樣比例(畫質)
        public static int RenderScaleIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("rscale", 1), 0, RenderScales.Length - 1);
            set { PlayerPrefs.SetInt("rscale", value); PlayerPrefs.Save(); }
        }
        public static float RenderScale => RenderScales[RenderScaleIndex];

        // ---------- 手把分配 ----------
        public static readonly GamepadSource[] Gamepad1Options = { GamepadSource.Pad1, GamepadSource.Pad2, GamepadSource.Keyboard };
        public static readonly GamepadSource[] Gamepad2Options = { GamepadSource.SameAsGamepad1, GamepadSource.Pad1, GamepadSource.Pad2, GamepadSource.Keyboard };

        public static GamepadSource Gamepad1Source
        {
            get => ReadSource("g1src", GamepadSource.Pad1, Gamepad1Options);
            set { PlayerPrefs.SetInt("g1src", (int)value); PlayerPrefs.Save(); }
        }
        public static GamepadSource Gamepad2Source
        {
            get => ReadSource("g2src", GamepadSource.SameAsGamepad1, Gamepad2Options);
            set { PlayerPrefs.SetInt("g2src", (int)value); PlayerPrefs.Save(); }
        }

        static GamepadSource ReadSource(string key, GamepadSource def, GamepadSource[] allowed)
        {
            var v = (GamepadSource)PlayerPrefs.GetInt(key, (int)def);
            return System.Array.IndexOf(allowed, v) >= 0 ? v : def;
        }

        public static GamepadSource Next(GamepadSource cur, GamepadSource[] options)
        {
            int i = System.Array.IndexOf(options, cur);
            return options[(i + 1 + options.Length) % options.Length];
        }

        // 陰影開關(關掉最省效能)
        public static bool Shadows
        {
            get => PlayerPrefs.GetInt("shadows", 1) == 1;
            set { PlayerPrefs.SetInt("shadows", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static bool VSync
        {
            get => PlayerPrefs.GetInt("vsync", 0) == 1;
            set { PlayerPrefs.SetInt("vsync", value ? 1 : 0); PlayerPrefs.Save(); }
        }
        public static bool Fullscreen
        {
            get => PlayerPrefs.GetInt("full", 0) == 1;
            set { PlayerPrefs.SetInt("full", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        // 目前該用的幀率上限:選單/暫停時固定 30(待機不燒機),遊戲中用設定值
        public static int EffectiveFps => MenuSystem.Blocking ? 30 : FpsOptions[FpsIndex];

        static bool firstRunChecked;
        // 第一次啟動(沒有存過任何畫質設定)時依顯卡自動選預設:內顯/小顯存 → 低(超取樣 100%、關陰影、MSAA 2x)
        static void FirstRunDefaults()
        {
            if (firstRunChecked) return; firstRunChecked = true;
            if (PlayerPrefs.HasKey("rscale") || PlayerPrefs.HasKey("shadows") || PlayerPrefs.HasKey("msaa")) return;
            string gpu = SystemInfo.graphicsDeviceName ?? "";
            bool weak = gpu.IndexOf("Intel", System.StringComparison.OrdinalIgnoreCase) >= 0 || gpu.IndexOf("UHD", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || gpu.IndexOf("Iris", System.StringComparison.OrdinalIgnoreCase) >= 0 || (SystemInfo.graphicsMemorySize > 0 && SystemInfo.graphicsMemorySize < 2000);
            Debug.Log($"[Settings] first run, GPU=\"{gpu}\" VRAM={SystemInfo.graphicsMemorySize}MB → {(weak ? "low" : "default")} quality preset");
            if (weak) { PlayerPrefs.SetInt("rscale", 0); PlayerPrefs.SetInt("shadows", 0); PlayerPrefs.SetInt("msaa", 2); PlayerPrefs.Save(); }
        }
        public static int Msaa => PlayerPrefs.GetInt("msaa", 4);

        public static void Apply()
        {
            FirstRunDefaults();
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            QualitySettings.antiAliasing = Msaa;
            QualitySettings.shadows = Shadows ? ShadowQuality.All : ShadowQuality.Disable;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowDistance = 20f;   // FTC 場地 3.6 m,比 FRC 版的 35 m 短
            QualitySettings.shadowCascades = 2;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.pixelLightCount = 4;
            Application.targetFrameRate = FpsOptions[FpsIndex];
            Screen.fullScreenMode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }
    }
}

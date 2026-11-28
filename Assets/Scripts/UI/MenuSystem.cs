using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FtcSim
{
    // 選單(自 FRC 版 MenuSystem.cs 改寫):啟動畫面 → 主畫面(測試模式 / 設定 / 離開);測試模式中 Esc(或手把 start)開暫停選單。
    // 滑鼠、鍵盤(W/S 或 ↑/↓、Enter、Esc)、手把(左搖桿或十字鍵、A、B)都能操作。輸入一律用 Input System。
    // 拿掉 FRC 專用的:語言選擇、選模式 / 自動模式 / 機器人設定(GLB、專案資料夾、站位、第二台車)、操作說明頁、更新檢查。
    public class MenuSystem : MonoBehaviour
    {
        public static MenuSystem I;
        public static bool Blocking => I != null && (I.menuVisible || I.splashing);
        public static int LastCloseFrame = -1;

        class MenuScreen
        {
            public GameObject Go;
            public Text Title;
            public Func<string> TitleFn;
            public List<UiButton> Buttons = new List<UiButton>();
            public List<Action> Refreshers = new List<Action>();
            public int Sel;
            public Action OnBack;
        }

        class Item
        {
            public Func<string> Text; public Action Click; public bool Enabled = true;
            public Item(Func<string> t, Action c, bool e = true) { Text = t; Click = c; Enabled = e; }
        }

        RectTransform root;
        Image dim;
        MenuScreen cur;
        bool menuVisible, splashing;
        bool justOpened;
        float prevAxis;
        Action settingsBack;

        // ---------------------------------------------------------------- 初始化
        void Awake()
        {
            I = this;
            var cg = new GameObject("MenuCanvas", typeof(Canvas), typeof(CanvasScaler));
            cg.transform.SetParent(transform, false);
            var canvas = cg.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var sc = cg.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 1f;
            root = cg.GetComponent<RectTransform>();

            dim = UiKit.Img("Dim", root, new Color(0, 0, 0, 0));
            UiKit.Stretch(dim.rectTransform);
        }

        void OnDestroy() { if (I == this) I = null; }

        void Start() => StartCoroutine(SplashRoutine());

        static bool AnyPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) return true;
            var m = Mouse.current;
            if (m != null && m.leftButton.wasPressedThisFrame) return true;
            foreach (var p in Gamepad.all) if (p.buttonSouth.wasPressedThisFrame || p.startButton.wasPressedThisFrame) return true;
            return false;
        }

        // ---------------------------------------------------------------- 啟動畫面
        IEnumerator SplashRoutine()
        {
            splashing = true;
            var bg = UiKit.Img("Splash", root, Color.black);
            UiKit.Stretch(bg.rectTransform);
            var made = UiKit.Label("Made", bg.transform, Loc.T("splash.made"), 44, UiTheme.TextDim, TextAnchor.MiddleCenter);
            UiKit.PlaceTL(made.rectTransform, 460, 400, 1000, 70);
            var line = UiKit.Img("Line", bg.transform, UiTheme.Line);
            UiKit.PlaceTL(line.rectTransform, 760, 500, 400, 2);
            var team = UiKit.Label("Team", bg.transform, "FTC 9427", 110, UiTheme.Text, TextAnchor.MiddleCenter);
            team.fontStyle = FontStyle.Bold;
            UiKit.PlaceTL(team.rectTransform, 360, 530, 1200, 140);

            // -menu test / -menu settings:跳過啟動畫面直接進該畫面(自 FRC 版 -menu 沿用;冒煙測試用,不必操作介面)
            string startMenu = Args.Value("-menu");
            float t = 0f, total = startMenu != null ? 0.3f : 2.5f;
            var texts = new[] { made, team };
            while (t < total)
            {
                t += Time.unscaledDeltaTime;
                float a = t < 0.6f ? t / 0.6f : (t > total - 0.6f ? (total - t) / 0.6f : 1f);
                foreach (var tx in texts) { var c = tx.color; c.a = a; tx.color = c; }
                var lc = line.color; lc.a = a * 0.55f; line.color = lc;
                if (t > 0.4f && AnyPressed()) break;
                yield return null;
            }
            Destroy(bg.gameObject);
            splashing = false;
            if (startMenu == "test") { StartTestMode(); yield break; }
            if (startMenu == "settings") { settingsBack = ShowMain; ShowSettings(false); yield break; }
            ShowMain();
        }

        // ---------------------------------------------------------------- 畫面建構
        MenuScreen Build(Func<string> titleFn, Func<string> subFn, Item[] items, Action onBack)
        {
            var s = new MenuScreen { TitleFn = titleFn, OnBack = onBack };
            var go = new GameObject("Screen", typeof(RectTransform));
            go.transform.SetParent(root, false);
            UiKit.Stretch(go.GetComponent<RectTransform>());
            s.Go = go;
            var rt = go.transform;

            // 左側面板
            var panel = UiKit.Img("Panel", rt, UiTheme.Panel);
            UiKit.PlaceTL(panel.rectTransform, 0, 0, 760, 1080);
            var edge = UiKit.Img("Edge", rt, UiTheme.Line);
            UiKit.PlaceTL(edge.rectTransform, 760, 0, 2, 1080);

            // 標題區
            var small = UiKit.Label("Tag", rt, "FTC 9427", 26, UiTheme.Accent, TextAnchor.UpperLeft);
            UiKit.PlaceTL(small.rectTransform, 90, 90, 600, 40);
            s.Title = UiKit.Label("Title", rt, titleFn(), 64, UiTheme.Text, TextAnchor.UpperLeft);
            s.Title.fontStyle = FontStyle.Bold;
            UiKit.PlaceTL(s.Title.rectTransform, 90, 130, 640, 90);
            var sub = UiKit.Label("Sub", rt, subFn != null ? subFn() : "", 28, UiTheme.TextDim, TextAnchor.UpperLeft);
            UiKit.PlaceTL(sub.rectTransform, 92, 225, 640, 40);
            if (subFn != null) s.Refreshers.Add(() => sub.text = subFn());
            var hr = UiKit.Img("Hr", rt, UiTheme.Line);
            UiKit.PlaceTL(hr.rectTransform, 90, 290, 580, 2);

            // 按鈕
            float y = 330f;
            float step = Mathf.Min(92f, (990f - 330f) / Mathf.Max(1, items.Length));
            float bh = Mathf.Min(78f, step - 10f);
            foreach (var it in items)
            {
                var b = new UiButton { TextFn = it.Text, OnClick = it.Click, Enabled = it.Enabled };
                b.Bg = UiKit.Img("Btn", rt, new Color(1, 1, 1, 0.04f));
                b.Rt = b.Bg.rectTransform;
                UiKit.PlaceTL(b.Rt, 90, y, 580, bh);
                b.Bar = UiKit.Img("Bar", b.Rt, UiTheme.Accent);
                UiKit.PlaceTL(b.Bar.rectTransform, 0, 0, 6, bh);
                b.Label = UiKit.Label("Text", b.Rt, it.Text(), 34, UiTheme.TextDim, TextAnchor.MiddleLeft);
                b.Label.resizeTextForBestFit = true;   // 長標籤自動縮小,不超出按鈕
                b.Label.resizeTextMinSize = 18; b.Label.resizeTextMaxSize = 34;
                UiKit.PlaceTL(b.Label.rectTransform, 34, 0, 540, bh);
                s.Buttons.Add(b);
                y += step;
            }

            // 提示列
            var hint = UiKit.Label("Hint", rt, Loc.T("hint.nav"), 22, UiTheme.TextDim, TextAnchor.UpperLeft);
            UiKit.PlaceTL(hint.rectTransform, 90, 1010, 640, 30);

            // 右下角浮水印
            var wm = UiKit.Label("Watermark", rt, "FTC 9427  ·  MADE IN UNITY", 22, new Color(1, 1, 1, 0.25f), TextAnchor.LowerRight);
            UiKit.PlaceTL(wm.rectTransform, 1300, 1020, 580, 30);

            go.SetActive(false);
            return s;
        }

        void Show(MenuScreen s, bool game)
        {
            if (cur != null) Destroy(cur.Go);   // 每次重建畫面:舊的刪掉,不累積
            cur = s;
            dim.color = game ? new Color(0, 0, 0, 0.55f) : new Color(0, 0, 0, 0);
            s.Go.SetActive(true);
            menuVisible = true;
            justOpened = true;
            s.Sel = 0;
            for (int i = 0; i < s.Buttons.Count; i++) if (s.Buttons[i].Enabled) { s.Sel = i; break; }
            RefreshScreen();
        }

        void RefreshScreen()
        {
            if (cur == null) return;
            cur.Title.text = cur.TitleFn();
            foreach (var r in cur.Refreshers) r();
            for (int i = 0; i < cur.Buttons.Count; i++) cur.Buttons[i].Refresh(i == cur.Sel);
        }

        void Hide()
        {
            if (cur != null) Destroy(cur.Go);
            cur = null;
            menuVisible = false;
            LastCloseFrame = Time.frameCount;
            dim.color = new Color(0, 0, 0, 0);
        }

        // ---------------------------------------------------------------- 各畫面
        void ShowMain()
        {
            var s = Build(() => Loc.T("app.title"), () => Loc.T("app.sub"), new[]
            {
                new Item(() => Loc.T("menu.test"),     StartTestMode),
                new Item(() => Loc.T("menu.settings"), () => { settingsBack = ShowMain; ShowSettings(false); }),
                new Item(() => Loc.T("menu.quit"),     Application.Quit),
            }, null);
            Show(s, false);
        }

        static string SourceLabel(GamepadSource src)
        {
            string s = Loc.T("src." + src);
            var effective = src == GamepadSource.SameAsGamepad1 ? SettingsStore.Gamepad1Source : src;
            if (effective == GamepadSource.Pad1 && !TestModeSession.FallbackPadSource.IsConnected(0)) s += Loc.T("src.fallback");
            if (effective == GamepadSource.Pad2 && !TestModeSession.FallbackPadSource.IsConnected(1)) s += Loc.T("src.fallback");
            return s;
        }

        // 設定改了手把來源 → 測試模式中的 InputRouter 立刻跟著換
        static void ApplySourcesToSession()
        {
            if (TestModeSession.Router == null) return;
            TestModeSession.Router.Gamepad1Source = SettingsStore.Gamepad1Source;
            TestModeSession.Router.Gamepad2Source = SettingsStore.Gamepad2Source;
        }

        void ShowSettings(bool game)
        {
            var s = Build(() => Loc.T("set.title"), null, new[]
            {
                new Item(() => Loc.T("set.g1") + ":  " + SourceLabel(SettingsStore.Gamepad1Source), () =>
                {
                    SettingsStore.Gamepad1Source = SettingsStore.Next(SettingsStore.Gamepad1Source, SettingsStore.Gamepad1Options);
                    ApplySourcesToSession();
                }),
                new Item(() => Loc.T("set.g2") + ":  " + SourceLabel(SettingsStore.Gamepad2Source), () =>
                {
                    SettingsStore.Gamepad2Source = SettingsStore.Next(SettingsStore.Gamepad2Source, SettingsStore.Gamepad2Options);
                    ApplySourcesToSession();
                }),
                new Item(() => Loc.T("set.fps") + ":  " + SettingsStore.FpsOptions[SettingsStore.FpsIndex], () =>
                {
                    SettingsStore.FpsIndex = (SettingsStore.FpsIndex + 1) % SettingsStore.FpsOptions.Length;
                    SettingsStore.Apply();
                }),
                new Item(() => Loc.T("set.rscale") + ":  " + Mathf.RoundToInt(SettingsStore.RenderScale * 100f) + "%", () =>
                {
                    SettingsStore.RenderScaleIndex = (SettingsStore.RenderScaleIndex + 1) % SettingsStore.RenderScales.Length;
                }),
                new Item(() => Loc.T("set.shadow") + ":  " + Loc.T(SettingsStore.Shadows ? "on" : "off"), () =>
                {
                    SettingsStore.Shadows = !SettingsStore.Shadows; SettingsStore.Apply();
                }),
                new Item(() => Loc.T("set.vsync") + ":  " + Loc.T(SettingsStore.VSync ? "on" : "off"), () =>
                {
                    SettingsStore.VSync = !SettingsStore.VSync; SettingsStore.Apply();
                }),
                new Item(() => Loc.T("set.full") + ":  " + Loc.T(SettingsStore.Fullscreen ? "on" : "off"), () =>
                {
                    SettingsStore.Fullscreen = !SettingsStore.Fullscreen; SettingsStore.Apply();
                }),
                new Item(() => Loc.T("menu.back"), () => settingsBack?.Invoke()),
            }, () => settingsBack?.Invoke());
            Show(s, game);
        }

        public void ShowPause()
        {
            var s = Build(() => Loc.T("pause.title"), null, new[]
            {
                new Item(() => Loc.T("pause.resume"),      Resume),
                new Item(() => Loc.T("pause.resetRobot"),  () => { TestModeSession.ResetRobot(); Resume(); }),
                new Item(() => Loc.T("pause.resetPieces"), () => { TestModeSession.ResetPieces(); Resume(); }),
                new Item(() => Loc.T("pause.pieces") + ":  " + Loc.T(TestModeSession.PiecesEnabled ? "on" : "off"), () =>
                {
                    TestModeSession.PiecesEnabled = !TestModeSession.PiecesEnabled;
                    TestModeSession.ResetPieces();
                }),
                new Item(() => Loc.T("menu.settings"),     () => { settingsBack = ShowPause; ShowSettings(true); }),
                new Item(() => Loc.T("pause.menu"),        BackToMain),
            }, Resume);
            TestModeSession.Paused = true;
            Show(s, true);
        }

        // ---------------------------------------------------------------- 流程
        void StartTestMode()
        {
            Hide();
            TestModeSession.Begin();
        }

        void Resume()
        {
            TestModeSession.Paused = false;
            Hide();
        }

        void BackToMain()
        {
            TestModeSession.Paused = false;
            TestModeSession.End();
            // 回到選單背景:球回開場擺放(不含預載)
            GamePieceManager.ResetToMatchStart(false);
            ShowMain();
        }

        // ---------------------------------------------------------------- 輸入
        void Update()
        {
            if (splashing || !menuVisible || cur == null) return;
            if (justOpened) { justOpened = false; return; }

            var kb = Keyboard.current;
            var mouse = Mouse.current;

            // 滑鼠 hover / 點擊
            if (mouse != null)
            {
                Vector2 mp = mouse.position.ReadValue();
                bool moved = mouse.delta.ReadValue().sqrMagnitude > 0f;
                for (int i = 0; i < cur.Buttons.Count; i++)
                {
                    var b = cur.Buttons[i];
                    if (b.Enabled && RectTransformUtility.RectangleContainsScreenPoint(b.Rt, mp, null))
                    {
                        if (cur.Sel != i && moved) { cur.Sel = i; RefreshScreen(); }
                        if (mouse.leftButton.wasPressedThisFrame) { cur.Sel = i; Activate(b); return; }
                    }
                }
            }

            // 上/下:鍵盤單次按下;手把左搖桿 / 十字鍵(過門檻才算一次)
            int move = 0;
            if (kb != null)
            {
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) move = -1;
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) move = 1;
            }
            float ax = 0f;
            bool confirm = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
            bool back = kb != null && kb.escapeKey.wasPressedThisFrame;
            foreach (var p in Gamepad.all)
            {
                ax += p.leftStick.ReadValue().y + (p.dpad.up.isPressed ? 1f : 0f) - (p.dpad.down.isPressed ? 1f : 0f);
                confirm |= p.buttonSouth.wasPressedThisFrame;
                back |= p.buttonEast.wasPressedThisFrame;
            }
            if (ax > 0.6f && prevAxis <= 0.6f) move = -1;
            if (ax < -0.6f && prevAxis >= -0.6f) move = 1;
            prevAxis = ax;
            if (move != 0 && cur.Buttons.Count > 0)
            {
                int n = cur.Buttons.Count, i = cur.Sel;
                for (int k = 0; k < n; k++)
                {
                    i = (i + move + n) % n;
                    if (cur.Buttons[i].Enabled) break;
                }
                cur.Sel = i; RefreshScreen();
            }

            if (confirm && cur.Sel >= 0 && cur.Sel < cur.Buttons.Count) { Activate(cur.Buttons[cur.Sel]); return; }
            if (back) cur.OnBack?.Invoke();
        }

        void Activate(UiButton b)
        {
            if (!b.Enabled) return;
            var before = cur;
            b.OnClick?.Invoke();
            if (cur == before) RefreshScreen();   // 換了畫面的話新畫面已經 Refresh 過
        }
    }
}

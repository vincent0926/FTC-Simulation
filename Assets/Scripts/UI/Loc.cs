using System.Collections.Generic;

namespace FtcSim
{
    // 介面文字:Loc.T("key")(自 FRC 版 Loc.cs 移植)。本專案介面一律繁體中文,所以只留中文一欄、拿掉語言切換;
    // 之後要加語言時把值改回 string[] 並恢復 Lang 即可。找不到的 key 直接回傳 key(看得出漏翻)。
    public static class Loc
    {
        static readonly Dictionary<string, string> D = new Dictionary<string, string>
        {
            { "app.title",      "FTC 9427 模擬器" },
            { "app.sub",        "BIOBUZZ 2026–27  ·  內建麥克納姆車" },
            { "menu.test",      "測試模式" },
            { "menu.settings",  "設定" },
            { "menu.quit",      "離開" },
            { "menu.back",      "返回" },
            { "set.title",      "設定" },
            { "set.g1",         "gamepad1 來源" },
            { "set.g2",         "gamepad2 來源" },
            { "set.fps",        "FPS 上限" },
            { "set.vsync",      "垂直同步" },
            { "set.full",       "全螢幕" },
            { "set.shadow",     "陰影" },
            { "set.rscale",     "畫質(渲染比例)" },
            { "src.Pad1",       "第一支手把" },
            { "src.Pad2",       "第二支手把" },
            { "src.Keyboard",   "鍵盤" },
            { "src.SameAsGamepad1", "同 gamepad1" },
            { "src.fallback",   "(未連接 → 鍵盤)" },
            { "on",             "開" },
            { "off",            "關" },
            { "pause.title",    "暫停" },
            { "pause.resume",   "繼續" },
            { "pause.resetRobot", "重置機器人" },
            { "pause.resetPieces", "重置球" },
            { "pause.pieces",   "遊戲物件" },
            { "pause.menu",     "回到主畫面" },
            { "hint.nav",       "↑↓ 選擇    Enter / A 確認    Esc / B 返回" },
            { "splash.made",    "MADE IN UNITY" },
            { "hud.title",      "測試模式" },
            { "hud.power",      "四輪功率" },
            { "hud.speed",      "車速" },
            { "hud.heading",    "朝向" },
            { "hud.pieces",     "場上球數" },
            { "hud.slip",       "打滑" },
            { "hud.wheelRpm",   "輪速 rpm" },
            { "hud.pos",        "位置" },
            { "hud.camera",     "視角" },
            { "hud.physwarn",   "physics.json 警告(使用預設值):" },
            { "hud.help",       "左搖桿 / WASD 移動    右搖桿 / ←→ 旋轉    back / Backspace 重置機器人    Esc / start 暫停    V 切換視角" },
            { "hud.help.program", "隊上程式模式：手把交給 OpMode    Esc 暫停    V 切換視角    (用右側 Driver Station 面板操作)" },
            { "cam.chase",      "跟隨" },
            { "cam.driver",     "駕駛站" },
            { "cam.top",        "正上方" },
            { "cam.overview",   "俯瞰" },
        };

        public static string T(string key) => D.TryGetValue(key, out var v) ? v : key;
    }
}

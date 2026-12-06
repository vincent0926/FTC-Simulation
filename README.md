# FTC31256Simulator

FTC 31256 自己做的 Windows 桌面模擬器，用 Unity 做出 2026–27 賽季 **BIOBUZZ** 的場地、球和 HIVE 物理，有兩個用途：

1. **練開車**：沒有實體機器人或場地時，用 REV 手把（或鍵盤）在接近真實的場地上練操作。
2. **在家測程式**（階段 2 起）：把隊上 Android Studio 寫的 TeamCode 直接丟進來跑，**程式碼不用為了模擬器改任何一行**。

## 下載

**[⬇ 下載 v0.1.0（Windows 64 位元，約 50 MB）](https://github.com/vincent0926/FTC-Simulation/releases/download/v0.1.0/FTC-Sim-win64-v0.1.0.zip)**

所有版本：[Releases 頁面](https://github.com/vincent0926/FTC-Simulation/releases)

1. 解壓**整個** `FTC-Sim` 資料夾（不要只拿出 exe）。
2. 執行 `FTC-Sim.exe`，不用安裝、不用網路。
3. 詳細操作看資料夾裡的 `使用說明.txt`。

> v0.3.0 是**階段 3 試用版**：除了階段 2 的「跑隊上的 Java 程式」，可以匯入機器人 GLB 模型、在設定頁把零件對應到馬達／伺服名稱，並且吸球、發射進 CELL（內附參考機器人和範例 OpMode）。需要本機裝 JDK 24 以上；還沒有比賽計時和計分。隊上自己的 Onshape 模型要等畫好之後才能驗收。

## 目前功能（v0.1.0）

| 功能 | 內容 |
|---|---|
| BIOBUZZ 場地 | 依競賽手冊 TU11 與官方場地 CAD：144 × 144 in 場地、場地牆、中央 HIVE 支架、4 個 FLOWER、GARDEN、LOADING ZONE、聯盟區 |
| 遊戲物件 | POLLEN（黃色 7.1 cm）× 40、NECTAR（紅、藍 9.1 cm）各 8，照手冊的開場擺放；球會滾、會彈、會被車推動 |
| HIVE | 雙穩態翻轉加阻尼，球放多了會翻；照手冊 10.5.1 判定 HIVE TIP |
| 內建麥克納姆車 | 四顆馬達的 DC 馬達模型（扭矩隨轉速下降、電池 12.5 V），有麥克納姆運動學、輪胎摩擦與打滑；從紅方起始位置出發，預載 4 顆 POLLEN |
| 測試模式 | 不限時間自由開；暫停選單可重置機器人或重置球 |
| 手把 | FTC Gamepad 格式（gamepad1／gamepad2），支援 REV、Logitech 等 USB 手把（D 模式、X 模式）；沒接手把時自動改用鍵盤 |
| 視角 | 跟隨、駕駛站、正上方、俯瞰四種（按 V 切換） |
| HUD | 四輪功率、車速、朝向、位置、場上球數、是否打滑 |
| 可調物理參數 | 球質量、彈性、摩擦、HIVE 翻倒門檻、地墊摩擦等放在 `FTC-Sim_Data\StreamingAssets\physics.json`，用記事本改完重開就生效；格式錯誤時會在 HUD 警告並改用預設值 |

### 操作

| 動作 | 手把 | 鍵盤 |
|---|---|---|
| 前後左右移動 | 左搖桿 | W A S D |
| 旋轉 | 右搖桿左右 | ← → |
| 重置機器人 | back | Backspace |
| 暫停選單 | start | Esc |
| 切換視角 | — | V |

### 已知限制

- 物理參數是**估計值**，還沒用實物校正（球質量、HIVE 翻倒門檻、地墊摩擦），試用時特別想知道跟實際比起來準不準。
- 需要本機安裝**完整 JDK 24 以上**（不是只有 JRE）；Pedro Pathing 的 OpMode 可以編譯，但要到階段 5 才能跑。沒有比賽計時、計分和自動階段。
- 輪子編碼器由車身速度推算，打滑時不會反映輪子空轉。

## 開發路線

| 階段 | 內容 | 狀態 |
|---|---|---|
| 1 可以開的車 | 場地與碰撞、球物理、HIVE、內建麥克納姆車、測試模式 | ✅ v0.1.0 試用中 |
| 2 跑真的程式 | 假 FTC SDK 12.0.0、javac 編譯、OpMode 生命週期、Driver Station 面板、Telemetry、編碼器、IMU、FTCLib | ✅ v0.2.0 試用中 |
| 3 機器人匯入 | 匯入 Onshape 匯出的 GLB、把零件對應到馬達名稱、吸球／存球／發射、壓縮量查表、參考機器人 | ✅ v0.3.0 試用中（參考機器人通過；隊上模型待畫好後驗收） |
| 4 比賽模式 | AUTO 30 s → 轉換 8 s → TELEOP 2:00、HIVE TIP、FLOWER、GARDEN、自動計分 | ⏳ |
| 5 自動階段工具 | Pedro Pathing 定位器（Pinpoint、OctoQuad、死輪）與 tuning 調參程式、AprilTag | ⏳ |
| 發佈 | 附 JDK 與函式庫的離線 zip，沒裝 JDK、沒網路的電腦也能跑 OpMode | ⏳ |

完整設計：[`docs/specs/2026-11-27-ftc-simulator-design.md`](docs/specs/2026-11-27-ftc-simulator-design.md)

## 回報問題

到 [Issues](https://github.com/vincent0926/FTC-Simulation/issues) 開一則，寫清楚：做了什麼、預期結果、實際結果。可以的話附上記錄檔：

```
%USERPROFILE%\AppData\LocalLow\FTC9427\FTC Simulator\Player.log
```

## 開發

- Unity **6000.6.5f1**，命名空間 `FtcSim`
- 程式在 `Assets/Scripts/`：`Core`（物理與設定）、`Field`（場地）、`Game`（遊戲物件與模式）、`Input`（手把與鍵盤）、`Robot`（底盤）、`UI`（介面）、`Tests`（情境測試）
- 全部測試：`Tools/run-all-tests.ps1`
- EditMode 測試：`Unity.exe -batchmode -nographics -projectPath <ROOT> -runTests -testPlatform EditMode -testResults <ROOT>/TestResults/editmode.xml`
- 打包 Windows 版：`Unity.exe -batchmode -nographics -quit -projectPath <ROOT> -executeMethod BuildTool.BuildWindows` → `Build/FTC-Sim/FTC-Sim.exe`
- 情境測試：`FTC-Sim.exe -batchmode -nographics -<testname>`（`fieldtest`、`balltest`、`hivetest`、`drivetest`、`soaktest`），結果寫到 `TestResults/<testname>.json`

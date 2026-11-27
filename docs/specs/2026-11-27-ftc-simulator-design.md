# FTC 模擬器（BIOBUZZ 2026–27）設計文件

> 日期：2026-11-27　狀態：草稿，待使用者核准
> 標「〔我的決定〕」的是設計者自行決定、使用者尚未明確同意的部分，可以推翻。

## 1. 目的

- **在家測程式**：不用實體機器人，就能直接執行隊上在 Android Studio 寫的 FTC SDK Java OpMode，看程式邏輯對不對。
- **練開車**：FTC 隊員沒有實體機器人時，也能用手把在接近真實的場地上練操作。

成功的樣子：把隊上 TeamCode 資料夾指給模擬器 → 選 OpMode → INIT → START → 用 REV 手把開車、吸球、發射，球照物理飛進 CELL、HIVE 翻倒、自動計分。程式碼**不用為了模擬器修改**。

## 2. 目標、非目標、反目標

**目標**
- 原封不動執行 FTC SDK 12.0.0 的 OpMode（`OpMode`、`LinearOpMode`，以及 FTCLib 的 `CommandOpMode`）
- 支援隊上會用到的函式庫：FTCLib 2.1.1、Pedro Pathing（`com.pedropathing:revhub:3.0.2`、`com.pedropathing:tuning:1.0.0`）
- **Pedro 的調參程式要能在模擬器裡跑**（使用者確認），調出來的數字要有參考價值
- **隊友也會用**：發佈版要能在沒有 JDK、沒有網路的電腦上直接用
- 匯入 Onshape 匯出的機器人 GLB，在模擬器裡把零件對應到程式的馬達名稱
- BIOBUZZ 場地、POLLEN / NECTAR 球的真實物理、HIVE 翻倒、自動計分
- 兩種模式：**測試模式**（無限時間）、**比賽模式**（AUTO 30 s → 轉換 8 s → TELEOP 2:00）

**非目標（這一版不做）**
- 場上其他機器人（隊友、對手、AI）。比賽模式只有自己一台
- 機器人**內部**的球路物理（見 §5.3 做法 B）
- 真的渲染相機畫面再跑 AprilTag 辨識
- 讀取 Onshape 的配合（mate）資訊、Onshape API 金鑰流程
- REV Blocks、OnBot Java

**反目標（做到了也算失敗）**
- 為了能在模擬器跑，要求隊員改程式碼或加模擬專用的 if 判斷
- 編譯失敗或程式丟例外時，模擬器卡死、閃退，或只說「失敗」不給錯誤訊息
- 改 FTC 模擬器時弄壞現有的 FRC 9427 模擬器

## 3. 限制與已知條件

- **平台**：Windows 桌面。使用者（開發機）已有 Unity **6000.6.5f1**、JDK **26**、Node 24，沒有 .NET SDK
- **發佈**：隊友電腦不一定有 JDK 或網路。發佈 zip 內**附帶 JDK（含 javac）**，以及 FTCLib、Pedro（revhub、tuning）的 jar，解壓即用、不需連網。javac 以 FTC SDK 相容的 Java 版本為目標（`--release`）
- **機器人模型**：隊上 Onshape 模型**還在畫**。階段 3 先用自建的參考機器人（GLB，零件分開，含麥克納姆輪、吸球滾輪、飛輪）開發與測試，隊上模型完成後再用它驗收
- **手把**：REV USB 手把（PS4 相容）**只有一支**
- **隊上程式**（參考：`Downloads\FtcRobotController-master (2)`，目前不完整、編譯不過，使用者說「先不管那份程式」）：
  - 底盤：麥克納姆，FTCLib `Motor` + `MecanumDrive.driveFieldCentric`，`RawPower` 模式，`BRAKE`
  - 硬體名稱：`frontLeft` `frontRight` `backLeft` `backRight`（馬達）、`imu`（`IMU` + `RevHubOrientationOnRobot`）、`intake`（馬達）、`flywheel`（馬達＋編碼器，28 tick/rev，用 RPS 判斷達速）、`compression`（180° 伺服，調整壓縮量）、`feeder`（馬達）
  - 用 `gamepad1`（駕駛）和 `gamepad2`（操作手），透過 FTCLib `GamepadEx`
  - Pedro 尚未設定（`create()` 回傳 null），定位器未選；目前沒有用相機
- **比賽規則**來源：BIOBUZZ Competition Manual **TU11**（`ftc-resources.firstinspires.org/ftc/game/manual`）。重點：
  - 場地 144 × 144 in，36 塊地墊 24 × 24 × 0.59 in
  - HIVE 支架在場地中央：底寬 49.46 in、深 38.95 in，樞軸高 43.95 in；紅藍各一 HIVE，每個 HIVE 兩個 CELL 相距約 18.8 in，**雙穩態**，有阻尼器；CELL 開口約 20 × 14 in、深 12 in
  - FLOWER × 4，掛在場邊牆：上開口直徑約 4 in、高 21.5 in；底部取球口約 3.55 in 高；計分範圍在上環與中環之間
  - POLLEN：黃色 7.1 cm 聚乙烯球 × 40；NECTAR：紅、藍 9.1 cm × 各 8
  - 初始擺放：每個 FLOWER 4 顆 POLLEN、每個 GARDEN 4 顆、每台機器人預載 4 顆；每個朝上 CELL 3 顆同色 NECTAR；每個聯盟區 5 顆 NECTAR
  - 每次 HIVE TIP 可放入一顆聯盟區的 NECTAR；剩 60 秒時可放入全部剩餘 NECTAR；FLOWER 計分在剩 60 秒時開放
  - AprilTag 36h11、3.25 in，ID 30–45，四個一組貼在 CELL 底部朝下
  - 分數（表 10-2）：LEAVE 3（AUTO）、PARK 5/5、HIVE TIP 20/20、CELL 內剩餘球 2、Bottom NECTAR Bonus 5，其餘 FLOWER / GARDEN 分值見手冊表 10-2
  - 官方場地 3D CAD 在 FIRST「Playing Field Resources」頁面（下載前需經使用者同意）

## 4. 做法比較（已選定 C）

| 做法 | 內容 | 取捨 |
|---|---|---|
| A | 全部 Java（jMonkeyEngine 等）桌面程式 | 跑 OpMode 最直接；3D、UI、物理工具舊，GLB 與介面難做好 |
| B | Java 跑程式＋網頁（Three.js + Rapier） | 開發快、容易自動測試；畫面與物理不如遊戲引擎 |
| **C（選定）** | **Unity 畫面與物理＋Java 跑程式** | 畫面與物理最好；工具鏈重。因為隊上已有成熟的 FRC 9427 Unity 模擬器可沿用（含命令列自動測試），缺點大幅降低 |

**與 FRC 模擬器的關係（使用者選定）**：開**新的 Unity 專案**，從 `Downloads\FRC9427-SimApp-unity-sim` **複製**可用部分再改成 FTC。兩個專案互不相依。

可沿用（複製後修改）：`MenuSystem` / `UiKit` / `Loc` / `SettingsStore` / `NativeDialogs`、`CameraRig`、`Pad` / `RobotInput`、`Fuel`（球物理）、`GameSession` / `ScoreManager` / `MatchAudio` / `SimHud`、`RobotModels`（GLB 載入）、`SuperSample` 等效能設定、`BuildTool`、`UpdateCheck` + `publish-release.ps1`、`Tools/step2glb`、`-batchmode` 自動測試的架構。
要重寫：場地（`FieldBuilder`）、計分規則、底盤（麥克納姆取代 swerve/坦克）、程式橋接（取代 `HalSim` / `NtSim` / `SimAgent`）。
FRC 專案的經驗要沿用：**馬達物理放在機器人 JVM 同進程積分**以避開網路延遲（FRC 版 `SimAgent` 的做法）；路徑含中文或在 OneDrive 時，先複製到純英文工作路徑再編譯。

## 5. 設計

### 5.1 整體架構

```
隊上 TeamCode（.java 原始檔，未修改）
   │  模擬器用「假 FTC SDK」+ 原版 FTCLib / Pedro 的 classes 編譯
   ▼
Java 機器人程序（模擬 Control Hub）
   · 假 SDK：HardwareMap、DcMotor(Ex)、Servo、CRServo、IMU、VoltageSensor、Gamepad、Telemetry、OpMode / LinearOpMode、@TeleOp / @Autonomous 掃描
   · OpMode 生命週期：init → init_loop → start → loop → stop（LinearOpMode 用執行緒）
   · 馬達物理在此同進程積分
   │  本機 TCP（127.0.0.1）
   ▼
Unity（畫面、剛體物理、球、場地、計分、手把、UI）
```

- **假 FTC SDK**：一組純 JVM 的 jar，**套件與類別名稱和真的 SDK 12.0.0 完全一樣**（`com.qualcomm.robotcore.*`、`org.firstinspires.ftc.robotcore.*`、`com.qualcomm.hardware.rev.*` 等），只實作 FTCLib、Pedro（含 tuning）與隊上程式實際呼叫到的 API。缺的 API：TeamCode 的部分在編譯時失敗；FTCLib / Pedro 等預先編好的 jar，在**載入時（按 INIT 之前）掃描 bytecode**，清楚列出缺哪個類別/方法〔我的決定〕。不能執行到一半才爆。
- **FTCLib、Pedro**：使用原版 artifact（AAR 取出 classes.jar），在假 SDK 上連結。若它們用到 `android.*`，假 SDK 提供最小替身。
- **編譯**：模擬器呼叫 JDK 的 `javac` 編譯 TeamCode（不用 Gradle、不用 Android SDK）〔我的決定：較輕量、較快；若遇到 FTCLib/Pedro 相依問題無法解，退回呼叫專案自己的 Gradle〕。編譯錯誤要在模擬器畫面上顯示檔名、行號、訊息。
- **程式丟例外**：像真的 Driver Station 一樣停止 OpMode，畫面顯示例外與 stack trace，模擬器本身不受影響。

### 5.2 Driver Station 畫面

模擬器內建一個仿 Driver Station 的面板：
- OpMode 清單（依 `@TeleOp` / `@Autonomous` 的 `name`、`group` 分類），選擇 → INIT → START → STOP
- 選 Autonomous 時有 30 秒計時器（同真實 DS 的 timer 選項）；`preselectTeleOp` 支援〔我的決定〕
- Telemetry 顯示區
- 手把分配：`gamepad1`、`gamepad2` 各自選來源：REV 手把 / 第二支手把 / 鍵盤 / **同 gamepad1**。**預設 gamepad2 = 同 gamepad1**（隊上目前的按鍵配置駕駛與操作手沒有重疊）

### 5.3 機器人模型與機構

**匯入**：Onshape 組合件 → 匯出 **GLB/glTF**（零件保持分開）。也支援 STEP，用沿用的 `step2glb` 轉〔我的決定〕。

**機器人設定頁**：點選 3D 預覽中的零件並指定：
- 角色：麥克納姆輪（指定哪個角）、吸球滾輪、飛輪、送球、伺服機構、純外觀
- 對應的硬體名稱（如 `intake`）、馬達型號（goBILDA 5203 各轉速、REV HD Hex、Core Hex 等）、齒輪比、正反轉
- 吸球口位置與大小、發射口位置與方向、內部容量（顆數）
- 車身碰撞外框（預設由模型外框自動產生，可調）、重量
- 設定存成一個 JSON 檔，與 GLB 放在一起，下次直接載入

**球的處理：做法 B（使用者已同意）**
1. 球在地上：真實物理
2. 吸球滾輪接觸球：真實物理，滾輪轉向與速度決定吸不吸得進
3. 進入機器人：球從畫面收起，機器人記錄「目前存球：顏色序列」，超過容量吸不進
4. 送球馬達轉動且飛輪有轉 → 出球
5. 出球：依飛輪轉速、輪徑、**壓縮量**（`compression` 伺服角度）算出球速，從發射口以真實物理丟出

壓縮量 → 出球速度的關係：在機器人設定頁用**查表**輸入（伺服角度 → 出球效率），預設值〔我的決定〕為線性，隊員上機量測後填入。

飛輪是**真實馬達模型**（轉動慣量、發射時掉速），所以程式的 `atSpeed()` 判斷、掉速暫停送球都能被測到。

### 5.4 場地與物理

- 場地外觀：優先用 FIRST 官方 BIOBUZZ 場地 CAD 轉 GLB（AdvantageScope 若有 BIOBUZZ 場地 GLB 也可用）。碰撞體依手冊尺寸另建簡化形狀，逐項對照（同 FRC 版做法）
- 地墊、場邊牆、HIVE 支架、FLOWER（含上開口、底部取球口、計分範圍）
- **HIVE**：鉸鏈剛體＋雙穩態（兩個停止位＋阻尼器），CELL 內的球重量與撞擊造成翻轉，翻轉時 CELL 內的球照物理滾出。TIP 判定照手冊：從一個穩定狀態到另一個，且阻尼器接觸支架
- 球：POLLEN 7.1 cm、NECTAR 9.1 cm，質量、摩擦、彈性係數用 Gopher 聚乙烯球的實測或合理值〔我的決定：先用估計值，留在設定檔方便校正〕
- 底盤：麥克納姆輪運動學＋輪胎摩擦，馬達功率 → 輪速 → 車身速度；`BRAKE` / `FLOAT` 有差
- 物理頻率：至少 120 Hz〔我的決定：小球高速撞擊在 60 Hz 容易穿模〕

### 5.5 感測器

- **馬達編碼器**：依馬達型號的 tick/rev 回報 `getCurrentPosition()`、`getVelocity()`
- **IMU**：回報真實車身朝向，支援 `RevHubOrientationOnRobot` 與 `resetYaw()`
- **電池電壓**：固定 12.5 V，之後可選擇隨負載下降〔我的決定〕
- **Pedro 定位器與調參**（階段 5）：goBILDA Pinpoint（`GoBildaPinpointDriver`）、OctoQuad、三輪死輪、雙死輪、`LynxModule`（bulk read 等）。Pedro 的 tuning 調參程式（`TuningOpMode` / `Procedure`，如 PinpointTuner、ThreeWheelTuner、MecanumTuner、ForesightTuner）要能跑完。底盤物理要夠真實（馬達特性、輪胎打滑、車重與慣量、減速時的滑行），調出的參數趨勢才有參考價值；死輪/Pinpoint 讀數依車身真實運動算出，可加雜訊。OTOS 依需要再加
- **AprilTag**（第二階段）：假 `VisionPortal` + `AprilTagProcessor`，依相機在車上的位置/朝向、視野、距離上限，算出看得到的 tag 與位姿，透過 `getDetections()` 回傳；可加雜訊

### 5.6 兩種模式

**測試模式**
- 無時間限制；可隨時重置機器人位置、重置所有球、暫停
- 可選擇是否擺放遊戲物件
- 顯示 Telemetry、各馬達功率/轉速、存球狀態

**比賽模式**
- 單一機器人，選紅或藍聯盟、起始位置
- 流程照手冊：選 OpMode → INIT → AUTO 30 s → 轉換 8 s → TELEOP 2:00，含音效提示（表 9-1）
- AUTO 期間手把輸入無效；Autonomous 跑完自動切換到 preselect 的 TeleOp 或讓使用者選
- 計分：LEAVE、PARK、HIVE TIP、CELL 內剩餘球、FLOWER（含擁有權、Bottom NECTAR Bonus）、GARDEN；即時分數＋賽後明細
- **人類玩家放 NECTAR**：〔我的決定〕自動化。每次 HIVE TIP 自動在己方 LOADING ZONE 放入一顆 NECTAR；剩 60 秒時放入全部剩餘的
- 違規判罰不做（只做計分）

## 6. 分期

| 階段 | 內容 | 完成標準 |
|---|---|---|
| 1 可以開的車 | 新 Unity 專案、複製沿用模組、BIOBUZZ 場地與碰撞、球物理、內建麥克納姆（不跑程式，手把直接開）、測試模式 | 手把能開車撞球、球物理穩定（沿用 FRC 版的 `-balltest`、`-soaktest` 類測試） |
| 2 跑真的程式 | 假 FTC SDK、javac 編譯、OpMode 生命週期、Driver Station 面板、Telemetry、編碼器、IMU、FTCLib | 一份用 FTCLib CommandOpMode 寫的麥克納姆 TeleOp 範例不改一行就能開 |
| 3 機器人匯入 | GLB 匯入、機器人設定頁、吸球/存球/發射（做法 B）、壓縮量查表、自建參考機器人 | 參考機器人能吸球、發射進 CELL；隊上 Onshape 模型完成後再驗收一次 |
| 4 比賽模式 | 計時、HIVE 翻倒、FLOWER、GARDEN、LEAVE/PARK、NECTAR 自動放入、計分 | 完整跑一場並得到正確分數 |
| 5 自動階段工具 | Pedro 定位器（Pinpoint、OctoQuad、雙/三輪死輪）、LynxModule、Pedro tuning 調參程式、假 AprilTag | 調參程式能跑完且結果接近模擬器設定的真實值；Pedro 範例路徑能跑；`getDetections()` 回傳合理值 |
| 發佈 | 附 JDK 與函式庫的離線 zip、差異更新 | 在沒裝 JDK、沒連網的電腦解壓即可跑 OpMode |

每個階段完成後交給使用者試用，再進下一階段。實作時把互相獨立的部分**分給多個 agent 同時進行**（例如階段 1 的場地、球物理、UI 移植；階段 2 的假 SDK 與 Unity 端連線）。

## 7. 留給實作者決定

- Java ↔ Unity 的傳輸格式與頻率（以低延遲為準；馬達物理在 JVM 同進程）
- 假 SDK 的實作範圍細節（以 FTCLib 2.1.1、Pedro 3.0.2、SDK 範例 OpMode 實際用到的 API 為準）
- Unity 端的程式結構、資料夾配置
- 測試用的範例 TeamCode（隊上那份目前編譯不過，不能當測試基準）
- 參考機器人的外型與尺寸（符合 FTC 尺寸限制即可）
- 底盤物理由 Unity 或 JVM 負責的分工
- 自動測試的項目（沿用 FRC 版的 `-batchmode` 命令列模式）

## 8. 待確認

- 新專案的存放位置與名稱
- 官方場地 CAD 的下載（需使用者同意）

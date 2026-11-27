# FTC 模擬器 階段 1「可以開的車」實作計畫

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 建立新的 Unity 專案，有 BIOBUZZ 場地、POLLEN / NECTAR 球物理、會翻倒的 HIVE，用手把或鍵盤直接開一台內建麥克納姆車（還不跑 Java 程式），提供無限時間的測試模式。

**Architecture:** 新 Unity 6 專案（命名空間 `FtcSim`），從 FRC 9427 模擬器複製選單、相機、球物理、效能設定、打包工具後改寫。純邏輯（場地常數、麥克納姆運動學、馬達模型、手把對應、TIP 判定）放在不依賴 UnityEngine 執行期行為的類別，用 Unity Test Framework 的 EditMode 測試；場景行為用 FRC 版的 `-batchmode` 情境測試模式驗證（寫結果檔，失敗時結束碼非 0）。

**Tech Stack:** Unity 6000.6.5f1、C#、PhysX、`com.unity.cloud.gltfast` 6.20.0、`com.unity.inputsystem`、`com.unity.test-framework`、Node 24 + `Tools/step2glb`（occt-import-js）

**Spec:** `docs/specs/2026-11-27-ftc-simulator-design.md`

## Global Constraints

- Unity 版本 **6000.6.5f1**；Unity 執行檔 `C:/Program Files/Unity/Hub/Editor/6000.6.5f1/Editor/Unity.exe`
- 來源專案（只讀、不可修改）：`C:\Users\vince\Downloads\FRC9427-SimApp-unity-sim\FRC9427-SimApp-unity-sim`，以下簡稱 `FRC/`
- 新專案根目錄以下簡稱 `ROOT/`（實際位置由使用者決定），獨立 git repo
- 命名空間 `FtcSim`；產品名 `FTC Simulator`；輸出 `Build/FTC-Sim/FTC-Sim.exe`
- 內部單位一律 SI（m、kg、s、rad）；手冊的英吋值用 `FieldSpec.In(x)` 換算
- 場地座標：原點 = 場地中心、地墊上表面 y=0；**+Z 遠離觀眾**、**+X 朝觀眾的右手邊**（紅方聯盟區在 −X，手冊 9.5「紅方在觀眾左手邊」）
- 機器人座標（給 FTC/Pedro 一致）：+x 前、+y 左、逆時針為正
- 物理 `Time.fixedDeltaTime = 1/120`
- 所有使用者看得到的文字為**繁體中文**，沿用 FRC 版 `Loc` 機制
- 手冊數值以 **BIOBUZZ Competition Manual TU11** 為準；估計值一律放在 `ROOT/Assets/StreamingAssets/physics.json`，程式內不寫死
- 下載官方場地 CAD **必須先取得使用者明確同意**（任務 4）
- 情境測試：`Unity.exe -batchmode -nographics -projectPath ROOT -<testname>`，結果寫 `ROOT/TestResults/<testname>.json`，通過 `Application.Quit(0)`、失敗 `Application.Quit(1)`
- EditMode 測試：`Unity.exe -batchmode -nographics -projectPath ROOT -runTests -testPlatform EditMode -testResults ROOT/TestResults/editmode.xml`

## Review Focus

1. **REV 手把不是 XInput**：REV USB 手把在 D 模式下 FRC 版的 XInput 讀不到 → 必須用 Input System 的 `Gamepad.all`（支援 DualShock/HID）；沒接手把時鍵盤照常可用、不報錯。測試：任務 6 `NoGamepad_KeyboardStillWorks`
2. **手把中途拔掉/插上**：拔掉時輸入歸零、車子停下，不能維持最後一個值讓車暴衝。測試：任務 6 `Disconnect_ZeroesState`
3. **球卡在場地縫隙或穿出場外**：高速撞擊（車全速推球撞牆、HIVE 翻倒時球掉落）時球穿牆或卡進 FLOWER 結構抖動。測試：任務 5 `-balltest` 檢查「無球在場外、無球速度持續 > 0.05 m/s 抖動超過 5 s」
4. **HIVE 翻倒判定重複計數**：翻倒後回彈造成同一次 TIP 計兩次。測試：任務 3 `Bounce_DoesNotDoubleCount`
5. **physics.json 缺欄位或格式錯**：不能默默變 0（球質量 0 會讓物理爆掉）。缺欄位用內建預設並在畫面顯示警告。測試：任務 2 `MissingField_UsesDefaultAndWarns`

---

## 並行波次

| 波次 | 任務 | 可同時進行 |
|---|---|---|
| A | 1 | — |
| B | 2、3、6、7 | 是（純邏輯，互不碰檔案） |
| C | 4 → 5 | 4 先，5 需要 4 的碰撞體 |
| D | 8 | 需要 2、3、5、6、7 |
| E | 9 | 最後 |

---

### Task 1: 專案骨架

**Files:**
- Create: `ROOT/Packages/manifest.json`（以 `FRC/Packages/manifest.json` 為底，加 `com.unity.inputsystem`、`com.unity.test-framework`）
- Create: `ROOT/ProjectSettings/*`（從 `FRC/ProjectSettings` 複製；`ProjectSettings.asset` 改 productName/companyName；Active Input Handling 設 Both）
- Create: `ROOT/Assets/Editor/BuildTool.cs`（自 `FRC/Assets/Editor/BuildTool.cs`，`OutDir = "Build/FTC-Sim"`、productName `FTC Simulator`、移除 `AddInputAxes`）
- Create: `ROOT/Assets/Scripts/FtcSim.asmdef`、`ROOT/Assets/Tests/EditMode/FtcSim.Tests.EditMode.asmdef`
- Create: `ROOT/Assets/Scripts/Core/SimBootstrap.cs`（最小版：設 `fixedDeltaTime = 1/120`、燈光、相機，解析命令列參數分派情境測試）
- Create: `ROOT/Assets/Scripts/Core/ScenarioResult.cs`
- Create: `ROOT/.gitignore`（自 FRC 版）、`ROOT/README.md`
- Test: `ROOT/Assets/Tests/EditMode/SmokeTests.cs`

**Interfaces:**
- Produces: `static class ScenarioResult { static void Pass(string test, object data); static void Fail(string test, string reason, object data); }`（寫 `TestResults/<test>.json` 後 `Application.Quit(0/1)`）
- Produces: `SimBootstrap.RegisterScenario(string arg, System.Action start)`：其他任務註冊自己的 `-xxxtest`
- Produces: `static class Args { static bool Has(string flag); static string Value(string flag); }`

- [ ] **Step 1:** `git init` 於 ROOT，複製上列檔案，用 Unity 開一次專案讓它產生 `Library/`
- [ ] **Step 2: 寫 EditMode 測試** `SmokeTests.Physics_Is120Hz`：呼叫 `SimBootstrap.ConfigurePhysics()` 後 `Assert.AreEqual(1f/120f, Time.fixedDeltaTime, 1e-6)`
- [ ] **Step 3:** 執行 EditMode 測試，預期 FAIL（`ConfigurePhysics` 未定義）
- [ ] **Step 4:** 實作 `SimBootstrap.ConfigurePhysics()`、`ScenarioResult`、`Args`、`RegisterScenario`
- [ ] **Step 5:** 執行 EditMode 測試，預期 PASS；執行 `Unity.exe -batchmode -quit -projectPath ROOT -executeMethod BuildTool.BuildWindows`，預期產生 `Build/FTC-Sim/FTC-Sim.exe`
- [ ] **Step 6: Commit** `chore: Unity project skeleton for FTC simulator`

---

### Task 2: 場地常數與物理參數檔

**Files:**
- Create: `ROOT/Assets/Scripts/Core/FieldSpec.cs`
- Create: `ROOT/Assets/Scripts/Core/PhysicsConfig.cs`
- Create: `ROOT/Assets/StreamingAssets/physics.json`
- Test: `ROOT/Assets/Tests/EditMode/FieldSpecTests.cs`、`PhysicsConfigTests.cs`

**Interfaces:**
- Produces: `static class FieldSpec`，`static float In(float inches)`（×0.0254），常數（皆為公尺，值取自手冊 TU11）：
  `FieldSize = In(144)`、`TileSize = In(24)`、`TileThickness = In(0.59f)`、`HiveFrameWidth = In(49.46f)`、`HiveFrameDepth = In(38.95f)`、`HivePivotHeight = In(43.95f)`、`CellSpacing = In(18.8f)`、`CellOpeningW = In(20)`、`CellOpeningH = In(14)`、`CellDepth = In(12)`、`FlowerTopDiameter = In(4)`、`FlowerTopHeight = In(21.5f)`、`FlowerRetrievalHeight = In(3.55f)`、`FlowerRetrievalDepth = In(3.57f)`、`FlowerLowerRingHole = In(2.79f)`、`LoadingZoneW = In(23)`、`LoadingZoneD = In(11)`、`GardenL = In(23)`、`GardenW = In(2)`、`AllianceAreaW = In(97)`、`AllianceAreaD = In(54)`、`AprilTagSize = In(3.25f)`
- Produces: `enum GamePieceKind { Pollen, NectarRed, NectarBlue }`、`enum Alliance { Red, Blue }`
- Produces: `class PhysicsConfig { static PhysicsConfig Load(string json, out List<string> warnings); static PhysicsConfig Current; PieceParams Piece(GamePieceKind k); float HiveOverCenterTorque; float HiveDamping; float TileFriction; }`
- Produces: `class PieceParams { float Diameter; float Mass; float Bounciness; float StaticFriction; float DynamicFriction; float RollingResistance; }`

- [ ] **Step 1: 寫測試** `FieldSpecTests`：`Assert.AreEqual(3.6576f, FieldSpec.FieldSize, 1e-4)`、`Assert.AreEqual(1.11633f, FieldSpec.HivePivotHeight, 1e-4)`、`Assert.AreEqual(0.0508f, FieldSpec.GardenW, 1e-4)`
- [ ] **Step 2: 寫測試** `PhysicsConfigTests`：
  - `Defaults_MatchManualDiameters`：`Piece(Pollen).Diameter == 0.071`、`Piece(NectarRed).Diameter == 0.091`
  - `MissingField_UsesDefaultAndWarns`：`Load("{\"pollen\":{\"diameter\":0.071}}", out w)` → `Piece(Pollen).Mass > 0` 且 `w` 含 `"pollen.mass"`
  - `ZeroMass_Rejected`：mass 0 → 用預設並警告
  - `MalformedJson_UsesAllDefaults`：`Load("{oops", out w)` 不丟例外，`w.Count >= 1`
- [ ] **Step 3:** 執行，預期 FAIL
- [ ] **Step 4:** 實作。`physics.json` 預設（**估計值**，檔內加 `"_note": "估計值，待實測校正"`）：POLLEN mass 0.030 kg、NECTAR 0.050 kg、bounciness 0.45、staticFriction 0.6、dynamicFriction 0.5、rollingResistance 0.02、`hiveOverCenterTorque` 3.0 N·m、`hiveDamping` 2.0、`tileFriction` 0.9
- [ ] **Step 5:** 執行，預期 PASS
- [ ] **Step 6: Commit** `feat: BIOBUZZ field constants and physics config with safe defaults`

---

### Task 3: HIVE TIP 判定邏輯

**Files:**
- Create: `ROOT/Assets/Scripts/Game/HiveTipDetector.cs`
- Test: `ROOT/Assets/Tests/EditMode/HiveTipDetectorTests.cs`

**Interfaces:**
- Produces: `class HiveTipDetector { HiveTipDetector(float stopAngleDeg, float contactToleranceDeg = 1f); int TipCount; int UpCell /* 0 或 1 */; event System.Action<int> Tipped /* 參數=新的 TipCount */; void Update(float angleDeg); }`
- 語意（手冊 10.5.1）：角度 `-stop` = Cell 0 朝上、`+stop` = Cell 1 朝上。從一個穩定位越過 0° 並到達另一側 `|angle - otherStop| <= tolerance`（阻尼器接觸支架）才算一次 TIP；`UpCell` 隨之更新

- [ ] **Step 1: 寫測試**
  - `FullSwing_CountsOne`：`d=new(30)`；餵 `-30,-10,0,15,29.5` → `TipCount==1`、`UpCell==1`
  - `HalfSwingReturn_CountsZero`：`-30,-5,10,0,-30` → `TipCount==0`、`UpCell==0`
  - `Bounce_DoesNotDoubleCount`：`-30,0,30,27,30,28,30` → `TipCount==1`
  - `TwoTips_CountsTwo`：`-30,30,-30` 經過中間值 → `TipCount==2`、`UpCell==0`
  - `TippedEvent_Fires`：事件收到 `1`
- [ ] **Step 2:** 執行，預期 FAIL
- [ ] **Step 3:** 實作 `HiveTipDetector`
- [ ] **Step 4:** 執行，預期 PASS
- [ ] **Step 5: Commit** `feat: HIVE tip detection per manual 10.5.1`

---

### Task 4: 官方場地模型與碰撞體

**Files:**
- Create: `ROOT/Tools/step2glb/`（自 `FRC/Tools/step2glb` 複製）
- Create: `ROOT/Assets/StreamingAssets/field/BIOBUZZ.glb`（轉換產物）
- Create: `ROOT/Assets/Scripts/Field/FieldModel.cs`（自 `FRC/Assets/Scripts/Sim/FieldModel.cs` 改寫：glTFast 載入、對齊到本專案場地座標）
- Create: `ROOT/Assets/Scripts/Field/FieldBuilder.cs`（重寫：地墊、四面牆、HIVE 支架、4 個 FLOWER、聯盟區/LOADING ZONE/GARDEN 膠帶區）
- Create: `ROOT/Assets/Scripts/Field/FieldZones.cs`
- Create: `ROOT/Assets/Scripts/Tests/FieldTest.cs`（情境 `-fieldtest`）
- Create: `ROOT/docs/field-measurements.md`（從 CAD 量出的位置與尺寸表）

**Interfaces:**
- Consumes: `FieldSpec`、`PhysicsConfig`（Task 2）
- Produces: `static class FieldBuilder { static void Build(); static Transform HivePivot(Alliance a); static Transform[] Flowers; }`
- Produces: `static class FieldZones { static bool InLoadingZone(Alliance a, Vector3 p); static bool InGarden(Alliance a, Vector3 p); static bool InFlowerScoringVolume(int flower, Vector3 p); static bool InsideField(Vector3 p); }`
- Produces: `static FieldModel.Load()`；`-boxfield` 時只顯示方塊外觀

- [ ] **Step 1: 取得 CAD**。**先問使用者是否同意**從 FIRST Playing Field Resources 頁面下載 BIOBUZZ 官方場地 CAD（說明檔名、來源、大小）。同意後下載到 `ROOT/Tools/field-cad/`（不進 git，加入 `.gitignore`）。若只有 Onshape 連結，請使用者匯出 STEP
- [ ] **Step 2:** 用 `node Tools/step2glb/convert.js` 轉出 `BIOBUZZ.glb`；用 FRC 版 `-dumpfield` 同樣的方法列出零件外框，量出 HIVE 支架方向、兩個 HIVE 的位置、4 個 FLOWER、LOADING ZONE、GARDEN、聯盟區的場地座標，寫入 `docs/field-measurements.md`，並與手冊尺寸逐項核對（誤差 > 1 in 要註記）
- [ ] **Step 3: 寫情境測試** `FieldTest`（`-fieldtest`），檢查並寫入結果：
  - 從場地內 8 個方向各丟一顆 POLLEN 以 6 m/s 撞牆 → 全部留在 `InsideField`
  - FLOWER 上開口正上方放一顆 POLLEN → 1 s 內 `InFlowerScoringVolume==true`
  - FLOWER 上開口正上方放一顆 NECTAR（9.1 cm，開口 4 in = 10.16 cm）→ 1 s 內 `InFlowerScoringVolume==true`
  - `InLoadingZone(Red, 紅方 LOADING ZONE 中心) == true`、`InGarden(Blue, 紅方 GARDEN 中心) == false`
- [ ] **Step 4:** 執行 `-fieldtest`，預期 FAIL
- [ ] **Step 5:** 實作 `FieldBuilder`、`FieldZones`、`FieldModel`（碰撞體用簡化 Box/Mesh 依 `field-measurements.md`）
- [ ] **Step 6:** 執行 `-fieldtest`，預期 exit 0
- [ ] **Step 7: Commit** `feat: BIOBUZZ field model, colliders and zones`

---

### Task 5: 遊戲物件、初始擺放、HIVE 物理

**Files:**
- Create: `ROOT/Assets/Scripts/Game/GamePiece.cs`（自 `FRC/Assets/Scripts/Sim/Fuel.cs` 改寫：兩種尺寸、三種顏色、參數讀 `PhysicsConfig`）
- Create: `ROOT/Assets/Scripts/Game/GamePieceManager.cs`
- Create: `ROOT/Assets/Scripts/Game/Hive.cs`
- Create: `ROOT/Assets/Scripts/Tests/BallTest.cs`（`-balltest`）、`HiveTest.cs`（`-hivetest`）

**Interfaces:**
- Consumes: `FieldBuilder.HivePivot`、`FieldZones`（Task 4）、`HiveTipDetector`（Task 3）、`PhysicsConfig`（Task 2）
- Produces: `class GamePiece : MonoBehaviour { GamePieceKind Kind; Rigidbody Body; }`
- Produces: `static class GamePieceManager { static IReadOnlyList<GamePiece> All; static GamePiece Spawn(GamePieceKind k, Vector3 pos, Vector3 vel); static void Remove(GamePiece p); static void ResetToMatchStart(bool includeRobotPreload); static void ClearAll(); }`
- Produces: `class Hive : MonoBehaviour { Alliance Alliance; HiveTipDetector Detector; float AngleDeg; int UpCell; IEnumerable<GamePiece> PiecesInUpCell(); }`

初始擺放（手冊 10.3.1）：每個 FLOWER 4 顆 POLLEN；每個 GARDEN 4 顆 POLLEN 排成一列，從靠聯盟區的角落開始貼牆；每個朝上 CELL 3 顆同色 NECTAR 貼 CELL 後壁、靠同色聯盟區那側；每台機器人預載 4 顆 POLLEN（階段 1 放在機器人旁地上，`includeRobotPreload`）。聯盟區的 5 顆 NECTAR 不在場上（階段 4 處理）。總數：場上 POLLEN 24（+預載 4）、NECTAR 6。HIVE 初始方向：「指向 FLOWER 的 CELL 朝下」。

HIVE 物理：`HingeJoint` 繞樞軸，角度限制 ±stop（由 CAD 量測），過中心扭矩 `τ = HiveOverCenterTorque · sign(angle)` 維持雙穩態，`HiveDamping` 阻尼；每個 FixedUpdate 把角度餵給 `HiveTipDetector`。

- [ ] **Step 1: 寫情境測試** `-balltest`：`ResetToMatchStart(true)` 後等 5 s，記錄並檢查：
  - POLLEN 數 == 28、NECTAR 數 == 6
  - 全部 `InsideField`
  - 5 s 後沒有球的速度 > 0.05 m/s（擺放穩定、不抖動）
  - 以 3 m/s 把 20 顆 POLLEN 射向牆角與 FLOWER 結構，10 s 後全部在場內且靜止
- [ ] **Step 2: 寫情境測試** `-hivetest`：
  - 開場 10 s 內兩個 HIVE 都不自己翻（`TipCount==0`）
  - 對紅方朝上 CELL 每 0.3 s 從上方以 4 m/s 射入一顆 POLLEN，記錄第幾顆時 TIP；30 顆內必須 TIP 一次，`TipCount==1`
  - TIP 後 CELL 內原有的球有掉出（原朝上 CELL 內球數減少）
  - 結果檔記錄「幾顆 POLLEN 造成 TIP」，供之後校正 `hiveOverCenterTorque`
- [ ] **Step 3:** 執行兩個測試，預期 FAIL
- [ ] **Step 4:** 實作 `GamePiece`（含 FRC 版的滾動阻力做法，改讀 `RollingResistance`；`ContinuousDynamic`）、`GamePieceManager`、`Hive`
- [ ] **Step 5:** 執行兩個測試，預期 exit 0
- [ ] **Step 6: Commit** `feat: POLLEN/NECTAR pieces, match-start staging, bistable HIVE`

---

### Task 6: 手把與鍵盤輸入（FTC Gamepad 格式）

**Files:**
- Create: `ROOT/Assets/Scripts/Input/FtcGamepadState.cs`
- Create: `ROOT/Assets/Scripts/Input/InputRouter.cs`
- Create: `ROOT/Assets/Scripts/Input/KeyboardMap.cs`
- Test: `ROOT/Assets/Tests/EditMode/InputRouterTests.cs`

**Interfaces:**
- Produces: `struct FtcGamepadState`，欄位名稱與 FTC SDK `Gamepad` 完全相同：`left_stick_x, left_stick_y, right_stick_x, right_stick_y, left_trigger, right_trigger`（float）、`a, b, x, y, dpad_up, dpad_down, dpad_left, dpad_right, left_bumper, right_bumper, back, start, guide, left_stick_button, right_stick_button`（bool）。**FTC 慣例：搖桿往上推 `left_stick_y = -1`**
- Produces: `enum GamepadSource { Pad1, Pad2, Keyboard, SameAsGamepad1 }`
- Produces: `class InputRouter { GamepadSource Gamepad1Source = Pad1; GamepadSource Gamepad2Source = SameAsGamepad1; FtcGamepadState Read(int ftcIndex /*1 或 2*/); static FtcGamepadState FromRaw(RawPad raw); }`
- Produces: `struct RawPad { bool Connected; Vector2 LeftStick /*上=+1*/; Vector2 RightStick; float LT, RT; bool South, East, West, North, DUp, DDown, DLeft, DRight, LB, RB, Select, Start, Home, LS, RS; }`（從 Input System `Gamepad.all[i]` 取得；South=A/×、East=B/○、West=X/□、North=Y/△）
- 鍵盤對應 `KeyboardMap`：WASD = 左搖桿、←→ = 右搖桿 X、↑↓ = 右搖桿 Y、J/K/L/I = a/b/x/y、Q/E = left/right_bumper、Z/C = left/right_trigger、T/G/F/H = dpad 上/下/左/右、Enter = start、Backspace = back
- 搖桿死區 0.05（FTC SDK 預設），超過後線性重新縮放

- [ ] **Step 1: 寫測試**
  - `StickUp_IsNegativeY`：`RawPad{LeftStick=(0,1)}` → `left_stick_y == -1`
  - `Deadzone_Applied`：`LeftStick=(0.04,0)` → `left_stick_x == 0`
  - `FaceButtons_Mapped`：`South=true` → `a==true`；`North=true` → `y==true`
  - `Gamepad2_SameAsGamepad1_ByDefault`：新 `InputRouter`，`Read(2)` 等於 `Read(1)`
  - `Disconnect_ZeroesState`：`Connected=false` → 所有軸 0、所有鍵 false
  - `NoGamepad_KeyboardStillWorks`：`Gamepad1Source=Keyboard`、無手把 → 模擬按 W → `left_stick_y == -1`（用可注入的 `IKeyboardSource` 測）
- [ ] **Step 2:** 執行，預期 FAIL
- [ ] **Step 3:** 實作（Input System 讀取放在 `InputRouter` 內一個可替換的 `IPadSource`，測試用假來源；保留 FRC 版 `Pad.SetFake` 的概念給情境測試用：`InputRouter.SetFake(int pad, RawPad state)`）
- [ ] **Step 4:** 執行，預期 PASS
- [ ] **Step 5: Commit** `feat: FTC-format gamepad routing with keyboard fallback`

---

### Task 7: 麥克納姆運動學與馬達模型

**Files:**
- Create: `ROOT/Assets/Scripts/Robot/DcMotorModel.cs`
- Create: `ROOT/Assets/Scripts/Robot/MotorCatalog.cs`
- Create: `ROOT/Assets/Scripts/Robot/MecanumKinematics.cs`
- Test: `ROOT/Assets/Tests/EditMode/DcMotorModelTests.cs`、`MecanumKinematicsTests.cs`

**Interfaces:**
- Produces: `class MotorSpec { string Id; float FreeSpeedRpm; float StallTorqueNm; float StallCurrentA; float FreeCurrentA; double TicksPerRev; }`
- Produces: `static class MotorCatalog { static MotorSpec Get(string id); }`，至少含：`gobilda-5203-312`（312 rpm、2.38 N·m、9.2 A、0.25 A、537.7 tick）、`gobilda-5203-435`（435、1.85、9.2、0.25、384.5）、`gobilda-5203-1150`（1150、0.71、9.2、0.25、145.1）、`gobilda-5203-6000`（6000、0.147、9.2、0.25、28）、`rev-hd-hex-40`（150、4.2、8.5、0.25、1120）
- Produces: `class DcMotorModel { DcMotorModel(MotorSpec spec, float gearRatio = 1f); float Power /*-1..1*/; bool Brake; float Voltage = 12.5f; float Torque(float outputOmegaRadPerSec); }`
  模型：`τ = τs·(Power·V/12) − (τs/ωf)·ω`；Power==0 且 `Brake` → `τ = −(τs/ωf)·ω`；Power==0 且非 Brake → `τ = 0`（摩擦由使用端處理）。`gearRatio` 乘在扭矩、除在轉速
- Produces: `static class MecanumKinematics`，機器人座標（+x 前、+y 左、逆時針正），`lx`=半軸距、`ly`=半輪距：
  - `static (float vx, float vy, float omega) Forward(float fl, float fr, float bl, float br, float lx, float ly)`（輸入為輪面線速度）
  - `static (float fl, float fr, float bl, float br) Inverse(float vx, float vy, float omega, float lx, float ly)`
  - `static (float fl, float fr, float bl, float br) DrivePowers(float forward, float strafe, float turn)`：內建開車用，`strafe` 正 = 向右、`turn` 正 = 順時針（配合手把 `left_stick_x`、`right_stick_x`）：`fl = f+s+t`、`fr = f−s−t`、`bl = f−s+t`、`br = f+s−t`，再除以 `max(1, 四者絕對值最大者)`

- [ ] **Step 1: 寫測試**
  - `FreeSpeed_AtFullPower`：`312` 型、`Power=1`、`V=12` → `Torque(312·2π/60) ≈ 0`（±0.01）
  - `Stall_AtZeroSpeed`：`Torque(0) ≈ 2.38`
  - `Brake_OpposesMotion`：`Power=0, Brake=true`、`Torque(10) < 0`；`Brake=false` → `0`
  - `GearRatio_ScalesTorque`：ratio 2 → `Torque(0) ≈ 4.76`
  - `Forward_AllEqual_PureForward`：`Forward(1,1,1,1,0.15,0.15)` → `(1,0,0)`
  - `Forward_Strafe_Left`：`Forward(-1,1,1,-1,…)` → `vx≈0, vy>0, ω≈0`
  - `Forward_Rotate_CCW`：`Forward(-1,1,-1,1,…)` → `ω>0`、`vx≈vy≈0`
  - `Inverse_RoundTrip`：任意 `(0.5,-0.3,1.2)` → `Forward(Inverse(...)) ≈` 原值
  - `DrivePowers_Normalized`：`DrivePowers(1,1,1)` 各值絕對值 ≤ 1 且最大者 == 1
- [ ] **Step 2:** 執行，預期 FAIL
- [ ] **Step 3:** 實作
- [ ] **Step 4:** 執行，預期 PASS
- [ ] **Step 5: Commit** `feat: DC motor model, motor catalog and mecanum kinematics`

---

### Task 8: 內建麥克納姆車與測試模式

**Files:**
- Create: `ROOT/Assets/Scripts/Robot/MecanumChassis.cs`
- Create: `ROOT/Assets/Scripts/Robot/BuiltinRobot.cs`（簡單方塊外型＋輪子顯示，18×18 in）
- Create: `ROOT/Assets/Scripts/Game/TestModeSession.cs`
- Create: `ROOT/Assets/Scripts/UI/`：自 `FRC/Assets/Scripts/UI/` 複製 `Loc.cs`、`UiKit.cs`、`SettingsStore.cs`、`NativeDialogs.cs`、`MenuSystem.cs`（MenuSystem 改寫為：主畫面 → 測試模式 / 設定 / 離開；設定含手把分配 gamepad1/gamepad2 來源）
- Create: `ROOT/Assets/Scripts/Core/CameraRig.cs`、`SuperSample.cs`（自 FRC 版複製）
- Create: `ROOT/Assets/Scripts/UI/TestHud.cs`（顯示四輪功率、車速、朝向、場上球數、physics.json 警告）
- Create: `ROOT/Assets/Scripts/Tests/DriveTest.cs`（`-drivetest`）、`SoakTest.cs`（`-soaktest <秒>`，自 FRC 版改寫）

**Interfaces:**
- Consumes: `MecanumKinematics`、`DcMotorModel`、`MotorCatalog`（Task 7）；`InputRouter`、`FtcGamepadState`（Task 6）；`GamePieceManager`（Task 5）；`FieldBuilder`（Task 4）；`PhysicsConfig`（Task 2）
- Produces: `class MecanumChassis : MonoBehaviour { float[] WheelPower /*FL,FR,BL,BR*/; bool Brake; float WheelRadius = 0.052f; string MotorId = "gobilda-5203-312"; float GearRatio = 1f; float Mass = 12f; Vector3 Velocity; float HeadingRad; double[] EncoderTicks; void SetPose(Vector2 xz, float headingRad); }`
  每個 FixedUpdate：每輪依 `DcMotorModel` 算扭矩 → 輪面力；用 `MecanumKinematics` 把四輪力合成為機身力與力矩，各輪力以 `TileFriction · m·g/4` 為上限（打滑）；施加在 `Rigidbody`。編碼器依輪轉角累積（階段 2 給 Java 端讀）
- Produces: `class TestModeSession { static void Begin(); static void ResetRobot(); static void ResetPieces(); static bool Paused; }`
  內建開車：`DrivePowers(-g1.left_stick_y, g1.left_stick_x, g1.right_stick_x)`；`back` = 重置機器人、`guide` 或 Esc = 暫停選單（重置機器人 / 重置球 / 有無遊戲物件 / 回主畫面）

- [ ] **Step 1: 寫情境測試** `-drivetest`（用 `InputRouter.SetFake`）：
  - 全速向前 2 s：最高速度在 `0.052·312·2π/60 = 1.70 m/s` 的 80%–105% 之間，航向漂移 < 3°
  - 全速向左平移 2 s：側向速度 > 0、前進分量 < 10%
  - 原地旋轉：`ω > 0` 且位移 < 0.1 m
  - 放開搖桿（BRAKE）：0.5 s 內速度 < 0.1 m/s
  - 全速撞牆 3 s：機器人留在場內、無穿牆
  - 推球：開進一堆 POLLEN 不被卡住（3 s 內前進 > 0.5 m）
- [ ] **Step 2:** 執行，預期 FAIL
- [ ] **Step 3:** 實作 `MecanumChassis`、`BuiltinRobot`、`TestModeSession`、UI 移植、`TestHud`
- [ ] **Step 4:** 執行 `-drivetest`，預期 exit 0；執行 `-soaktest 300`（隨機輸入 5 分鐘），預期 exit 0 且記憶體增長 < 50 MB、無球出界
- [ ] **Step 5: 手動確認**：打包後開 exe，接 REV 手把（D 模式與 X 模式都試）與只用鍵盤，各開一次，確認能開車、撞球、HIVE 可被手推動但不會自己翻
- [ ] **Step 6: Commit** `feat: built-in mecanum robot and unlimited test mode`

---

### Task 9: 打包與交付試用

**Files:**
- Modify: `ROOT/Assets/Editor/BuildTool.cs`
- Create: `ROOT/Tools/使用說明.txt`（操作方式、手把分配、鍵盤對應、已知限制：physics.json 為估計值、尚未支援 Java 程式）
- Create: `ROOT/Tools/run-all-tests.ps1`（依序執行 EditMode 與所有情境測試，彙總結果，任一失敗結束碼非 0）

- [ ] **Step 1:** 寫 `run-all-tests.ps1`，執行，預期全部通過
- [ ] **Step 2:** `BuildTool.BuildWindows` 打包，壓成 `Build/FTC-Sim-win64-v0.1.0.zip`
- [ ] **Step 3:** 解壓到一個新資料夾直接執行 exe，確認主畫面 → 測試模式能進入
- [ ] **Step 4: Commit** `chore: v0.1.0 build and test runner`
- [ ] **Step 5:** 交給使用者試用（含估計值清單：球質量、HIVE 翻倒門檻、地墊摩擦），收集回饋後再寫階段 2 計畫

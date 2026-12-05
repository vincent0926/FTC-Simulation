# FTC 模擬器 階段 2「跑真的程式」實作計畫

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 隊上寫的 TeamCode（`.java`，未修改）能在模擬器裡編譯並執行：選 OpMode → INIT → START → STOP，Telemetry 顯示在 Driver Station 面板，手把控制內建麥克納姆車。

**完成標準（spec §6）：** 一份用 FTCLib `CommandOpMode` + `GamepadEx` 寫的麥克納姆 TeleOp 範例，**不改一行**就能開（推左搖桿往前，車往前）。

**Architecture:** 模擬器啟動一個 Java 子程序（模擬 Control Hub），載入「假 FTC SDK」jar 與 FTCLib classes。Unity 當 TCP server（監聽 127.0.0.1 隨機埠，埠號以命令列參數傳給 Java），Java 連進來。Unity 每個物理 tick 送出手把與感測器，Java 的 OpMode 執行緒讀取後回傳馬達指令。

**Tech Stack:** Unity 6000.6.5f1；JDK 26（本機 `C:\Program Files\Java\jdk-26.0.2.1`，內建 `java.lang.classfile`，bytecode 掃描不需 ASM）；FTC SDK 12.0.0 與 FTCLib 2.1.1 的 `.aar`（本機 Gradle 快取已有，**不需下載**）。

**Spec:** `docs/specs/2026-11-27-ftc-simulator-design.md` §5.1、§5.2、§5.5

## Global Constraints

- 繼承 Phase 1 全部 Global Constraints（單位 SI、座標、繁體中文、`-xxxtest` 情境測試、結果寫 `TestResults/<name>.json`）
- **範圍：不含 Pedro、Pinpoint、OctoQuad、AprilTag、LynxModule**（Phase 5）。FTCLib 用到的才實作
- 假 SDK 的套件、類別名稱、**class/interface 種類、方法 descriptor（含回傳型別）** 與真 SDK 12.0.0 完全一致；規格來源是真 `.aar` 的 `classes.jar` 用 `javap -s -p` 產生的輸出，不憑記憶
- 假 SDK 的範圍由掃描結果決定：任務 1 先列出 FTCLib 引用到的 `com.qualcomm.*`、`org.firstinspires.*`、`android.*` 符號，加上範例 OpMode 用到的 API
- **時間基準：Unity 的模擬時間為唯一時鐘。** 假 SDK 的 `ElapsedTime`、`getRuntime()`、`sleep()` 都讀模擬時間，不用 `System.nanoTime()`。OpMode 的 `loop()` 每次等下一個 tick 才執行（等同 bulk read 的節奏）。這樣 batchmode 下結果可重現
- 手把慣例：`left_stick_y` 往前推為**負值**（同真 SDK）。FTCLib `GamepadEx` 會自行反號，不在模擬器內補償
- 每次跑情境測試前**重新打包**；結果 JSON 必須記錄 `git rev-parse HEAD`（Phase 1 教訓：exe 比 HEAD 舊導致結果出處不明）
- 工作區：只在 `C:\ftccode\FTC9427-Sim` 的 `phase2` 分支。`C:\ftccode\FTC9427-Sim-wt` 不是已登記的 worktree，不要碰
- 範例 TeamCode 放 `ROOT/Tools/sample-teamcode/`。隊上現有程式編譯不過，不當測試基準

## Review Focus

1. **二進位相容性**：FTCLib 是預先編好的 bytecode，假 SDK 型別或 descriptor 錯一個就會 `NoSuchMethodError` / `IncompatibleClassChangeError`。測試：任務 3 `FtcLibScan_NoMissingSymbols`（對 FTCLib 全部引用符號與假 SDK 比對）
2. **掃描範圍**：只掃從 TeamCode OpMode 類別**可達**的部分，不掃整個 FTCLib jar，否則用不到的 vision 等會讓每次 INIT 都報缺 API。測試：任務 3 `Scan_IgnoresUnreachableMissingApi`、`Scan_ReportsReachableMissingApi`
3. **STOP 能停掉卡死的 OpMode**：`while(true){}`、`sleep()` 無限迴圈、不檢查 `opModeIsActive()` 的 LinearOpMode。測試：任務 5 `Stop_KillsBusyLoop`、`Stop_InterruptsSleep`
4. **OpMode 丟例外**：停止 OpMode、顯示例外與 stack trace，模擬器與車子不受影響（車功率歸零）。測試：任務 5 `Exception_StopsOpModeAndZeroesPower`
5. **編譯錯誤**：顯示檔名、行號、訊息，不啟動 Java 機器人程序。測試：任務 4 `CompileError_ReportsFileLineMessage`
6. **手把符號**：往前推 → 車往前（不能反）。測試：任務 8 `-opmodetest` 驗證 FTCLib 範例推 `left_stick_y=-1` 後車往 +x
7. **Java 程序孤兒化**：Unity 關閉或崩潰時 Java 子程序必須結束；Java 偵測到連線斷開要自行退出。測試：任務 2 `Disconnect_JavaExits`
8. **連線斷線或慢速**：Java 沒回應時，Unity 端馬達功率歸零而非維持最後值。測試：任務 2 `Timeout_ZeroesPower`

---

## 並行波次

| 波次 | 任務 | 可同時進行 |
|---|---|---|
| A | 1 | — |
| B | 2、3 | 是（協定定死後，Java 端與 Unity 端互不碰檔案） |
| C | 4、6 | 是 |
| D | 5 | 需要 2、3、4 |
| E | 7 | 需要 5、6 |
| F | 8 | 需要全部 |
| G | 9 | 最後 |

---

## Task 1：盤點 API、定協定、範例 OpMode

**Files:**
- Create: `docs/spec/protocol.md`（協定）
- Create: `docs/spec/fake-sdk-surface.md`（假 SDK 範圍清單，附來源 javap 指令）
- Create: `Tools/sample-teamcode/`（FTCLib CommandOpMode 麥克納姆 TeleOp 範例，另加一個純 LinearOpMode 範例、一個故意編譯錯誤的範例、一個丟例外的範例、一個死迴圈的範例）
- Create: `Tools/extract-sdk.ps1`（從 Gradle 快取解 `.aar` 的 `classes.jar` 到 `Tools/sdk-ref/`，供 javap 與編譯用）

**Interfaces:** Produces：`protocol.md` 定義如下，供任務 2、3 平行實作
- 傳輸：Unity 監聽 `127.0.0.1:<port>`，Java 連入；框架為 `uint32 length (LE) + uint8 type + payload`
- Unity → Java（每個物理 tick，120 Hz）：`simTimeNs`、gamepad1/2 狀態（欄位同 `FtcGamepadState`）、各馬達編碼器 ticks 與速度、IMU heading/角速度、電壓
- Java → Unity（每個 tick）：各馬達 power、RunMode、ZeroPowerBehavior、目前 OpMode 狀態、Telemetry 文字（有變動時才送）、錯誤/例外字串
- 控制訊息：`LIST_OPMODES`、`INIT`、`START`、`STOP`、`SHUTDOWN`
- 內建車硬體名稱表：`frontLeft`、`frontRight`、`backLeft`、`backRight`（名稱、馬達型號、tick/rev、正反轉，值取自 `BuiltinRobot` 與 `MotorCatalog`）；`imu`；電壓 12.5 V

- [ ] **Step 1:** `extract-sdk.ps1` 解出 RobotCore、Hardware、FtcCommon、FTCLib core 的 `classes.jar`；預期 `Tools/sdk-ref/*.jar` 存在
- [ ] **Step 2:** 對 FTCLib `classes.jar` 用 `java.lang.classfile` 腳本列出引用的外部符號，寫入 `fake-sdk-surface.md`
- [ ] **Step 3:** 寫 FTCLib CommandOpMode 範例，**先用真 SDK jar 編譯一次**確認範例本身合法（`javac -cp sdk-ref/*`）
- [ ] **Step 4:** 寫 `protocol.md`，欄位逐一列出型別與單位
- [ ] **Step 5: Commit** `docs: phase2 protocol, fake SDK surface, sample TeamCode`

---

## Task 2：Java 橋接與 Unity 端連線

**Files:**
- Create: `Tools/robot-host/`（Java 專案，不用 Gradle，一個 `build.ps1` 呼叫 javac）：`Main.java`、`Bridge.java`（socket 與 framing）
- Create: `Assets/Scripts/Bridge/BridgeServer.cs`、`BridgeProtocol.cs`、`RobotHostProcess.cs`（啟動/結束 Java 子程序）
- Test: `Assets/Tests/EditMode/BridgeProtocolTests.cs`、`Tools/robot-host/test/`（JVM 測試）

**Interfaces:**
- Consumes: `protocol.md`
- Produces: `BridgeServer.Tick(SimState) → MotorCommands`；Java 端 `Bridge.exchange(...)`

- [ ] **Step 1:** 寫 framing 編解碼測試（雙邊各一份，用同一組 golden bytes），預期 FAIL
- [ ] **Step 2:** 實作 framing；預期 PASS
- [ ] **Step 3:** 測試 `Disconnect_JavaExits`、`Timeout_ZeroesPower`，預期 FAIL → 實作 → PASS
- [ ] **Step 4:** `RobotHostProcess` 啟動 `java`（找法：`JAVA_HOME` → `PATH` → 內附 JDK），Unity 結束時 kill 子程序；找不到 JDK 時畫面顯示明確錯誤
- [ ] **Step 5: Commit** `feat: Java bridge and Unity connection`

---

## Task 3：假 FTC SDK 與載入時掃描

**Files:**
- Create: `Tools/fake-sdk/src/...`（套件同真 SDK：`com.qualcomm.robotcore.hardware.*`、`com.qualcomm.robotcore.eventloop.opmode.*`、`org.firstinspires.ftc.robotcore.external.*` 等）、`android.*` 最小替身
- Create: `Tools/robot-host/src/Scanner.java`（bytecode 掃描）
- Create: `Tools/fake-sdk/build.ps1` → `Tools/fake-sdk/out/fake-sdk.jar`
- Test: `Tools/fake-sdk/test/`

**Interfaces:** 實作 `fake-sdk-surface.md` 列出的每個符號；`Scanner.scan(Set<String> entryClasses, ClassPath) → List<MissingSymbol>`

- [ ] **Step 1:** 寫 `FtcLibScan_NoMissingSymbols`（FTCLib 全部引用符號都在假 SDK），預期 FAIL
- [ ] **Step 2:** 依清單實作：`HardwareMap`、`DcMotor` / `DcMotorEx` / `DcMotorSimple`、`Servo`、`CRServo`、`IMU` 與 `RevHubOrientationOnRobot`、`VoltageSensor`、`Gamepad`、`Telemetry`（含 `update()`、`addData`、`addLine`）、`OpMode`、`LinearOpMode`、`@TeleOp`、`@Autonomous`、`@Disabled`、`ElapsedTime`、`RobotLog`。每個 descriptor 與 `javap -s -p` 輸出逐一核對；預期 PASS
- [ ] **Step 3:** 寫 `Scan_ReportsReachableMissingApi`、`Scan_IgnoresUnreachableMissingApi`，預期 FAIL → 實作 `Scanner`（從 OpMode 類別出發，沿常數池引用走可達類別）→ PASS
- [ ] **Step 4:** 掃描報告格式：`類別#方法 descriptor 缺少`，供 DS 面板顯示
- [ ] **Step 5: Commit** `feat: fake FTC SDK 12.0.0 and reachable-symbol scanner`

---

## Task 4：javac 編譯 TeamCode

**Files:**
- Create: `Tools/robot-host/src/Compiler.java`（用 `javax.tools.JavaCompiler`，classpath = fake-sdk + FTCLib classes.jar + Pedro core/revhub/tuning classes.jar）
- Create: `Assets/Scripts/Bridge/CompileReport.cs`
- Test: JVM 測試 + `Tools/sample-teamcode/bad-compile/`

**Interfaces:** `Compiler.compile(Path teamCodeDir) → CompileResult{ok, diagnostics[file,line,col,message]}`；OpMode 掃描 `@TeleOp` / `@Autonomous`（`name`、`group`、`preselectTeleOp`）

- [ ] **Step 1:** 測試 `CompileError_ReportsFileLineMessage`、`Compile_SampleFtcLibOpMode_Succeeds`，預期 FAIL
- [ ] **Step 2:** 實作；預期 PASS
- [ ] **Step 3:** 輸出 OpMode 清單（排除 `@Disabled`）
- [ ] **Step 4: Commit** `feat: compile TeamCode with javac and list OpModes`

---

## Task 5：OpMode 生命週期

**Files:**
- Create: `Tools/robot-host/src/OpModeRunner.java`
- Modify: 假 SDK 的 `OpMode`、`LinearOpMode`
- Test: JVM 測試（假傳輸層，用腳本餵手把）

**Interfaces:** `OpModeRunner.init/start/stop`；`init → init_loop → start → loop → stop`；`LinearOpMode` 另開執行緒，`waitForStart()`、`opModeIsActive()`、`isStopRequested()`、`sleep()` 依模擬時間

- [x] **Step 1:** 測試：`Lifecycle_OrderOfCalls`、`Stop_InterruptsSleep`、`Stop_KillsBusyLoop`、`Exception_StopsOpModeAndZeroesPower`、`FtcLibCommandOpMode_RunsAndStops` 等（`OpModeRunnerTest`，另有 `CompilerTest` 的真 Main 子程序端到端）
- [x] **Step 2:** 實作。**與原計畫不同**：JDK 20 起 `Thread.stop()` 不能用，STOP 改為協作式（旗標＋interrupt），逾時 1 s 後**放棄**該執行緒（daemon，`ERROR kind=stuck`），不是強制結束；見 protocol.md §2.1
- [x] **Step 3:** 每次 INIT 新建 `SimLoader`（child-first，只共用 `java.*` 與 `com.ftcsim.host.*`）；已知偏差：`OpMode.blackboard` 每次 INIT 清空（protocol.md §2.2）
- [x] **Step 4: Commit** `feat: OpMode 生命週期…`

**待辦（後續 Task 接）：** `RobotHostProcess.cs` 目前只傳 `--port`，要補 `--lib`（假 SDK 放最前面、FTCLib…）才能真的 INIT（Task 6/9）。Task 8：死迴圈情境與 300 s 記憶體檢查要用不同的 Java 程序（殭屍執行緒會空轉到程序結束）。

---

## Task 6：Driver Station 面板

**Files:**
- Create: `Assets/Scripts/UI/DriverStationPanel.cs`
- Modify: `UiKit.cs`、`Loc`（繁體中文字串）、`TestHud.cs`
- Test: EditMode 測試（狀態機）

**Interfaces:** OpMode 清單（依 `group` 分類）→ INIT → START → STOP；Autonomous 30 s 計時器選項；`preselectTeleOp`；Telemetry 顯示區；編譯錯誤、掃描缺 API、例外 stack trace 顯示區；gamepad1/2 來源選擇（**預設 gamepad2 = 同 gamepad1**）

- [x] **Step 1:** 面板狀態機測試（`DriverStationModelTests`，14 項）
- [x] **Step 2:** 實作狀態機（`DriverStationModel`）與 IMGUI 面板（`DriverStationPanel`，只用滑鼠，避免 TeleOp 按 A / Enter 誤觸）
- [x] **Step 3:** gamepad2 沿用 `SettingsStore` 既有設定（預設同 gamepad1），面板上顯示目前來源
- [x] **Step 4: Commit**

**實際範圍比原計畫大（advisor 建議）：** 加入 Unity 端驅動層 `RobotLink`（持有 Java 程序、每 tick 送 TICK、MOTORS 寫進底盤，排在 `MecanumChassis` 之前）、`HostPaths`（啟動參數 `--lib`／`--work`）、`GamepadMapper`、`MountSign`；「隊上程式模式」啟用時內建開車讓位，且不攔截手把 back / start。真 Java 整合測試 `RobotHostIntegrationTests`（Linear、FTCLib、編譯錯誤、例外）與 `-opmodetest`（建置後的 exe 內端到端，車往 +x 前進）提前到這裡做。

**已知未做：** 編碼器只送 `EncoderTicks`（已套 mountSign）、`EncoderVel`／IMU 的 pitch／roll／電壓仍是預設（Task 7）；`HostPaths` 目前往上找 `Tools/robot-host`，打包路徑留給 Task 9；最低 Java 版本：host 與假 SDK 以 `--release 24` 編譯（`java.lang.classfile` 自 JDK 24 正式），所以需要 JDK 24 以上的**完整 JDK**（執行時要 javac）；只在 JDK 26 實測過，24/25 未實測。版本太舊時面板會顯示明確提示。是否附帶 JDK 留給 Task 9。

---

## Task 7：感測器回傳（編碼器、IMU、電壓）

**Files:**
- Modify: `MecanumChassis.cs`（已有 `EncoderTicks`、`HeadingRad`、`OmegaRad`，只需匯出）、`BridgeServer.cs`、假 SDK `DcMotorEx`、`IMU`、`VoltageSensor`
- Test: JVM + EditMode

**Interfaces:** `getCurrentPosition()`、`getVelocity()`、`setMode(RUN_USING_ENCODER / STOP_AND_RESET_ENCODER ...)`、`setZeroPowerBehavior`；`IMU.getRobotYawPitchRollAngles()`、`resetYaw()`；電壓固定 12.5 V

- [x] **Step 1:** 測試：JVM `OpModeRunnerTest`（`Encoder_ResetZeroes`、`Imu_ResetYaw`、電壓、ZeroPower／RunMode 帶出）；EditMode（`EncoderVelocity_*`、`ZeroPowerBehavior_MapsToChassisBrake`）
- [x] **Step 2:** 實作。**與原計畫不同：** `STOP_AND_RESET_ENCODER` 在 Java 端用偏移實作，Unity 不歸零底盤編碼器（輪子外觀依賴累計值）；`MOTORS.resetEncoder` 僅供資訊（protocol.md §4）。IMU 用真 SDK 的 `IMU`／`YawPitchRollAngles`／`AngularVelocity`／`Quaternion` 原樣複製；`RevHubOrientationOnRobot`（方向設定不影響輸出）、`OpenGLMatrix`（只留類別外殼）、`QuaternionBasedImuHelper`（只留一個靜態方法）為手寫
- [x] **Step 3: Commit**

---

## Task 8：端到端與情境測試 `-opmodetest`

**Files:**
- Create: `Assets/Scripts/Tests/OpModeTest.cs`
- Modify: `Tools/run-all-tests.ps1`、`BuildTool`（結果 JSON 記錄 commit hash）

- [x] **Step 1:** 情境：打包 → 編譯範例 → INIT → START → 注入 `left_stick_y=-1` → 確認車往 +x 前進 → STOP；結果寫 `TestResults/opmodetest.json`（含 `commit`）
- [x] **Step 2:** 負面情境：編譯錯誤、例外、缺 API、死迴圈（STOP 後 2 s 內恢復），各一個 JSON 欄位
- [x] **Step 3:** 長時間：跑 300 s 的 OpMode，Java 與 Unity 記憶體平穩、無孤兒程序
- [x] **Step 4: Commit** `test: opmodetest end-to-end`（963d5c2..dfc49e2）

---

**實際範圍與發現（2026-12-05）**
- `BuildTool` 建置後把 `commit`、`dirty` 寫進 `FTC-Sim_Data/StreamingAssets/build-info.json`；`ScenarioResult` 讓**所有**情境 JSON 都帶 `commit`、`dirty`。要交出去的結果必須先提交再建置再跑（`dirty=false`）。
- 負面情境各自獨立的 exe 程序：`-opmodeneg-compile`（檔名＋行號）、`-opmodeneg-throw`、`-opmodeneg-stuck`（約 1 s 回報 stuck、輪子 0、**同一個 Java 程序**再跑 FTCLib 仍能前進 1.52 m）。`stuck` 的設計是狀態 Stopped＋錯誤訊息，不是 Error 狀態。
- 「缺 API」情境**無法在 exe 觸發**：exe 的 classpath 只有假 SDK＋FTCLib，引用假 SDK 沒有的類別會變成編譯錯誤，不是 Missing。Missing 由 JVM `CompilerTest`（用真 SDK 編的 teamlib.jar 當 `--lib`）與 `DriverStationModelTests` 涵蓋。
- `-opmodesoak <秒>`：FTCLib TeleOp 長跑，每約 30 s 取樣 Unity／Java 工作集；300 s 結果 Unity 增長 ≈ 0 MB、Java 暖機後持平、telemetry 全程跟上搖桿、逾時總計 1 次。判定：暖機後 Unity 增長 ≤ 50 MB、Java ≤ 100 MB、tick tick 逾時 ≤ 30 次（≈ 0.25 s 零功率）。
- 發現：一次 90 s 的跑出現過連續 15 次 tick 逾時（約 0.3 s 停頓，原因未查明；300 s 的跑沒再出現）。
- 發現並修正：PATH 上的 Oracle `javapath\java.exe` 只是轉呼叫的小程式（多一層子程序，工作集量到 9.7 MB 是它不是真 JVM）。`FindJava` 現在會改找 `Program Files\Java\jdk-*` 中版本最大的。

## Task 9：打包與交付試用

- [x] **Step 1:** `BuildTool` 把 `fake-sdk.jar`、`robot-host`、FTCLib `classes.jar` 放進 `Build/FTC-Sim/`；JDK 先沿用本機（內附 JDK 留給「發佈」階段）
- [ ] **Step 2:** 全部測試通過後重新打包，確認 exe 時間晚於 HEAD commit
- [x] **Step 3:** 更新 README 路線表與使用說明（怎麼指定 TeamCode 資料夾）
- [ ] **Step 4: Commit** `chore: v0.2.0 build`
- [ ] **Step 5:** 交給使用者試用，用範例與（修好後的）隊上 TeamCode 各跑一次

---

## 使用者已確認（2026-12-03）

1. v0.1.0 還沒試用，沒有要先修的問題。
2. TeamCode 資料夾：在模擬器內選，並記住上次位置。
3. 隊上用 FTCLib **和 Pedro**。處理方式：
   - Task 4 的編譯 classpath 加入 Pedro 3.0.2 的 `core`、`revhub` 與 `tuning` 1.0.0（Gradle 快取已有，不需下載），讓引用 Pedro 的 TeamCode **能編譯**
   - Task 3 的載入時掃描會把 Pedro 用到、但假 SDK 還沒實作的符號（Pinpoint、`LynxModule` 等）列為「缺少，Phase 5 實作」，不讓 OpMode 跑到一半才爆
   - 完成標準不變：FTCLib CommandOpMode 範例不改一行就能開；Pedro 的 OpMode 要到 Phase 5 才能跑

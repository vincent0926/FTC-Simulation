# Unity ↔ Java 機器人程序 協定（階段 2，版本 1）

Java 程序 = 模擬 Control Hub，載入假 FTC SDK 與隊上 TeamCode。Unity 負責畫面、物理、手把。

## 1. 傳輸

- Unity 當 **server**：監聽 `127.0.0.1:<隨機埠>`，啟動 Java 時以命令列 `--port <n>` 傳入。Java 連入。只接受一個連線。
- 位元組序一律 **little-endian**；字串為 `uint16 byteLength + UTF-8`；double 為 IEEE-754 binary64。
- 框架：`uint32 length`（不含自己，含 type）＋ `uint8 type` ＋ payload。單一框架上限 1 MiB，超過視為協定錯誤並斷線。
- 連線後 Java 先送 `HELLO`，Unity 回 `HELLO`，`protocolVersion` 不同則雙方斷線並在畫面顯示版本不符。
- 任一方偵測到 socket 關閉：Java **自行結束程序**（`System.exit`）；Unity 把所有馬達功率歸零、DS 面板顯示「機器人程序已中斷」。

## 2. 時間基準

**Unity 模擬時間為唯一時鐘。**

- Unity 每個物理 tick（`fixedDeltaTime = 1/120 s`）送一個 `TICK`，帶 `simTimeNs`（int64，自 OpMode INIT 起算，每次 INIT 歸零）。
- 假 SDK 的 `ElapsedTime`、`getRuntime()`、`sleep()` 全部讀最近一個 `TICK` 的 `simTimeNs`，**不用** `System.nanoTime()`。
- 每個 OpMode（`LinearOpMode` 與一般 `OpMode`）各有一條專屬執行緒，由 TICK 驅動；`Bridge` 的讀取執行緒從不執行 TeamCode。
- OpMode 的 `loop()` 與 `LinearOpMode` 的 `opModeIsActive()` 輪詢，最多每個 tick 跑一輪：OpMode 執行緒在「停駐點」等下一個 `TICK`。停駐點只有：`waitForStart()`、`opModeIsActive()`、`idle()`、`sleep()`，以及一般 OpMode 的每輪 `init_loop()` / `loop()` 之間。`gamepad` 是 public 欄位、讀取攔截不到，**不是**停駐點；`telemetry.update()` 與感測器讀取也不等待。純計算死迴圈（不碰上述任何呼叫）不會被卡住，由 STOP 的逾時機制處理（§2.1）。
- 每個 tick 的順序：解碼 `TICK` → 寫入 gamepad／編碼器 → `SimClock` 推進 → 等 OpMode 執行緒停駐（牆鐘上限 20 ms，小於 `tickTimeoutMs`）→ 快照馬達 → 送出 `MOTORS`。OpMode 沒在 20 ms 內停駐（例如在長時間純計算）就直接用當下的馬達快照。
- Java 收到 `TICK` n 後，在送出對應 `MOTORS` 前不得再處理 `TICK` n+1 的資料；Unity 若在 `tickTimeoutMs`（預設 50 ms 牆鐘）內沒收到 `MOTORS`，沿用「功率歸零」並標記該 tick 逾時（測試 `Timeout_ZeroesPower`）。

### 2.1 STOP 與殭屍執行緒

JDK 20 起 `Thread.stop()` 已不能用，所以 STOP 是**協作式**的：

1. 設 `isStopRequested()` 旗標並 `interrupt()` OpMode 執行緒。所有停駐點被中斷後照真 SDK 行為跳出（`sleep()` 丟 `InterruptedException`、`opModeIsActive()` 回傳 false）。一般 OpMode 的 `stop()` 在執行緒跳出後呼叫。
2. 最多等 1 秒（`OpModeRunner.stopTimeoutMs`）。期間結束 → `STATE=STOPPED`。
3. 逾時（典型：`while (true) { n++; }` 這類不碰任何停駐點的迴圈）→ 該執行緒被**放棄**（daemon），送 `ERROR kind=stuck` 後 `STATE=STOPPED`。被放棄的執行緒之後不能影響新的工作階段：`SimClock` 的等待只認目前的擁有者執行緒（其他一律丟 `SimClock.ZombieError`）、事件與馬達快照只看目前的 Session。**這條執行緒（及它引用的 ClassLoader）會一直佔著 CPU 與記憶體直到程序結束**；真 Control Hub 遇到這種情況也是重啟 App。需要時由 Unity 重啟 Java 程序。
4. STOPPED／ERROR 之後，`MOTORS` 的功率一律為 0。

正常結束（`runOpMode()` 返回、`terminateOpModeNow()`）→ `STOPPED`，不算錯誤。其他未捕捉的例外 → `ERROR kind=exception`＋stack trace，狀態 `ERROR`，馬達歸零。

### 2.2 每次 INIT 全新載入

每次 `INIT` 建立新的 `ClassLoader`，假 SDK、FTCLib 與 TeamCode 都在裡面（child-first）；只有 `java.*` 與 `com.ftcsim.host.*`（`SimClock`、`Session`、`Protocol` 等共用型別）委派給 host。所以 TeamCode 的 static 欄位與 FTCLib `CommandScheduler` 單例每次 INIT 都從零開始。
**與真 SDK 的已知差異**：真 SDK 的 `OpMode.blackboard` 刻意跨 OpMode 保留（autonomous 把資料交給 TeleOp），這裡每次 INIT 都會清空。

## 3. 訊息

| type | 名稱 | 方向 | 說明 |
|---|---|---|---|
| 0x01 | `HELLO` | 雙向 | `uint16 protocolVersion`（=1） |
| 0x10 | `LIST_OPMODES` | U→J | `string teamCodeDir`。Java 編譯後回 `OPMODE_LIST` 或 `COMPILE_RESULT` |
| 0x11 | `COMPILE_RESULT` | J→U | `uint8 ok`；`uint16 n` 個診斷：`string file, int32 line, int32 col, string message`；`uint16 m` 個缺少符號（見 §5） |
| 0x12 | `OPMODE_LIST` | J→U | `uint16 n`：`string className, string name, string group, uint8 kind(0=TeleOp,1=Autonomous), string preselectTeleOp` |
| 0x20 | `INIT` | U→J | `string className` |
| 0x21 | `START` | U→J | — |
| 0x22 | `STOP` | U→J | — |
| 0x23 | `SHUTDOWN` | U→J | Java 結束程序 |
| 0x30 | `STATE` | J→U | `uint8 state`：0=IDLE、1=INITED、2=RUNNING、3=STOPPED、4=ERROR；有變化時才送 |
| 0x31 | `ERROR` | J→U | `string kind`（`exception`／`scan`／`internal`／`stuck`）、`string message`、`string stackTrace` |
| 0x32 | `TELEMETRY` | J→U | `string text`（整份 telemetry，每次 `update()` 才送；`\n` 分行） |
| 0x24 | `HARDWARE` | U→J | 額外裝置清單，見 §4a；INIT 之前送出 |
| 0x40 | `TICK` | U→J | 見 §4 |
| 0x41 | `MOTORS` | J→U | 見 §4；項目 4 起是額外裝置（§4a） |
| 0x42 | `AUX_TICK` | U→J | 額外馬達的編碼器，見 §4a |

## 4. 每 tick 資料

### `TICK`（Unity → Java）

| 欄位 | 型別 | 單位／說明 |
|---|---|---|
| `tickIndex` | uint32 | 從 0 起，每次 INIT 歸零 |
| `simTimeNs` | int64 | ns |
| `gamepad1`, `gamepad2` | 各 `GamepadBlock` | 見下 |
| `encoderTicks[4]` | double | FL, FR, BL, BR；**自 INIT 起算**（Unity 在工作階段第一個 tick 記下底盤編碼器基準值再相減）、**已套用 mountSign、尚未套用 Direction**（Direction 由假 SDK 處理） |
| `encoderVelTicksPerSec[4]` | double | 同上符號 |
| `yawRad`, `pitchRad`, `rollRad` | float | 機器人座標，逆時針為正（rad）。**yaw 自 INIT 起算**（與真 hub 開機歸零一致，不是場地絕對朝向），包回 [-π, π] |
| `yawRateRadPerSec` | float | 逆時針為正 |
| `batteryVolts` | float | 固定 12.5 |

`GamepadBlock`：`uint8 connected`；float×6：`left_stick_x, left_stick_y, right_stick_x, right_stick_y, left_trigger, right_trigger`；`uint32 buttons` 位元遮罩，bit 0..14 依序為 `a, b, x, y, dpad_up, dpad_down, dpad_left, dpad_right, left_bumper, right_bumper, back, start, guide, left_stick_button, right_stick_button`。

欄位名稱與正負號**與 `FtcGamepadState` 相同**：搖桿往前推 `left_stick_y = -1`。模擬器不補償；FTCLib `GamepadEx` 自行反號。

### `MOTORS`（Java → Unity）

`uint32 tickIndex`（對應同一個 TICK）、`uint8 count`，之後每個馬達一筆（依 §5 硬體表順序），每筆 7 bytes（float power、uint8 runMode、uint8 zeroPower、uint8 resetEncoder）：

| 欄位 | 型別 | 說明 |
|---|---|---|
| `power` | float | 假 SDK 已套用 `Direction`（REVERSE 時為 `-setPower` 值），範圍 [-1, 1] |
| `runMode` | uint8 | 0=RUN_WITHOUT_ENCODER、1=RUN_USING_ENCODER、2=RUN_TO_POSITION、3=STOP_AND_RESET_ENCODER、4 以上保留 |
| `zeroPower` | uint8 | 0=BRAKE、1=FLOAT（內建車四輪取 FL 的值；不一致時以 BRAKE 為準，並寫入 log） |
| `resetEncoder` | uint8 | 1 = 這個 tick 發生了 `STOP_AND_RESET_ENCODER`（**僅供資訊**）。歸零由假 SDK 以偏移實作（重置模式下 `getCurrentPosition()` 讀 0），Unity **不要**把底盤編碼器歸零——輪子外觀與之後的 TICK 都依賴累計值 |

RUN_USING_ENCODER 的速度閉迴路（`setVelocity`）：Phase 2 在假 SDK 內以「功率 = 目標速度 / 馬達最大 tick 速度」近似，不做 PID。

## 4a. 額外裝置（階段 3：吸球、飛輪、送球、壓縮量伺服）

機器人設定檔（RobotConfig）裡角色為吸球／飛輪／送球／伺服的零件，會變成 `hardwareMap` 裡的裝置，名稱 = 設定的硬體名稱。

- `HARDWARE`（Unity → Java）：`uint8 count`，每筆 `string name`、`uint8 kind`（0 = 馬達、1 = 伺服）、`float64 ticksPerRev`、`float64 maxRpm`。Unity 在連線後與每次裝置清單變動時送出，**一定在 INIT 之前**；Java 在 INIT 時依最後一份清單建立 `HardwareMap`。沒收到 = 空清單 = 階段 2 的行為。
- `AUX_TICK`（Unity → Java）：`uint32 tickIndex`、`uint8 count`，每個裝置 `float64 ticks`、`float64 velTicksPerSec`（**自 INIT 起算**，伺服填 0）。每個 TICK 之前送；只在清單非空時送。
- `MOTORS` 的第 `4 + k` 項對應 `HARDWARE` 的第 `k` 個裝置。馬達項目同 §4；**伺服**項目 `runMode = 10`，`power` 欄位 = 位置 [0,1]（已套用 `Direction` 與 `scaleRange`），`-1` = 程式從未指令。
- 假 SDK：馬達是 `DcMotorEx`（`getVelocity`、`getCurrentPosition` 來自 `AUX_TICK`），伺服是 `Servo`。

## 5. 內建車硬體表（Phase 2 唯一的 `HardwareMap`）

來源：`BuiltinRobot`、`MecanumChassis`、`MotorCatalog`。

| 順序 | 名稱 | 型號 | tick/rev | `mountSign` | 說明 |
|---|---|---|---|---|---|
| 0 | `frontLeft` | `gobilda-5203-312` | 537.7 | +1 | 前左 |
| 1 | `frontRight` | `gobilda-5203-312` | 537.7 | −1 | 前右 |
| 2 | `backLeft` | `gobilda-5203-312` | 537.7 | +1 | 後左 |
| 3 | `backRight` | `gobilda-5203-312` | 537.7 | −1 | 後右 |

- `mountSign`：模擬真實機器人左右馬達鏡像安裝。**未反向（FORWARD）時，左側正功率讓車往前，右側正功率讓車往後**，所以右側馬達要 `setDirection(REVERSE)`。FTCLib 的 `MecanumDrive` 預設 `rightSideInverted = true`，會自行把右側功率反號，因此用 `MecanumDrive` 時**不要**再對右側 `Motor.setInverted(true)`（反號兩次，四輪同向）；直接用 `Motor` 時才需要 `setInverted(true)`（它內部呼叫 `setDirection(REVERSE)`）。
  - `MecanumChassis.WheelPower[i] = power[i] * mountSign[i]`；`encoderTicks[i] = chassis.EncoderTicks[i] * mountSign[i]`。
  - **待驗證**：隊上 TeamCode 實際反向的是左側還是右側。若是左側，改表中的 `mountSign` 即可，協定不變。
- `imu`：型號 REV 內建 IMU，`RevHubOrientationOnRobot` 的方向設定在 Phase 2 不影響輸出（朝向直接取車身）。`resetYaw()` 由 Java 端記錄偏移，不送回 Unity。
- 電壓感測器名稱：`Control Hub`，固定 12.5 V。
- 沒有的裝置：`hardwareMap.get(...)` 找不到名稱時，丟出與真 SDK 相同的 `IllegalArgumentException`（訊息格式 `Unable to find a hardware device with name "xxx" and type DcMotor`）。

## 6. 缺少符號（`COMPILE_RESULT` 的 `missing`）

每筆：`string fromClass, string owner, string member(含 descriptor；整個類別缺少時為空), string reason`，`reason` ∈ `notImplemented`（假 SDK 沒有）、`phase5`（Pedro / Pinpoint / LynxModule 等已知後續階段）。

- `fromClass` 是**作為掃描起點的 OpMode 類別**（dotted 名稱，如 `org.firstinspires.ftc.teamcode.Auto`），不是實際引用該符號的類別。Java 對每個 OpMode 分開掃描，Unity 依此只擋住會失敗的 OpMode，其餘照常可 INIT。
- 同一個 OpMode 內，同一個 `owner#member` 只回報一次。

## 7. 測試用 golden bytes

Task 2 Step 1 把下列範例訊息的位元組存成雙邊共用的 `docs/spec/protocol-golden.hex`，C# 與 Java 各自測編解碼與它一致：
`HELLO(1)`、`HARDWARE`（intake 馬達 + compression 伺服）、`AUX_TICK`、`TICK`（tickIndex=1、simTimeNs=8333333、gamepad1.left_stick_y=-1、其餘 0）、`MOTORS`（四個 power = 0.5、−0.5、0.25、0）、`COMPILE_RESULT`（一筆診斷）。

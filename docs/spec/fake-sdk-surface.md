# 假 FTC SDK 範圍清單

> 規格來源：真 SDK 12.0.0 / FTCLib 2.1.1 的 `.aar`（`Tools/extract-sdk.ps1` 解到 `Tools/sdk-ref/`）。
> 假 SDK 每個型別的種類（class / interface / enum）與每個方法 descriptor 必須與真 jar 的 `javap -s -p` 輸出一致。
> 重新產生本清單：`java Tools/robot-host/tools/ListRefs.java Tools/sdk-ref/ftclib-core.jar --members`

## A. FTCLib 2.1.1 引用的外部符號（不在 FTCLib 自己 jar 裡，且非 java.*）

共 34 個類別，成員引用如下（格式：`擁有者#名稱descriptor`）。`org/ejml/simple/SimpleMatrix` 是第三方函式庫（Gradle 快取有 `org.ejml`），不屬於假 SDK，載入時直接放進 classpath。

```
android/graphics/Color
android/graphics/Color#HSVToColor(I[F)I
android/graphics/Color#RGBToHSV(III[F)V
android/graphics/Color#alpha(I)I
android/graphics/Color#blue(I)I
android/graphics/Color#green(I)I
android/graphics/Color#red(I)I
android/os/Build
android/os/Build$VERSION
android/os/Build$VERSION#SDK_INTI
android/os/Build$VERSION_CODES
android/util/Log
android/util/Log#println(ILjava/lang/String;Ljava/lang/String;)I
com/qualcomm/hardware/bosch/BNO055IMU
com/qualcomm/hardware/bosch/BNO055IMU#close()V
com/qualcomm/hardware/bosch/BNO055IMU#getAngularOrientation()Lorg/firstinspires/ftc/robotcore/external/navigation/Orientation;
com/qualcomm/hardware/bosch/BNO055IMU#initialize(Lcom/qualcomm/hardware/bosch/BNO055IMU$Parameters;)Z
com/qualcomm/hardware/bosch/BNO055IMU$AngleUnit
com/qualcomm/hardware/bosch/BNO055IMU$AngleUnit#DEGREESLcom/qualcomm/hardware/bosch/BNO055IMU$AngleUnit;
com/qualcomm/hardware/bosch/BNO055IMU$Parameters
com/qualcomm/hardware/bosch/BNO055IMU$Parameters#<init>()V
com/qualcomm/hardware/bosch/BNO055IMU$Parameters#angleUnitLcom/qualcomm/hardware/bosch/BNO055IMU$AngleUnit;
com/qualcomm/hardware/bosch/BNO055IMU$Parameters#calibrationDataFileLjava/lang/String;
com/qualcomm/hardware/bosch/BNO055IMU$Parameters#loggingEnabledZ
com/qualcomm/hardware/bosch/BNO055IMU$Parameters#loggingTagLjava/lang/String;
com/qualcomm/robotcore/eventloop/opmode/LinearOpMode
com/qualcomm/robotcore/eventloop/opmode/LinearOpMode#<init>()V
com/qualcomm/robotcore/hardware/CRServo
com/qualcomm/robotcore/hardware/CRServo#close()V
com/qualcomm/robotcore/hardware/CRServo#getDirection()Lcom/qualcomm/robotcore/hardware/DcMotorSimple$Direction;
com/qualcomm/robotcore/hardware/CRServo#getPower()D
com/qualcomm/robotcore/hardware/CRServo#setDirection(Lcom/qualcomm/robotcore/hardware/DcMotorSimple$Direction;)V
com/qualcomm/robotcore/hardware/CRServo#setPower(D)V
com/qualcomm/robotcore/hardware/ColorSensor
com/qualcomm/robotcore/hardware/ColorSensor#alpha()I
com/qualcomm/robotcore/hardware/ColorSensor#blue()I
com/qualcomm/robotcore/hardware/ColorSensor#close()V
com/qualcomm/robotcore/hardware/ColorSensor#green()I
com/qualcomm/robotcore/hardware/ColorSensor#red()I
com/qualcomm/robotcore/hardware/DcMotor
com/qualcomm/robotcore/hardware/DcMotor#close()V
com/qualcomm/robotcore/hardware/DcMotor#getCurrentPosition()I
com/qualcomm/robotcore/hardware/DcMotor#getDeviceName()Ljava/lang/String;
com/qualcomm/robotcore/hardware/DcMotor#getDirection()Lcom/qualcomm/robotcore/hardware/DcMotorSimple$Direction;
com/qualcomm/robotcore/hardware/DcMotor#getManufacturer()Lcom/qualcomm/robotcore/hardware/HardwareDevice$Manufacturer;
com/qualcomm/robotcore/hardware/DcMotor#getMotorType()Lcom/qualcomm/robotcore/hardware/configuration/typecontainers/MotorConfigurationType;
com/qualcomm/robotcore/hardware/DcMotor#getPortNumber()I
com/qualcomm/robotcore/hardware/DcMotor#getPower()D
com/qualcomm/robotcore/hardware/DcMotor#setDirection(Lcom/qualcomm/robotcore/hardware/DcMotorSimple$Direction;)V
com/qualcomm/robotcore/hardware/DcMotor#setMode(Lcom/qualcomm/robotcore/hardware/DcMotor$RunMode;)V
com/qualcomm/robotcore/hardware/DcMotor#setMotorType(Lcom/qualcomm/robotcore/hardware/configuration/typecontainers/MotorConfigurationType;)V
com/qualcomm/robotcore/hardware/DcMotor#setPower(D)V
com/qualcomm/robotcore/hardware/DcMotor#setZeroPowerBehavior(Lcom/qualcomm/robotcore/hardware/DcMotor$ZeroPowerBehavior;)V
com/qualcomm/robotcore/hardware/DcMotor$RunMode
com/qualcomm/robotcore/hardware/DcMotor$RunMode#RUN_WITHOUT_ENCODERLcom/qualcomm/robotcore/hardware/DcMotor$RunMode;
com/qualcomm/robotcore/hardware/DcMotor$RunMode#STOP_AND_RESET_ENCODERLcom/qualcomm/robotcore/hardware/DcMotor$RunMode;
com/qualcomm/robotcore/hardware/DcMotor$ZeroPowerBehavior
com/qualcomm/robotcore/hardware/DcMotor$ZeroPowerBehavior#BRAKELcom/qualcomm/robotcore/hardware/DcMotor$ZeroPowerBehavior;
com/qualcomm/robotcore/hardware/DcMotor$ZeroPowerBehavior#FLOATLcom/qualcomm/robotcore/hardware/DcMotor$ZeroPowerBehavior;
com/qualcomm/robotcore/hardware/DcMotor$ZeroPowerBehavior#UNKNOWNLcom/qualcomm/robotcore/hardware/DcMotor$ZeroPowerBehavior;
com/qualcomm/robotcore/hardware/DcMotorEx
com/qualcomm/robotcore/hardware/DcMotorEx#getMotorType()Lcom/qualcomm/robotcore/hardware/configuration/typecontainers/MotorConfigurationType;
com/qualcomm/robotcore/hardware/DcMotorEx#getVelocity()D
com/qualcomm/robotcore/hardware/DcMotorEx#setPower(D)V
com/qualcomm/robotcore/hardware/DcMotorSimple
com/qualcomm/robotcore/hardware/DcMotorSimple$Direction
com/qualcomm/robotcore/hardware/DcMotorSimple$Direction#FORWARDLcom/qualcomm/robotcore/hardware/DcMotorSimple$Direction;
com/qualcomm/robotcore/hardware/DcMotorSimple$Direction#REVERSELcom/qualcomm/robotcore/hardware/DcMotorSimple$Direction;
com/qualcomm/robotcore/hardware/DistanceSensor
com/qualcomm/robotcore/hardware/DistanceSensor#close()V
com/qualcomm/robotcore/hardware/DistanceSensor#getDistance(Lorg/firstinspires/ftc/robotcore/external/navigation/DistanceUnit;)D
com/qualcomm/robotcore/hardware/Gamepad
com/qualcomm/robotcore/hardware/Gamepad#aZ
com/qualcomm/robotcore/hardware/Gamepad#bZ
com/qualcomm/robotcore/hardware/Gamepad#backZ
com/qualcomm/robotcore/hardware/Gamepad#dpad_downZ
com/qualcomm/robotcore/hardware/Gamepad#dpad_leftZ
com/qualcomm/robotcore/hardware/Gamepad#dpad_rightZ
com/qualcomm/robotcore/hardware/Gamepad#dpad_upZ
com/qualcomm/robotcore/hardware/Gamepad#left_bumperZ
com/qualcomm/robotcore/hardware/Gamepad#left_stick_buttonZ
com/qualcomm/robotcore/hardware/Gamepad#left_stick_xF
com/qualcomm/robotcore/hardware/Gamepad#left_stick_yF
com/qualcomm/robotcore/hardware/Gamepad#left_triggerF
com/qualcomm/robotcore/hardware/Gamepad#right_bumperZ
com/qualcomm/robotcore/hardware/Gamepad#right_stick_buttonZ
com/qualcomm/robotcore/hardware/Gamepad#right_stick_xF
com/qualcomm/robotcore/hardware/Gamepad#right_stick_yF
com/qualcomm/robotcore/hardware/Gamepad#right_triggerF
com/qualcomm/robotcore/hardware/Gamepad#startZ
com/qualcomm/robotcore/hardware/Gamepad#xZ
com/qualcomm/robotcore/hardware/Gamepad#yZ
com/qualcomm/robotcore/hardware/HardwareDevice
com/qualcomm/robotcore/hardware/HardwareDevice$Manufacturer
com/qualcomm/robotcore/hardware/HardwareMap
com/qualcomm/robotcore/hardware/HardwareMap#get(Ljava/lang/Class;Ljava/lang/String;)Ljava/lang/Object;
com/qualcomm/robotcore/hardware/Servo
com/qualcomm/robotcore/hardware/Servo#close()V
com/qualcomm/robotcore/hardware/Servo#getController()Lcom/qualcomm/robotcore/hardware/ServoController;
com/qualcomm/robotcore/hardware/Servo#getDirection()Lcom/qualcomm/robotcore/hardware/Servo$Direction;
com/qualcomm/robotcore/hardware/Servo#getPortNumber()I
com/qualcomm/robotcore/hardware/Servo#getPosition()D
com/qualcomm/robotcore/hardware/Servo#setDirection(Lcom/qualcomm/robotcore/hardware/Servo$Direction;)V
com/qualcomm/robotcore/hardware/Servo#setPosition(D)V
com/qualcomm/robotcore/hardware/Servo$Direction
com/qualcomm/robotcore/hardware/Servo$Direction#FORWARDLcom/qualcomm/robotcore/hardware/Servo$Direction;
com/qualcomm/robotcore/hardware/Servo$Direction#REVERSELcom/qualcomm/robotcore/hardware/Servo$Direction;
com/qualcomm/robotcore/hardware/configuration/typecontainers/MotorConfigurationType
com/qualcomm/robotcore/hardware/configuration/typecontainers/MotorConfigurationType#clone()Lcom/qualcomm/robotcore/hardware/configuration/typecontainers/MotorConfigurationType;
com/qualcomm/robotcore/hardware/configuration/typecontainers/MotorConfigurationType#getAchieveableMaxTicksPerSecond()D
com/qualcomm/robotcore/hardware/configuration/typecontainers/MotorConfigurationType#getMaxRPM()D
com/qualcomm/robotcore/hardware/configuration/typecontainers/MotorConfigurationType#getTicksPerRev()D
com/qualcomm/robotcore/hardware/configuration/typecontainers/MotorConfigurationType#setMaxRPM(D)V
com/qualcomm/robotcore/hardware/configuration/typecontainers/MotorConfigurationType#setTicksPerRev(D)V
com/qualcomm/robotcore/util/ElapsedTime
com/qualcomm/robotcore/util/ElapsedTime#<init>()V
com/qualcomm/robotcore/util/ElapsedTime#<init>(J)V
com/qualcomm/robotcore/util/ElapsedTime#<init>(Lcom/qualcomm/robotcore/util/ElapsedTime$Resolution;)V
com/qualcomm/robotcore/util/ElapsedTime#milliseconds()D
com/qualcomm/robotcore/util/ElapsedTime#nanoseconds()J
com/qualcomm/robotcore/util/ElapsedTime#reset()V
com/qualcomm/robotcore/util/ElapsedTime#seconds()D
com/qualcomm/robotcore/util/ElapsedTime#time(Ljava/util/concurrent/TimeUnit;)J
com/qualcomm/robotcore/util/ElapsedTime$Resolution
com/qualcomm/robotcore/util/ElapsedTime$Resolution#MILLISECONDSLcom/qualcomm/robotcore/util/ElapsedTime$Resolution;
com/qualcomm/robotcore/util/Range
com/qualcomm/robotcore/util/Range#clip(DDD)D
org/firstinspires/ftc/robotcore/external/Telemetry
org/firstinspires/ftc/robotcore/external/Telemetry#addData(Ljava/lang/String;Ljava/lang/Object;)Lorg/firstinspires/ftc/robotcore/external/Telemetry$Item;
org/firstinspires/ftc/robotcore/external/Telemetry#update()Z
org/firstinspires/ftc/robotcore/external/Telemetry$Item
org/firstinspires/ftc/robotcore/external/navigation/AngleUnit
org/firstinspires/ftc/robotcore/external/navigation/AngleUnit#DEGREESLorg/firstinspires/ftc/robotcore/external/navigation/AngleUnit;
org/firstinspires/ftc/robotcore/external/navigation/AngleUnit#RADIANSLorg/firstinspires/ftc/robotcore/external/navigation/AngleUnit;
org/firstinspires/ftc/robotcore/external/navigation/AngleUnit#fromUnit(Lorg/firstinspires/ftc/robotcore/external/navigation/AngleUnit;D)D
org/firstinspires/ftc/robotcore/external/navigation/DistanceUnit
org/firstinspires/ftc/robotcore/external/navigation/DistanceUnit#fromUnit(Lorg/firstinspires/ftc/robotcore/external/navigation/DistanceUnit;D)D
org/firstinspires/ftc/robotcore/external/navigation/Orientation
org/firstinspires/ftc/robotcore/external/navigation/Orientation#firstAngleF
org/firstinspires/ftc/robotcore/external/navigation/Orientation#secondAngleF
org/firstinspires/ftc/robotcore/external/navigation/Orientation#thirdAngleF
```

## B. 範例 TeamCode 另外用到的 SDK API（`Tools/sample-teamcode/`）

- `OpMode` / `LinearOpMode`：`hardwareMap`、`telemetry`、`gamepad1`、`gamepad2`、`waitForStart()`、`opModeIsActive()`、`isStopRequested()`、`sleep(long)`、`runOpMode()`、`init()`、`init_loop()`、`start()`、`loop()`、`stop()`、`getRuntime()`、`resetRuntime()`
- `@TeleOp`、`@Autonomous`（`name`、`group`、`preselectTeleOp`）、`@Disabled`
- `HardwareMap#get(Class,String)`、`HardwareMap#get(String)` 與各 `DeviceMapping`（`dcMotor`、`servo`、`voltageSensor`）
- `DcMotor`/`DcMotorEx`：`setPower`、`getPower`、`setMode`、`getMode`、`setDirection`、`setZeroPowerBehavior`、`getCurrentPosition`、`setTargetPosition`、`getVelocity`
- `IMU`（新版）、`YawPitchRollAngles`、`AngularVelocity`、`Quaternion`（真 SDK 原樣複製）；`RevHubOrientationOnRobot`、`OpenGLMatrix`、`QuaternionBasedImuHelper` 為手寫精簡版——**方向設定（Logo／USB 朝向）不影響輸出**，朝向直接取車身
- `VoltageSensor#getVoltage`：裝置名 `Control Hub`，電壓取自 TICK（預設 12.5 V）
- 內建 IMU 以 `"imu"` 登記，同一個代理同時實作新版 `IMU` 與舊版 `BNO055IMU`
- `Telemetry`：`addData`、`addLine`、`update`、`clear`、`setAutoClear`

## C. Pedro 3.0.2 / tuning 1.0.0 引用的外部符號（Task 3 實測，對 fake-sdk.jar 比對）

指令：`java Tools/robot-host/tools/CheckSurface.java Tools/sdk-ref/pedro-<x>.jar Tools/fake-sdk/out/fake-sdk.jar com/pedropathing/,org/ejml/`

- **pedro-core**：0 項缺少（純數學/路徑，不依賴 SDK）
- **pedro-revhub**（Mecanum/Swerve 底盤、定位器）：缺少的有 `GoBildaPinpointDriver`、`OctoQuad`、`SparkFunOTOS`、`IMU`（新版）、`YawPitchRollAngles`、`Pose2D`、`AnalogInput`。**Phase 5 實作**（`Mecanum` 這條路徑本身可達範圍內 0 項缺少）
- **pedro-tuning**：另外依賴重套件 —— `gson`、`NanoHTTPD`/`NanoWSD`（內建網頁伺服器）、`dev.frozenmilk.sinister`（OpMode 註冊掃描）、`FtcEventLoop`、`OpModeManagerImpl`、`android.content.Context`。Pedro tuning 調參程式需要 Phase 5 另行處理（可能要替身或略過網頁伺服器部分）

載入時掃描對這些符號回報 `phase5`，不讓 OpMode 跑到一半才爆。

## D. 已知缺口與決定

- `android.graphics.Color`、`android.os.Build*`、`android.util.Log`：提供最小替身（FTCLib 引用）
- `BNO055IMU`（舊版 IMU）：FTCLib 引用，提供介面與 `Parameters`、`AngleUnit`；Task 7 已實作：與新版 IMU 共用同一個裝置（FTCLib `RevIMU` 走這條）；`getAngularOrientation()` 回傳 ZYX 內在角，第一個角 = heading，單位依 `Parameters.angleUnit`
- `ColorSensor`、`DistanceSensor`、`MotorConfigurationType`：只提供型別（FTCLib 載入需要）；沒有對應內建硬體

## E. 假 SDK 的組成（Task 3 實作）

`Tools/fake-sdk/build.ps1` 產生 `Tools/fake-sdk/out/fake-sdk.jar`，由兩部分組成：

1. **從真 SDK 原樣複製的乾淨閉包**（`clean-roots.txt`，`Tools/robot-host/tools/CopyClean.java`）：介面、列舉、註解（`DcMotor`、`DcMotorEx`、`Servo`、`Telemetry`、`AngleUnit`、`TeleOp` 等），確保簽名與真 SDK 逐位元相同。閉包同時追蹤方法描述子與泛型簽名裡的型別（`Telemetry.addData(String, Func)` 需要 `Func`）。只複製不碰 android\/gson 等重套件的類別。**此 jar 在本機從使用者自己的 Gradle 快取建置，不進版控；發佈時需附 FTC SDK 的 BSD-3-Clause-Clear 授權聲明。**
2. **手寫來源**（`Tools/fake-sdk/src/`）：`OpMode`、`LinearOpMode`、`Gamepad`、`HardwareMap`、`ElapsedTime`、`MotorConfigurationType`、`Orientation`、`BNO055IMU`、`PIDCoefficients`、`PIDFCoefficients`、`android.*` 替身，以及模擬器專用的 `com.ftcsim.host.SimClock`、`OpModeAccess`。

## F. 目前尚未實作（後續任務）

`DcMotor`/`Servo`/`Telemetry` 的**實作類別**與 `IMU`（新版）、`VoltageSensor` 實作（Task 5、7）；`HardwareMap` 的裝置由模擬器依內建車硬體表 `put`。


## Task 7 補充：馬達行為

- `STOP_AND_RESET_ENCODER`：Java 端以偏移實作，重置模式下 `getCurrentPosition()` 讀 0。
- `RUN_TO_POSITION`：簡化比例控制（差 100 ticks 以上全速，功率上限 = |setPower|，容許誤差 10 ticks），`isBusy()` 在誤差大於容許值時為 true。沒有真馬控的 PID 與加減速；需要精準位置控制的程式請用 Phase 5 的模型。
- `setVelocity`：以功率近似（`v / 最大 ticks/s`），非閉迴路。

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
- `IMU`、`RevHubOrientationOnRobot`、`YawPitchRollAngles`（Task 7）
- `VoltageSensor#getVoltage`（Task 7）
- `Telemetry`：`addData`、`addLine`、`update`、`clear`、`setAutoClear`

## C. Pedro 3.0.2 / tuning 1.0.0 引用的外部符號

掃描指令：`java Tools/robot-host/tools/ListRefs.java Tools/sdk-ref/pedro-core.jar`（並對 `pedro-revhub.jar`、`pedro-tuning.jar` 重複）。
**Phase 2 不實作**；載入時掃描只標示「缺少，Phase 5 實作」。

## D. 已知缺口與決定

- `android.graphics.Color`、`android.os.Build*`、`android.util.Log`：提供最小替身（FTCLib 引用）
- `BNO055IMU`（舊版 IMU）：FTCLib 引用，提供介面與 `Parameters`、`AngleUnit`；行為留待 Task 7 視使用情形決定
- `ColorSensor`、`DistanceSensor`、`MotorConfigurationType`：只提供型別（FTCLib 載入需要）；沒有對應內建硬體

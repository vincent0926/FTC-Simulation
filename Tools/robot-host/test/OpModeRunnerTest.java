import com.ftcsim.host.*;

import java.nio.file.*;
import java.util.*;
import java.util.concurrent.*;

/**
 * OpModeRunner 的 JVM 測試（不開 socket）。用法：OpModeRunnerTest <fake-sdk.jar> <ftclib.jar> <work> <dir>...
 * 每個 <dir>（opmodes 夾具、sample-teamcode 的 good/busy/throws）複製進同一個 TeamCode 資料夾，用假 SDK 編譯一次，
 * 之後都走與正式相同的路徑：OpModeRunner → 新的 SimLoader → SimSession。
 */
public class OpModeRunnerTest {
    static int failures = 0;
    static final BlockingQueue<Protocol.Frame> frames = new LinkedBlockingQueue<>();
    static final List<Protocol.Frame> all = new ArrayList<>();
    static final List<String> log = Collections.synchronizedList(new ArrayList<>());
    static long tickIndex = 0;
    static OpModeRunner runner;

    static void check(String name, boolean ok) {
        System.out.println((ok ? "PASS " : "FAIL ") + name);
        if (!ok) failures++;
    }

    static final Set<String> SAMPLE = Set.of("LinearMecanumTeleOp", "FtcLibMecanumTeleOp", "BusyLoopOpMode", "ThrowingOpMode");

    static String cls(String simple) {
        return (SAMPLE.contains(simple) ? "org.firstinspires.ftc.teamcode.sample." : "org.firstinspires.ftc.teamcode.test.") + simple;
    }

    static Protocol.Tick tick(float leftY) {
        long i = tickIndex++;
        Protocol.GamepadBlock g = new Protocol.GamepadBlock(true, 0, leftY, 0, 0, 0, 0, 0);
        return new Protocol.Tick(i, i * 8_333_333L, g, Protocol.GamepadBlock.EMPTY, new double[4], new double[4], 0, 0, 0, 0, 12.5f);
    }

    /** 帶感測器資料的 tick：encoder（FL, FR, BL, BR；已套 mountSign、未套 Direction）、yaw（rad）。 */
    static Protocol.Tick sensorTick(boolean buttonA, double[] enc, double[] vel, float yaw, float yawRate) {
        long i = tickIndex++;
        Protocol.GamepadBlock g = new Protocol.GamepadBlock(true, 0, 0, 0, 0, 0, 0, buttonA ? 1 : 0);
        return new Protocol.Tick(i, i * 8_333_333L, g, Protocol.GamepadBlock.EMPTY, enc, vel, yaw, 0, 0, yawRate, 12.5f);
    }

    static String lastTelemetry(String key) {
        List<String> t = telemetry();
        if (t.isEmpty()) return "";
        for (String line : t.get(t.size() - 1).split("\n")) if (line.startsWith(key + " : ")) return line.substring(key.length() + 3);
        return "";
    }

    static Protocol.Motors pump(int n, float leftY) {
        Protocol.Motors m = null;
        for (int i = 0; i < n; i++) m = runner.onTick(tick(leftY));
        return m;
    }

    static void drain() {
        Protocol.Frame f;
        while ((f = frames.poll()) != null) all.add(f);
    }

    /** 一邊餵 tick 一邊等 STATE；回傳是否在 wallMs 內等到。 */
    static boolean waitState(int state, long wallMs) {
        long end = System.nanoTime() + wallMs * 1_000_000L;
        while (System.nanoTime() < end) {
            drain();
            if (runner.state() == state) return true;
            runner.onTick(tick(0));
            try { Thread.sleep(2); } catch (InterruptedException e) { return false; }
        }
        drain();
        return runner.state() == state;
    }

    static List<Integer> states() {
        drain();
        List<Integer> l = new ArrayList<>();
        for (Protocol.Frame f : all) if (f.type() == Protocol.STATE) l.add(Protocol.decodeState(f.payload()));
        return l;
    }

    static List<Protocol.ErrorMsg> errors() {
        drain();
        List<Protocol.ErrorMsg> l = new ArrayList<>();
        for (Protocol.Frame f : all) if (f.type() == Protocol.ERROR) l.add(Protocol.decodeError(f.payload()));
        return l;
    }

    static List<String> telemetry() {
        drain();
        List<String> l = new ArrayList<>();
        for (Protocol.Frame f : all) if (f.type() == Protocol.TELEMETRY) l.add(Protocol.decodeString(f.payload()));
        return l;
    }

    static void resetCapture() { drain(); all.clear(); log.clear(); }

    static boolean allZero(Protocol.Motors m) {
        for (Protocol.MotorCmd c : m.motors()) if (c.power() != 0f) return false;
        return true;
    }

    static void finishSession() {
        runner.stop();
        waitState(3, 3000);
        if (runner.state() == 4) waitState(4, 10);
    }

    public static void main(String[] a) throws Exception {
        Path fake = Path.of(a[0]), ftclib = Path.of(a[1]), work = Path.of(a[2]);
        Path src = work.resolve("teamcode"), classes = work.resolve("classes");
        if (Files.exists(work)) try (var s = Files.walk(work)) { s.sorted(Comparator.reverseOrder()).forEach(p -> p.toFile().delete()); }
        Files.createDirectories(src);
        for (int i = 3; i < a.length; i++) {
            try (var s = Files.walk(Path.of(a[i]))) {
                for (Path p : (Iterable<Path>) s.filter(x -> x.toString().endsWith(".java"))::iterator)
                    Files.copy(p, src.resolve(p.getFileName()), StandardCopyOption.REPLACE_EXISTING);
            }
        }
        List<Path> libs = List.of(fake, ftclib);
        Compiler.Result cr = Compiler.compile(src, classes, libs);
        check("Compile_TestTeamCode", cr.ok());
        if (!cr.ok()) { cr.diagnostics().forEach(System.out::println); System.exit(1); }

        System.getProperties().put("ftcsim.log", log);
        List<Path> cp = new ArrayList<>(libs); cp.add(classes);
        for (Runnable t : new Runnable[]{
            OpModeRunnerTest::lifecycleOrder, OpModeRunnerTest::oncePerTick, OpModeRunnerTest::staticStateResets,
            OpModeRunnerTest::stopInterruptsSleep, OpModeRunnerTest::sleepUsesSimTime, OpModeRunnerTest::terminateIsNotError,
            OpModeRunnerTest::iterInitFailure, OpModeRunnerTest::linearDrivesMotors, OpModeRunnerTest::exceptionZeroesPower,
            OpModeRunnerTest::stopKillsBusyLoop, OpModeRunnerTest::ftcLibCommandOpMode, OpModeRunnerTest::telemetryText,
            OpModeRunnerTest::encoders, OpModeRunnerTest::imuAndVoltage, OpModeRunnerTest::runToPositionAndBno,
        }) {
            runner = new OpModeRunner((type, p) -> frames.add(new Protocol.Frame(type, p)), cp);
            resetCapture();
            try { t.run(); }
            catch (Throwable e) { check("Unexpected exception: " + e, false); e.printStackTrace(System.out); }
            runner.shutdown();
        }
        System.out.println(failures == 0 ? "ALL PASS" : failures + " FAILED");
        System.exit(failures == 0 ? 0 : 1);
    }

    // ---------- 測試 ----------

    static void lifecycleOrder() {
        runner.init(cls("IterOpMode"));
        check("Lifecycle: INIT → INITED", waitState(1, 3000));
        pump(5, 0);
        runner.start();
        check("Lifecycle: START → RUNNING", waitState(2, 3000));
        pump(5, 0);
        finishSession();
        check("Lifecycle: stop → STOPPED", runner.state() == 3);
        check("Lifecycle_OrderOfCalls", log.size() >= 5 && log.subList(0, 4).equals(List.of("init", "init_loop", "start", "loop"))
            && log.get(log.size() - 1).startsWith("stop loops="));
        check("Lifecycle: STATE 順序 1,2,3", states().equals(List.of(1, 2, 3)));
    }

    static void oncePerTick() {
        runner.init(cls("IterOpMode"));
        waitState(1, 3000);
        runner.start();
        waitState(2, 3000);
        long before = tickIndex;
        pump(20, 0);
        long ticks = tickIndex - before;
        finishSession();
        String stop = log.get(log.size() - 1);
        int loops = Integer.parseInt(stop.substring("stop loops=".length()));
        check("loop() 每個 tick 最多一輪（ticks=" + ticks + " loops=" + loops + "）", loops >= 15 && loops <= ticks + 2);
    }

    static void staticStateResets() {
        runner.init(cls("StaticCounterOpMode"));
        waitState(1, 3000);
        runner.init(cls("StaticCounterOpMode"));
        waitState(1, 3000);
        check("StaticState_ResetsPerInit（兩次 INIT 都是 count=1）", log.equals(List.of("count=1", "count=1")));
    }

    static void stopInterruptsSleep() {
        runner.init(cls("SleepOpMode"));
        waitState(1, 3000);
        runner.start();
        waitState(2, 3000);
        pump(3, 0);
        long t0 = System.nanoTime();
        runner.stop();
        boolean ok = waitState(3, 1500);
        long ms = (System.nanoTime() - t0) / 1_000_000;
        // 與真 SDK 相同：sleep() 被中斷時吞掉例外、回復中斷旗標後返回，所以 afterSleep 會被記錄（沒有等滿 60 秒才是重點）
        check("Stop_InterruptsSleep（" + ms + " ms 內 STOPPED，60 秒的 sleep 被中斷）", ok && ms < 1500 && log.contains("afterSleep"));
        check("Stop_InterruptsSleep: 沒有 ERROR", errors().isEmpty());
    }

    static void sleepUsesSimTime() {
        runner.init(cls("ShortSleepOpMode"));
        waitState(1, 3000);
        runner.start();
        waitState(2, 3000);
        pump(5, 0);       // 約 41 ms 模擬時間
        check("sleep(100) 在 100 ms 模擬時間前不返回", !log.contains("woke"));
        pump(12, 0);      // 再約 100 ms
        check("sleep(100) 在模擬時間過了之後返回", log.contains("woke"));
    }

    static void terminateIsNotError() {
        runner.init(cls("TerminateOpMode"));
        waitState(1, 3000);
        runner.start();
        boolean stopped = waitState(3, 3000);
        check("terminateOpModeNow 進入 STOPPED 且沒有 ERROR", stopped && errors().isEmpty() && !states().contains(4));
    }

    static void iterInitFailure() {
        runner.init(cls("IterThrowsOpMode"));
        boolean err = waitState(4, 3000);
        List<Protocol.ErrorMsg> e = errors();
        check("init() 丟例外 → ERROR kind=exception 且訊息含裝置名稱",
            err && e.size() == 1 && e.get(0).kind().equals("exception") && e.get(0).message().contains("noSuchMotor"));
        check("init() 失敗時不呼叫 stop()", !log.contains("stop-after-init-failure"));
    }

    static void linearDrivesMotors() {
        runner.init(cls("LinearMecanumTeleOp"));
        waitState(1, 3000);
        Protocol.Motors idle = pump(3, -1f);
        check("INIT 後未 START：搖桿不影響馬達", allZero(idle));
        runner.start();
        waitState(2, 3000);
        Protocol.Motors m = pump(6, -1f);
        float[] p = new float[4];
        for (int i = 0; i < 4; i++) p[i] = m.motors().get(i).power();
        check("搖桿往前（left_stick_y=-1）→ FL,FR,BL,BR = 1,-1,1,-1（右側 REVERSE 已套用）",
            Arrays.equals(p, new float[]{1f, -1f, 1f, -1f}));
        check("MOTORS.tickIndex 對應最後一個 TICK", m.tickIndex() == tickIndex - 1);
        finishSession();
        check("STOP 後馬達歸零", allZero(runner.onTick(tick(-1f))));
    }

    static void exceptionZeroesPower() {
        runner.init(cls("ThrowingOpMode"));
        waitState(1, 3000);
        runner.start();
        Protocol.Motors m = pump(3, 0);
        check("例外前馬達有功率", m.motors().get(0).power() == 0.5f);
        boolean err = waitState(4, 3000);   // sleep(200) 約 24 個 tick
        List<Protocol.ErrorMsg> e = errors();
        check("Exception_StopsOpMode：ERROR kind=exception 並帶 stack trace",
            err && e.size() == 1 && e.get(0).kind().equals("exception") && e.get(0).message().contains("故意丟出的例外")
                && e.get(0).stackTrace().contains("ThrowingOpMode.runOpMode"));
        check("Exception_ZeroesPower：之後 MOTORS 全為 0", allZero(runner.onTick(tick(0))));
    }

    static void stopKillsBusyLoop() {
        runner.stopTimeoutMs = 500;
        runner.init(cls("BusyLoopOpMode"));
        waitState(1, 3000);
        runner.start();
        waitState(2, 3000);
        long t0 = System.nanoTime();
        runner.stop();
        boolean ok = waitState(3, 2500);
        long ms = (System.nanoTime() - t0) / 1_000_000;
        List<Protocol.ErrorMsg> e = errors();
        check("Stop_KillsBusyLoop：逾時後進入 STOPPED（" + ms + " ms）", ok && ms < 2000);
        check("Stop_KillsBusyLoop：回報 ERROR kind=stuck", e.size() == 1 && e.get(0).kind().equals("stuck"));
        check("Stop_KillsBusyLoop：之後 MOTORS 全為 0", allZero(runner.onTick(tick(0))));
        // 殭屍執行緒還在空轉，下一次 INIT 要能正常運作
        runner.init(cls("LinearMecanumTeleOp"));
        boolean inited = waitState(1, 3000);
        runner.start();
        waitState(2, 3000);
        Protocol.Motors m = pump(6, -1f);
        check("放棄死迴圈後，下一次 INIT 正常運作", inited && m.motors().get(0).power() == 1f);
    }

    static void ftcLibCommandOpMode() {
        runner.init(cls("FtcLibMecanumTeleOp"));
        boolean inited = waitState(1, 5000);
        runner.start();
        boolean running = waitState(2, 3000);
        Protocol.Motors m = pump(10, -1f);
        float fl = m.motors().get(0).power(), fr = m.motors().get(1).power();
        check("FtcLibCommandOpMode：INIT/START", inited && running);
        check("FtcLibCommandOpMode：搖桿往前 → FL=+1、FR=-1（MecanumDrive 預設 rightSideInverted）；實際 " + m.motors().stream().map(c -> String.valueOf(c.power())).toList(), fl > 0.5f && fr < -0.5f);
        long t0 = System.nanoTime();
        runner.stop();
        boolean stopped = waitState(3, 1500);
        check("FtcLibCommandOpMode：STOP 後 " + (System.nanoTime() - t0) / 1_000_000 + " ms 內 STOPPED", stopped && errors().isEmpty());
        check("FtcLibCommandOpMode：STOP 後馬達歸零", allZero(runner.onTick(tick(-1f))));
        // 再 INIT 一次：新的 ClassLoader 裡 CommandScheduler 是全新的，不殘留上一場的 command
        runner.init(cls("FtcLibMecanumTeleOp"));
        waitState(1, 5000);
        runner.start();
        waitState(2, 3000);
        Protocol.Motors m2 = pump(10, 0f);
        check("FtcLibCommandOpMode：第二次 INIT 搖桿放開 → 馬達為 0（沒有殘留）", allZero(m2));
    }

    static void telemetryText() {
        runner.init(cls("IterOpMode"));
        waitState(1, 3000);
        runner.start();
        waitState(2, 3000);
        pump(3, 0);
        List<String> t = telemetry();
        check("Telemetry：update() 送出整份文字", !t.isEmpty() && t.get(t.size() - 1).matches("loops : \\d+"));
    }

    static void encoders() {
        runner.init(cls("SensorOpMode"));
        boolean ok = waitState(1, 5000);
        List<Protocol.ErrorMsg> errs = errors();
        check("Sensors: INIT（IMU、RevHubOrientationOnRobot、VoltageSensor 都取得到）" + (errs.isEmpty() ? "" : " :: " + errs.get(0).message() + " :: " + errs.get(0).stackTrace().replace("\n", " | ")), ok && errs.isEmpty());
        runner.start();
        waitState(2, 3000);
        // FL 正轉 1000 tick；FR 的 mountSign 已套用（-1），所以前進時原始值為負；Direction=REVERSE 讓 getCurrentPosition 變回正的
        double[] enc = {1000, -800, 0, 0}, vel = {200, -150, 0, 0};
        for (int i = 0; i < 3; i++) runner.onTick(sensorTick(false, enc, vel, 0f, 0f));
        check("Encoder: FL 位置 = 1000、FR（REVERSE）= 800", lastTelemetry("pos").equals("1000,800"));
        check("Encoder: 速度同符號規則", lastTelemetry("vel").equals("200.0,150.0"));
        // 按 A → FL 先重置（重置模式下讀 0），之後從 0 起算
        for (int i = 0; i < 2; i++) runner.onTick(sensorTick(true, enc, vel, 0f, 0f));
        double[] enc2 = {1250, -800, 0, 0};
        for (int i = 0; i < 3; i++) runner.onTick(sensorTick(false, enc2, vel, 0f, 0f));
        check("Encoder_ResetZeroes: 重置後 FL 從 0 起算（250），FR 不受影響；實際 " + lastTelemetry("pos"), lastTelemetry("pos").equals("250,800"));
        // MOTORS 帶出 runMode / zeroPower：FL 設 FLOAT 與 RUN_WITHOUT_ENCODER
        Protocol.Motors m = runner.onTick(sensorTick(false, enc2, vel, 0f, 0f));
        check("ZeroPowerBehavior: FL=FLOAT(1)、其他 BRAKE(0)", m.motors().get(0).zeroPower() == 1 && m.motors().get(1).zeroPower() == 0);
        check("RunMode: FL = RUN_WITHOUT_ENCODER(0)", m.motors().get(0).runMode() == 0);
    }

    static void imuAndVoltage() {
        runner.init(cls("SensorOpMode"));
        waitState(1, 5000);
        runner.start();
        waitState(2, 3000);
        float yaw = (float) Math.toRadians(90);
        for (int i = 0; i < 3; i++) runner.onTick(sensorTick(false, new double[4], new double[4], yaw, 1f));
        check("Imu: yaw 90°（逆時針為正）", lastTelemetry("yaw").equals("90.0"));
        check("Imu: getRobotOrientation(ZYX) 第一個角 = yaw", lastTelemetry("yawZYX").equals("90.0"));
        check("Imu: 角速度 1 rad/s = 57.3 °/s", lastTelemetry("rate").equals("57.3"));
        check("Voltage: 12.5 V", lastTelemetry("volt").equals("12.50"));
        for (int i = 0; i < 2; i++) runner.onTick(sensorTick(true, new double[4], new double[4], yaw, 0f));
        for (int i = 0; i < 3; i++) runner.onTick(sensorTick(false, new double[4], new double[4], (float) Math.toRadians(100), 0f));
        check("Imu_ResetYaw: 重置後以當下朝向為 0（100° → 10°）", lastTelemetry("yaw").equals("10.0"));
        // yaw 超過 180° 要包回 [-180, 180]
        for (int i = 0; i < 3; i++) runner.onTick(sensorTick(false, new double[4], new double[4], (float) Math.toRadians(300), 0f));
        check("Imu: 超過 180° 包回（300° − 重置偏移 90° = 210° → -150°）", lastTelemetry("yaw").equals("-150.0"));
    }

    static void runToPositionAndBno() {
        runner.init(cls("RttBnoOpMode"));
        check("RttBno: INIT（BNO055IMU 取得到）" + (errors().isEmpty() ? "" : " :: " + errors().get(0).message()), waitState(1, 5000) && errors().isEmpty());
        runner.start();
        waitState(2, 3000);
        float yaw = (float) Math.toRadians(30);
        Protocol.Motors far = runner.onTick(sensorTick(false, new double[]{100, 0, 0, 0}, new double[4], yaw, 0f));
        check("RUN_TO_POSITION: 距離遠 → 功率朝目標、上限 0.5；實際 " + far.motors().get(0).power(), far.motors().get(0).power() > 0.4f && far.motors().get(0).power() <= 0.5f);
        runner.onTick(sensorTick(false, new double[]{100, 0, 0, 0}, new double[4], yaw, 0f));
        check("RUN_TO_POSITION: isBusy = true", lastTelemetry("busy").equals("true"));
        check("BNO055IMU: DEGREES 的 heading = 30", lastTelemetry("heading").equals("30.0"));
        // 到達目標（容許 10 ticks）：功率 0、isBusy = false
        Protocol.Motors near = runner.onTick(sensorTick(false, new double[]{495, 0, 0, 0}, new double[4], yaw, 0f));
        runner.onTick(sensorTick(false, new double[]{495, 0, 0, 0}, new double[4], yaw, 0f));
        check("RUN_TO_POSITION: 到達 → 功率 0", near.motors().get(0).power() == 0f);
        check("RUN_TO_POSITION: 到達 → isBusy = false", lastTelemetry("busy").equals("false"));
    }
}

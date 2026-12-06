package com.ftcsim.sdk;

import com.ftcsim.host.AuxHardware;
import com.ftcsim.host.Protocol;
import com.ftcsim.host.Session;
import com.ftcsim.host.SessionEvents;
import com.ftcsim.host.SimClock;
import com.qualcomm.robotcore.eventloop.opmode.LinearOpMode;
import com.qualcomm.robotcore.eventloop.opmode.OpMode;
import com.qualcomm.robotcore.eventloop.opmode.OpModeAccess;
import com.qualcomm.robotcore.hardware.Gamepad;
import com.qualcomm.robotcore.hardware.HardwareMap;

import java.io.PrintWriter;
import java.io.StringWriter;
import java.util.ArrayList;
import java.util.List;

/**
 * 一次 INIT→STOP 的 OpMode 工作階段（由 host 的 OpModeRunner 以反射建立，與 TeamCode 在同一個 ClassLoader）。
 *
 * 執行緒：每個 OpMode（LinearOpMode 與一般 OpMode）各有一條專屬執行緒，由 TICK 驅動：
 *   - LinearOpMode：呼叫 runOpMode()，在 waitForStart/opModeIsActive/idle/sleep 等待下一個 tick。
 *   - OpMode：init() → 每 tick 一次 init_loop() → START 後先 start() 再每 tick 一次 loop() → stop()。
 * STOP 為協作式：設旗標＋interrupt；仍在純計算死迴圈的執行緒由 OpModeRunner 放棄（見其說明）。
 */
public final class SimSession implements Session {
    /** 內建車硬體表（docs/spec/protocol.md §5）：名稱、tick/rev、最高 RPM。順序即 MOTORS 的順序。 */
    private static final String[] MOTOR_NAMES = {"frontLeft", "frontRight", "backLeft", "backRight"};
    private static final double TICKS_PER_REV = 537.7, MAX_RPM = 312;

    private static final int INITED = 1, RUNNING = 2, STOPPED = 3, ERROR = 4;
    private static final long PARK_TIMEOUT_MS = 20;   // 小於 Unity 的 tickTimeoutMs（50 ms）

    private final String className;
    private final SessionEvents events;
    private final Gamepad gamepad1 = new Gamepad(), gamepad2 = new Gamepad();
    private final SimMotor[] motors = new SimMotor[MOTOR_NAMES.length];
    private final List<Protocol.AuxDevice> auxDevices = AuxHardware.devices;   // INIT 當下的額外裝置（階段 3）
    private final SimMotor[] auxMotors = new SimMotor[auxDevices.size()];
    private final SimServo[] auxServos = new SimServo[auxDevices.size()];
    private final HardwareMap hardwareMap = new HardwareMap();
    private final SimTelemetry telemetry;
    private final SimSensors sensors = new SimSensors();

    private volatile OpMode opMode;
    private volatile Thread thread;
    private volatile boolean stopFlag, startFlag, finished, abandoned;

    public SimSession(String className, SessionEvents events) {
        this.className = className;
        this.events = events;
        this.telemetry = new SimTelemetry(events::telemetry);
        for (int i = 0; i < motors.length; i++) {
            motors[i] = new SimMotor(i, TICKS_PER_REV, MAX_RPM);
            hardwareMap.put(MOTOR_NAMES[i], motors[i].device);
        }
        for (int k = 0; k < auxDevices.size(); k++) {
            Protocol.AuxDevice d = auxDevices.get(k);
            if (d.kind() == Protocol.AUX_SERVO) {
                auxServos[k] = new SimServo();
                hardwareMap.put(d.name(), auxServos[k].device);
            } else {
                auxMotors[k] = new SimMotor(MOTOR_NAMES.length + k, d.ticksPerRev(), d.maxRpm());
                hardwareMap.put(d.name(), auxMotors[k].device);
            }
        }
        hardwareMap.put("imu", sensors.imu);
        hardwareMap.put("Control Hub", sensors.voltage);
    }

    // ---------- Session ----------

    @Override public void begin() {
        Thread t = new Thread(this::run, "opmode-" + className);
        t.setDaemon(true);
        thread = t;
        SimClock.reset();
        SimClock.bindOwner(t);
        t.start();
    }

    @Override public void start() {
        startFlag = true;
        OpMode op = opMode;
        if (op != null) OpModeAccess.markStarted(op);
        events.state(RUNNING);
    }

    @Override public void requestStop() {
        stopFlag = true;
        OpMode op = opMode;
        if (op != null) OpModeAccess.requestStop(op);
        Thread t = thread;
        if (t != null) t.interrupt();
    }

    @Override public boolean awaitFinished(long wallMs) {
        Thread t = thread;
        if (t == null) return true;
        try { t.join(wallMs); } catch (InterruptedException e) { Thread.currentThread().interrupt(); }
        return !t.isAlive();
    }

    @Override public void abandon() {
        abandoned = true;
        finished = true;
        Thread t = thread;
        SimClock.unbindOwner(t);
        SimClock.poke();
        if (t != null) t.interrupt();
    }

    @Override public boolean isFinished() { return finished; }

    @Override public void onTick(Protocol.Tick t) {
        applyGamepad(gamepad1, t.gamepad1());
        applyGamepad(gamepad2, t.gamepad2());
        for (int i = 0; i < motors.length; i++) {
            if (t.encoderTicks() != null && i < t.encoderTicks().length) motors[i].encoderTicks = t.encoderTicks()[i];
            if (t.encoderVel() != null && i < t.encoderVel().length) motors[i].encoderVel = t.encoderVel()[i];
        }
        Protocol.AuxTick at = AuxHardware.latest;
        if (at != null) {
            for (int k = 0; k < auxMotors.length && k < at.ticks().length; k++) {
                if (auxMotors[k] == null) continue;
                auxMotors[k].encoderTicks = at.ticks()[k];
                auxMotors[k].encoderVel = at.vel()[k];
            }
        }
        sensors.yaw = t.yaw(); sensors.pitch = t.pitch(); sensors.roll = t.roll(); sensors.yawRate = t.yawRate(); sensors.battery = t.battery();
        SimClock.advanceAndWait(t.simTimeNs(), PARK_TIMEOUT_MS, () -> finished);
    }

    @Override public Protocol.Motors motors(long tickIndex) {
        List<Protocol.MotorCmd> l = new ArrayList<>();
        for (SimMotor m : motors) {
            boolean reset = m.resetPending;
            m.resetPending = false;
            l.add(new Protocol.MotorCmd(m.outPower(), m.outRunMode(), m.outZeroPower(), reset));
        }
        for (int k = 0; k < auxDevices.size(); k++) {
            if (auxServos[k] != null) l.add(new Protocol.MotorCmd(auxServos[k].outPosition(), Protocol.RUNMODE_SERVO, 0, false));
            else {
                SimMotor m = auxMotors[k];
                boolean reset = m.resetPending;
                m.resetPending = false;
                l.add(new Protocol.MotorCmd(m.outPower(), m.outRunMode(), m.outZeroPower(), reset));
            }
        }
        return new Protocol.Motors(tickIndex, l);
    }

    // ---------- OpMode 執行緒 ----------

    private void run() {
        int terminal = STOPPED;
        try {
            Class<?> c = Class.forName(className, true, getClass().getClassLoader());
            OpMode op = (OpMode) c.getDeclaredConstructor().newInstance();
            OpModeAccess.attach(op, hardwareMap, telemetry.device, gamepad1, gamepad2);
            opMode = op;
            if (stopFlag) OpModeAccess.requestStop(op);
            if (startFlag) OpModeAccess.markStarted(op);
            if (op instanceof LinearOpMode lop) {
                events.state(INITED);
                lop.runOpMode();
            } else {
                runIterative(op);
            }
        } catch (SimClock.ZombieError z) {
            return;                                        // 已被放棄：不再回報任何東西
        } catch (OpModeAccess.TerminateException | InterruptedException e) {
            // terminateOpModeNow()、STOP 時被中斷：正常結束
        } catch (Throwable t) {
            if (stopFlag && isInterruptRelated(t)) {
                // STOP 期間被中斷造成的連帶例外：視為正常結束
            } else {
                terminal = ERROR;
                Throwable r = unwrap(t);
                StringWriter sw = new StringWriter();
                r.printStackTrace(new PrintWriter(sw));
                if (!abandoned) events.error("exception", String.valueOf(r), sw.toString());
            }
        } finally {
            if (!abandoned) {
                finished = true;
                if (events != null) events.state(terminal);
                SimClock.unbindOwner(Thread.currentThread());
                SimClock.poke();
            }
        }
    }

    private void runIterative(OpMode op) throws InterruptedException {
        op.init();                                         // 丟例外就直接往外（不呼叫 stop()）
        events.state(INITED);
        try {
            boolean startCalled = false;
            while (!OpModeAccess.isStopRequested(op)) {
                SimClock.awaitNextTick();
                if (OpModeAccess.isStopRequested(op)) break;
                OpModeAccess.updateTime(op);
                if (!OpModeAccess.isStarted(op)) {
                    op.init_loop();
                } else {
                    if (!startCalled) { startCalled = true; op.start(); }
                    op.loop();
                }
            }
        } catch (InterruptedException | OpModeAccess.TerminateException e) {
            // STOP 或 terminateOpModeNow()：照常呼叫 stop()
        }
        Thread.interrupted();                              // 清掉中斷旗標，stop() 才能正常執行
        if (!abandoned) op.stop();
    }

    private static boolean isInterruptRelated(Throwable t) {
        for (Throwable x = t; x != null; x = x.getCause()) if (x instanceof InterruptedException) return true;
        return false;
    }

    private static Throwable unwrap(Throwable t) {
        return t instanceof java.lang.reflect.InvocationTargetException ite && ite.getCause() != null ? ite.getCause() : t;
    }

    private static void applyGamepad(Gamepad g, Protocol.GamepadBlock b) {
        if (b == null || !b.connected()) { g.copy(new Gamepad()); g.updateDerived(); return; }
        g.left_stick_x = b.lx(); g.left_stick_y = b.ly(); g.right_stick_x = b.rx(); g.right_stick_y = b.ry();
        g.left_trigger = b.lt(); g.right_trigger = b.rt();
        int m = b.buttons();
        g.a = (m & 1) != 0; g.b = (m & 2) != 0; g.x = (m & 4) != 0; g.y = (m & 8) != 0;
        g.dpad_up = (m & 16) != 0; g.dpad_down = (m & 32) != 0; g.dpad_left = (m & 64) != 0; g.dpad_right = (m & 128) != 0;
        g.left_bumper = (m & 256) != 0; g.right_bumper = (m & 512) != 0;
        g.back = (m & 1024) != 0; g.start = (m & 2048) != 0; g.guide = (m & 4096) != 0;
        g.left_stick_button = (m & 8192) != 0; g.right_stick_button = (m & 16384) != 0;
        g.updateDerived();
        g.refreshTimestamp();
    }
}

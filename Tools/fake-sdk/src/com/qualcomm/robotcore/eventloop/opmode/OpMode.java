package com.qualcomm.robotcore.eventloop.opmode;

import com.ftcsim.host.SimClock;
import org.firstinspires.ftc.robotcore.external.Telemetry;

import java.util.HashMap;

/** 與真 SDK 12.0.0 的 OpMode 公開 API 相同（不含 robocol 內部方法）。 */
public abstract class OpMode extends OpModeInternal {
    public static final HashMap<String, Object> blackboard = new HashMap<>();

    public volatile double time = 0.0;
    public int msStuckDetectInit = 5000;
    public int msStuckDetectInitLoop = 5000;
    public int msStuckDetectStart = 5000;
    public int msStuckDetectLoop = 5000;

    private volatile long runtimeStartNs = 0;

    public OpMode() {}

    public abstract void init();

    public void init_loop() {}

    public void start() {}

    public abstract void loop();

    public void stop() {}

    /** 立即結束 OpMode（真 SDK 以例外跳出）。 */
    public final void terminateOpModeNow() { throw new OpModeAccess.TerminateException(); }

    public double getRuntime() { return (SimClock.nanoTime() - runtimeStartNs) / 1.0E9; }

    public void resetRuntime() { runtimeStartNs = SimClock.nanoTime(); }

    public void updateTelemetry(Telemetry telemetry) { telemetry.update(); }

    // 模擬器掛勾（OpModeAccess 呼叫）
    void simResetRuntime() { runtimeStartNs = SimClock.nanoTime(); }
    void simUpdateTime() { time = getRuntime(); }
}

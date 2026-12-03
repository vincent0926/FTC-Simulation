package com.qualcomm.robotcore.eventloop.opmode;

import com.ftcsim.host.SimClock;

/**
 * 與真 SDK 相同的 LinearOpMode。runOpMode() 由模擬器的 OpMode 執行緒呼叫（OpModeRunner，Task 5）。
 * sleep()/idle() 以模擬時間為準；STOP 時被 interrupt 會丟 InterruptedException，與真 SDK 行為一致。
 */
public abstract class LinearOpMode extends OpMode {
    public LinearOpMode() {}

    public abstract void runOpMode() throws InterruptedException;

    public void waitForStart() {
        try {
            while (!isStarted() && !isStopRequested()) {
                SimClock.awaitNextTick();
            }
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
        }
    }

    public final void idle() {
        Thread.yield();
        try {
            SimClock.awaitNextTick();
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
        }
    }

    public final void sleep(long milliseconds) {
        try {
            SimClock.awaitAtLeast(SimClock.nanoTime() + milliseconds * 1000000L);
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
        }
    }

    public final boolean opModeIsActive() {
        boolean active = !isStopRequested() && isStarted();
        if (active) idle();
        return active;
    }

    public final boolean opModeInInit() { return !isStarted() && !isStopRequested(); }

    public final boolean isStarted() { return started || Thread.currentThread().isInterrupted(); }

    public final boolean isStopRequested() { return stopRequested || Thread.currentThread().isInterrupted(); }

    // 真 SDK 中這五個由框架呼叫、LinearOpMode 讓它們不做事
    public final void init() {}
    public final void init_loop() {}
    public final void start() {}
    public final void loop() {}
    public final void stop() {}
}

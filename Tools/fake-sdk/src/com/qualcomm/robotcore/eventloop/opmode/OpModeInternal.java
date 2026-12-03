package com.qualcomm.robotcore.eventloop.opmode;

import com.qualcomm.robotcore.hardware.Gamepad;
import com.qualcomm.robotcore.hardware.HardwareMap;
import org.firstinspires.ftc.robotcore.external.Telemetry;

/** 真 SDK 同名（package-private）父類別，欄位相同。 */
abstract class OpModeInternal {
    public static final int MS_BEFORE_FORCE_STOP_AFTER_STOP_REQUESTED = 1000;

    public volatile Gamepad gamepad1;
    public volatile Gamepad gamepad2;
    public Telemetry telemetry;
    public volatile HardwareMap hardwareMap;
    public int msStuckDetectStop = 1000;

    // --- 模擬器內部狀態（由 OpModeAccess 操作）---
    volatile boolean stopRequested = false;
    volatile boolean started = false;

    public final void requestOpModeStop() { stopRequested = true; }
}

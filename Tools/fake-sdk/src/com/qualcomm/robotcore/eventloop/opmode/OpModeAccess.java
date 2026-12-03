package com.qualcomm.robotcore.eventloop.opmode;

import com.qualcomm.robotcore.hardware.Gamepad;
import com.qualcomm.robotcore.hardware.HardwareMap;
import org.firstinspires.ftc.robotcore.external.Telemetry;

/** 模擬器專用：存取 OpMode 的 package-private 狀態（與真 SDK 無對應）。放在同一個 package 才能碰內部欄位。 */
public final class OpModeAccess {
    private OpModeAccess() {}

    public static final class TerminateException extends RuntimeException {
        public TerminateException() { super("terminateOpModeNow()"); }
    }

    public static void attach(OpMode m, HardwareMap hw, Telemetry t, Gamepad g1, Gamepad g2) {
        m.hardwareMap = hw; m.telemetry = t; m.gamepad1 = g1; m.gamepad2 = g2;
    }
    public static void markStarted(OpMode m) { m.started = true; m.simResetRuntime(); }
    public static void requestStop(OpMode m) { m.stopRequested = true; }
    public static boolean isStarted(OpMode m) { return m.started; }
    public static boolean isStopRequested(OpMode m) { return m.stopRequested; }
    public static void updateTime(OpMode m) { m.simUpdateTime(); }
    public static void resetRuntime(OpMode m) { m.simResetRuntime(); }
}

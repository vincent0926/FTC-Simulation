package com.qualcomm.hardware.rev;

import org.firstinspires.ftc.robotcore.external.navigation.AngleUnit;
import org.firstinspires.ftc.robotcore.external.navigation.AxesOrder;
import org.firstinspires.ftc.robotcore.external.navigation.AxesReference;
import org.firstinspires.ftc.robotcore.external.navigation.Orientation;
import org.firstinspires.ftc.robotcore.external.navigation.Quaternion;

/**
 * 公開 API 與真 SDK 的 RevHubOrientationOnRobot 相同。模擬器（Phase 2）的 IMU 朝向直接取車身，
 * 方向設定不影響輸出（docs/spec/protocol.md §5），所以不做真 SDK 的矩陣運算，只保留簽名。
 */
public class RevHubOrientationOnRobot extends RevImuOrientationOnRobot {
    public enum LogoFacingDirection { UP, DOWN, FORWARD, BACKWARD, LEFT, RIGHT }
    public enum UsbFacingDirection { UP, DOWN, FORWARD, BACKWARD, LEFT, RIGHT }

    private static Quaternion identity() { return new Quaternion(1f, 0f, 0f, 0f, 0L); }

    public RevHubOrientationOnRobot(LogoFacingDirection logoFacingDirection, UsbFacingDirection usbFacingDirection) {
        super(identity());
        if (logoFacingDirection == null || usbFacingDirection == null) throw new IllegalArgumentException("方向不可為 null");
    }

    public RevHubOrientationOnRobot(Orientation orientation) { super(identity()); }

    public RevHubOrientationOnRobot(Quaternion quaternion) { super(identity()); }

    protected static Orientation friendlyApiToOrientation(LogoFacingDirection logo, UsbFacingDirection usb) {
        return new Orientation(AxesReference.EXTRINSIC, AxesOrder.XYZ, AngleUnit.DEGREES, 0f, 0f, 0f, 0L);
    }

    public static Orientation zyxOrientation(double z, double y, double x) {
        return new Orientation(AxesReference.INTRINSIC, AxesOrder.ZYX, AngleUnit.RADIANS, (float) z, (float) y, (float) x, 0L);
    }

    public static Orientation xyzOrientation(double x, double y, double z) {
        return new Orientation(AxesReference.INTRINSIC, AxesOrder.XYZ, AngleUnit.RADIANS, (float) x, (float) y, (float) z, 0L);
    }
}

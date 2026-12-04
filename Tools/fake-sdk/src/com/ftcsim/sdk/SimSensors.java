package com.ftcsim.sdk;

import com.qualcomm.robotcore.hardware.IMU;
import com.qualcomm.robotcore.hardware.VoltageSensor;
import org.firstinspires.ftc.robotcore.external.navigation.AngleUnit;
import org.firstinspires.ftc.robotcore.external.navigation.AngularVelocity;
import org.firstinspires.ftc.robotcore.external.navigation.AxesOrder;
import org.firstinspires.ftc.robotcore.external.navigation.AxesReference;
import org.firstinspires.ftc.robotcore.external.navigation.Orientation;
import org.firstinspires.ftc.robotcore.external.navigation.Quaternion;
import org.firstinspires.ftc.robotcore.external.navigation.YawPitchRollAngles;

/**
 * 內建車的 IMU 與電壓感測器。數值由每個 TICK 更新（機器人座標，逆時針為正，rad）。
 * Phase 2：RevHubOrientationOnRobot 的方向設定不影響輸出（朝向直接取車身）；resetYaw() 由這裡記錄偏移，不回報給 Unity。
 */
final class SimSensors {
    volatile double yaw, pitch, roll, yawRate, battery = 12.5;   // 最近一個 TICK
    private volatile double yawOffset = 0;

    private volatile boolean bnoDegrees = false;   // BNO055IMU.Parameters.angleUnit（FTCLib RevIMU 預設 DEGREES）

    final IMU imu = Stub.proxy(IMU.class, (p, m, a) -> {
        switch (m.getName()) {
            case "getAngularOrientation": {   // 舊版 BNO055IMU：Z-Y-X 內在角，第一個角 = heading
                AngleUnit u = bnoDegrees ? AngleUnit.DEGREES : AngleUnit.RADIANS;
                double y = wrap(yaw - yawOffset);
                return new Orientation(AxesReference.INTRINSIC, AxesOrder.ZYX, u, (float) (bnoDegrees ? Math.toDegrees(y) : y), (float) (bnoDegrees ? Math.toDegrees(pitch) : pitch), (float) (bnoDegrees ? Math.toDegrees(roll) : roll), System.nanoTime());
            }
            case "close": return null;
            case "initialize": {
                if (a.length == 1 && a[0] instanceof com.qualcomm.hardware.bosch.BNO055IMU.Parameters bp) bnoDegrees = bp.angleUnit == com.qualcomm.hardware.bosch.BNO055IMU.AngleUnit.DEGREES;
                return true;
            }
            case "resetYaw": yawOffset = yaw; return null;
            case "getRobotYawPitchRollAngles": return new YawPitchRollAngles(AngleUnit.RADIANS, wrap(yaw - yawOffset), pitch, roll, System.nanoTime());
            case "getRobotOrientationAsQuaternion": {
                double h = wrap(yaw - yawOffset) / 2.0;
                return new Quaternion((float) Math.cos(h), 0f, 0f, (float) Math.sin(h), System.nanoTime());
            }
            case "getRobotAngularVelocity": {
                AngleUnit u = (AngleUnit) a[0];
                float z = (float) (u == AngleUnit.DEGREES ? Math.toDegrees(yawRate) : yawRate);
                return new AngularVelocity(u, 0f, 0f, z, System.nanoTime());
            }
            case "getRobotOrientation": {
                AxesReference ref = (AxesReference) a[0]; AxesOrder order = (AxesOrder) a[1]; AngleUnit u = (AngleUnit) a[2];
                double[] v = new double[3];
                String name = order.name();   // 例如 ZYX：第一個角 = 繞 Z（yaw），第二個 = 繞 Y（pitch），第三個 = 繞 X（roll）
                for (int i = 0; i < 3; i++) {
                    double rad = switch (name.charAt(i)) { case 'Z' -> wrap(yaw - yawOffset); case 'Y' -> pitch; default -> roll; };
                    v[i] = u == AngleUnit.DEGREES ? Math.toDegrees(rad) : rad;
                }
                return new Orientation(ref, order, u, (float) v[0], (float) v[1], (float) v[2], System.nanoTime());
            }
            case "getDeviceName": return "Sim IMU";
            default: return Stub.NOT_HANDLED;
        }
    }, new Class<?>[]{IMU.class, com.qualcomm.hardware.bosch.BNO055IMU.class});

    final VoltageSensor voltage = Stub.proxy(VoltageSensor.class, (p, m, a) ->
        m.getName().equals("getVoltage") ? (Object) battery : m.getName().equals("getDeviceName") ? "Sim Control Hub" : Stub.NOT_HANDLED);

    static double wrap(double rad) {
        double r = rad % (2 * Math.PI);
        if (r > Math.PI) r -= 2 * Math.PI;
        if (r < -Math.PI) r += 2 * Math.PI;
        return r;
    }
}

package com.qualcomm.robotcore.hardware;

import org.firstinspires.ftc.robotcore.external.navigation.AngleUnit;
import org.firstinspires.ftc.robotcore.external.navigation.Quaternion;

/**
 * 真 SDK 的 QuaternionBasedImuHelper 只有 RevImuOrientationOnRobot 的建構子會用到 quaternionFromZAxisRotation。
 * 其餘方法（真 IMU 的四元數管線）模擬器用不到，所以不提供。簽名與真 SDK 相同。
 */
public class QuaternionBasedImuHelper {
    public static Quaternion quaternionFromZAxisRotation(float angle, AngleUnit unit) {
        double rad = unit.toRadians(angle);
        return new Quaternion((float) Math.cos(rad / 2.0), 0f, 0f, (float) Math.sin(rad / 2.0), System.nanoTime());
    }
}

package com.qualcomm.hardware.bosch;

import org.firstinspires.ftc.robotcore.external.navigation.Orientation;

/** 舊版 IMU 介面（FTCLib 的 RevIMU 引用）。只含 FTCLib 用到的成員；內建 IMU 的代理同時實作它與新版 IMU。 */
public interface BNO055IMU extends com.qualcomm.robotcore.hardware.HardwareDevice {
    boolean initialize(Parameters parameters);

    Orientation getAngularOrientation();

    void close();

    enum AngleUnit {
        RADIANS((byte) 1), DEGREES((byte) 0);

        public final byte bVal;

        AngleUnit(byte bVal) { this.bVal = bVal; }

        public org.firstinspires.ftc.robotcore.external.navigation.AngleUnit toAngleUnit() {
            return this == DEGREES ? org.firstinspires.ftc.robotcore.external.navigation.AngleUnit.DEGREES
                                   : org.firstinspires.ftc.robotcore.external.navigation.AngleUnit.RADIANS;
        }

        public static AngleUnit fromAngleUnit(org.firstinspires.ftc.robotcore.external.navigation.AngleUnit unit) {
            return unit == org.firstinspires.ftc.robotcore.external.navigation.AngleUnit.DEGREES ? DEGREES : RADIANS;
        }
    }

    class Parameters implements Cloneable {
        public AngleUnit angleUnit = AngleUnit.RADIANS;
        public String calibrationDataFile = "";
        public boolean loggingEnabled = false;
        public String loggingTag = "BNO055";

        public Parameters() {}

        @Override
        public Parameters clone() {
            try { return (Parameters) super.clone(); }
            catch (CloneNotSupportedException e) { throw new RuntimeException(e); }
        }
    }
}

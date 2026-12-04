package org.firstinspires.ftc.teamcode.test;

import com.qualcomm.hardware.bosch.BNO055IMU;
import com.qualcomm.robotcore.eventloop.opmode.*;
import com.qualcomm.robotcore.hardware.*;

/** RUN_TO_POSITION（目標 500）與舊版 BNO055IMU（FTCLib RevIMU 走這條）。 */
@TeleOp(name = "RttBno", group = "Test")
public class RttBnoOpMode extends LinearOpMode {
    @Override public void runOpMode() throws InterruptedException {
        DcMotorEx m = hardwareMap.get(DcMotorEx.class, "frontLeft");
        BNO055IMU imu = hardwareMap.get(BNO055IMU.class, "imu");
        BNO055IMU.Parameters p = new BNO055IMU.Parameters();
        p.angleUnit = BNO055IMU.AngleUnit.DEGREES;
        imu.initialize(p);
        m.setMode(DcMotor.RunMode.STOP_AND_RESET_ENCODER);
        m.setTargetPosition(500);
        m.setMode(DcMotor.RunMode.RUN_TO_POSITION);
        m.setPower(0.5);
        waitForStart();
        while (opModeIsActive()) {
            telemetry.addData("busy", m.isBusy());
            telemetry.addData("heading", String.format("%.1f", imu.getAngularOrientation().firstAngle));
            telemetry.update();
        }
    }
}

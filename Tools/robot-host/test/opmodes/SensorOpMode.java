package org.firstinspires.ftc.teamcode.test;

import com.qualcomm.hardware.rev.RevHubOrientationOnRobot;
import com.qualcomm.robotcore.eventloop.opmode.*;
import com.qualcomm.robotcore.hardware.*;
import org.firstinspires.ftc.robotcore.external.navigation.AngleUnit;
import org.firstinspires.ftc.robotcore.external.navigation.AxesOrder;
import org.firstinspires.ftc.robotcore.external.navigation.AxesReference;

/** 編碼器、IMU、電壓、ZeroPowerBehavior：每個 tick 把讀到的值放進 telemetry，gamepad1.a 觸發重置。 */
@TeleOp(name = "Sensors", group = "Test")
public class SensorOpMode extends LinearOpMode {
    @Override public void runOpMode() throws InterruptedException {
        DcMotorEx fl = hardwareMap.get(DcMotorEx.class, "frontLeft");
        DcMotorEx fr = hardwareMap.get(DcMotorEx.class, "frontRight");
        fr.setDirection(DcMotorSimple.Direction.REVERSE);
        fl.setMode(DcMotor.RunMode.STOP_AND_RESET_ENCODER);
        fl.setMode(DcMotor.RunMode.RUN_USING_ENCODER);
        fl.setZeroPowerBehavior(DcMotor.ZeroPowerBehavior.FLOAT);
        IMU imu = hardwareMap.get(IMU.class, "imu");
        imu.initialize(new IMU.Parameters(new RevHubOrientationOnRobot(
            RevHubOrientationOnRobot.LogoFacingDirection.UP, RevHubOrientationOnRobot.UsbFacingDirection.FORWARD)));
        VoltageSensor volt = hardwareMap.get(VoltageSensor.class, "Control Hub");
        waitForStart();
        while (opModeIsActive()) {
            if (gamepad1.a) {
                fl.setMode(DcMotor.RunMode.STOP_AND_RESET_ENCODER);
                fl.setMode(DcMotor.RunMode.RUN_WITHOUT_ENCODER);
                imu.resetYaw();
            }
            telemetry.addData("pos", fl.getCurrentPosition() + "," + fr.getCurrentPosition());
            telemetry.addData("vel", String.format("%.1f,%.1f", fl.getVelocity(), fr.getVelocity()));
            telemetry.addData("yaw", String.format("%.1f", imu.getRobotYawPitchRollAngles().getYaw(AngleUnit.DEGREES)));
            telemetry.addData("yawZYX", String.format("%.1f", imu.getRobotOrientation(AxesReference.INTRINSIC, AxesOrder.ZYX, AngleUnit.DEGREES).firstAngle));
            telemetry.addData("rate", String.format("%.1f", imu.getRobotAngularVelocity(AngleUnit.DEGREES).zRotationRate));
            telemetry.addData("volt", String.format("%.2f", volt.getVoltage()));
            telemetry.update();
        }
    }
}

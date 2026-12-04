package org.firstinspires.ftc.teamcode.sample;

import com.qualcomm.robotcore.eventloop.opmode.LinearOpMode;
import com.qualcomm.robotcore.eventloop.opmode.TeleOp;
import com.qualcomm.robotcore.hardware.DcMotorEx;
import com.qualcomm.robotcore.hardware.DcMotorSimple;
import com.qualcomm.robotcore.hardware.IMU;
import com.qualcomm.hardware.rev.RevHubOrientationOnRobot;
import org.firstinspires.ftc.robotcore.external.navigation.AngleUnit;

/** 感測器探針：標準 mecanum 開車（右側 REVERSE），把四輪位置、速度與 IMU yaw 放進 telemetry。給 -opmodetest 驗證感測器正負號用。 */
@TeleOp(name = "SensorProbe", group = "Sample")
public class SensorProbe extends LinearOpMode {
    @Override public void runOpMode() {
        DcMotorEx fl = hardwareMap.get(DcMotorEx.class, "frontLeft");
        DcMotorEx fr = hardwareMap.get(DcMotorEx.class, "frontRight");
        DcMotorEx bl = hardwareMap.get(DcMotorEx.class, "backLeft");
        DcMotorEx br = hardwareMap.get(DcMotorEx.class, "backRight");
        fr.setDirection(DcMotorSimple.Direction.REVERSE);
        br.setDirection(DcMotorSimple.Direction.REVERSE);
        IMU imu = hardwareMap.get(IMU.class, "imu");
        imu.initialize(new IMU.Parameters(new RevHubOrientationOnRobot(
            RevHubOrientationOnRobot.LogoFacingDirection.UP, RevHubOrientationOnRobot.UsbFacingDirection.FORWARD)));
        waitForStart();
        while (opModeIsActive()) {
            double y = -gamepad1.left_stick_y, x = gamepad1.left_stick_x, rx = gamepad1.right_stick_x;   // rx > 0 = 順時針
            fl.setPower(y + x + rx); fr.setPower(y - x - rx); bl.setPower(y - x + rx); br.setPower(y + x - rx);
            telemetry.addData("pos", fl.getCurrentPosition() + "," + fr.getCurrentPosition() + "," + bl.getCurrentPosition() + "," + br.getCurrentPosition());
            telemetry.addData("vel", String.format("%.0f,%.0f", fl.getVelocity(), fr.getVelocity()));
            telemetry.addData("yaw", String.format("%.2f", imu.getRobotYawPitchRollAngles().getYaw(AngleUnit.DEGREES)));
            telemetry.update();
        }
    }
}

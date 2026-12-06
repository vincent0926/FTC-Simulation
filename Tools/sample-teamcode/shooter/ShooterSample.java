package org.firstinspires.ftc.teamcode.sample;

import com.qualcomm.robotcore.eventloop.opmode.LinearOpMode;
import com.qualcomm.robotcore.eventloop.opmode.TeleOp;
import com.qualcomm.robotcore.hardware.DcMotor;
import com.qualcomm.robotcore.hardware.DcMotorEx;
import com.qualcomm.robotcore.hardware.Servo;

/**
 * 吸球／發射範例（階段 3）：照隊上的寫法，用 hardwareMap 名稱 intake / flywheel / feeder / compression。
 * A = 吸球、Y = 飛輪、X = 送球、左扳機 = 壓縮量伺服位置。參考機器人（Tools/make-reference-robot）有這四個裝置。
 */
@TeleOp(name = "吸球發射範例", group = "Sample")
public class ShooterSample extends LinearOpMode {
    static final double FLYWHEEL_POWER = 0.4;

    @Override
    public void runOpMode() {
        DcMotorEx intake = hardwareMap.get(DcMotorEx.class, "intake");
        DcMotorEx flywheel = hardwareMap.get(DcMotorEx.class, "flywheel");
        DcMotor feeder = hardwareMap.get(DcMotor.class, "feeder");
        Servo compression = hardwareMap.get(Servo.class, "compression");
        flywheel.setMode(DcMotor.RunMode.STOP_AND_RESET_ENCODER);
        flywheel.setMode(DcMotor.RunMode.RUN_WITHOUT_ENCODER);

        waitForStart();
        while (opModeIsActive()) {
            intake.setPower(gamepad1.a ? 1.0 : 0.0);
            flywheel.setPower(gamepad1.y ? FLYWHEEL_POWER : 0.0);
            feeder.setPower(gamepad1.x ? 1.0 : 0.0);
            compression.setPosition(gamepad1.left_trigger);
            telemetry.addData("fwVel", flywheel.getVelocity());
            telemetry.addData("fwPos", flywheel.getCurrentPosition());
            telemetry.addData("servo", compression.getPosition());
            telemetry.update();
        }
    }
}

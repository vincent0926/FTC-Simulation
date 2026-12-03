package org.firstinspires.ftc.teamcode.sample;

import com.qualcomm.robotcore.eventloop.opmode.LinearOpMode;
import com.qualcomm.robotcore.eventloop.opmode.TeleOp;
import com.qualcomm.robotcore.hardware.DcMotor;

@TeleOp(name = "丟例外", group = "Negative")
public class ThrowingOpMode extends LinearOpMode {
    @Override
    public void runOpMode() {
        DcMotor fl = hardwareMap.get(DcMotor.class, "frontLeft");
        waitForStart();
        fl.setPower(0.5);
        sleep(200);
        throw new IllegalStateException("故意丟出的例外");
    }
}

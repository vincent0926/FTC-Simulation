package org.firstinspires.ftc.teamcode.sample;

import com.qualcomm.robotcore.eventloop.opmode.LinearOpMode;
import com.qualcomm.robotcore.eventloop.opmode.TeleOp;

@TeleOp(name = "死迴圈", group = "Negative")
public class BusyLoopOpMode extends LinearOpMode {
    @Override
    public void runOpMode() {
        waitForStart();
        long n = 0;
        while (true) { n++; }   // 故意：不檢查 opModeIsActive()
    }
}

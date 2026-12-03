package org.firstinspires.ftc.teamcode.sample;

import com.qualcomm.robotcore.eventloop.opmode.LinearOpMode;
import com.qualcomm.robotcore.eventloop.opmode.TeleOp;

@TeleOp(name = "編譯錯誤", group = "Negative")
public class BadCompile extends LinearOpMode {
    @Override
    public void runOpMode() {
        int x = "not an int";   // 故意：第 10 行型別錯誤
        waitForStart();
    }
}

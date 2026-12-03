package org.firstinspires.ftc.teamcode.sample;

import com.qualcomm.robotcore.eventloop.opmode.Disabled;
import com.qualcomm.robotcore.eventloop.opmode.LinearOpMode;
import com.qualcomm.robotcore.eventloop.opmode.TeleOp;

@Disabled
@TeleOp(name = "被停用", group = "Sample")
public class DisabledOpMode extends LinearOpMode {
    @Override
    public void runOpMode() { waitForStart(); }
}

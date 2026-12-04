package org.firstinspires.ftc.teamcode.test;
import com.qualcomm.robotcore.eventloop.opmode.*;
import java.util.List;

@TeleOp(name = "Terminate", group = "Test")
public class TerminateOpMode extends LinearOpMode {
    @Override public void runOpMode() {
        waitForStart();
        terminateOpModeNow();
    }
}

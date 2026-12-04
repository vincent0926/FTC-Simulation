package org.firstinspires.ftc.teamcode.test;
import com.qualcomm.robotcore.eventloop.opmode.*;
import java.util.List;

@TeleOp(name = "ShortSleep", group = "Test")
public class ShortSleepOpMode extends LinearOpMode {
    @Override public void runOpMode() throws InterruptedException {
        waitForStart();
        sleep(100);
        Log.add("woke");
    }
}

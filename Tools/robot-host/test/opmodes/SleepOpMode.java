package org.firstinspires.ftc.teamcode.test;
import com.qualcomm.robotcore.eventloop.opmode.*;
import java.util.List;

@TeleOp(name = "Sleep", group = "Test")
public class SleepOpMode extends LinearOpMode {
    @Override public void runOpMode() throws InterruptedException {
        waitForStart();
        Log.add("sleeping");
        sleep(60000);
        Log.add("afterSleep");
    }
}

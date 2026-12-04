package org.firstinspires.ftc.teamcode.test;
import com.qualcomm.robotcore.eventloop.opmode.*;
import java.util.List;

@TeleOp(name = "Iter", group = "Test")
public class IterOpMode extends OpMode {
    int initLoops, loops;
    @Override public void init() { Log.add("init"); }
    @Override public void init_loop() { if (initLoops++ == 0) Log.add("init_loop"); }
    @Override public void start() { Log.add("start"); }
    @Override public void loop() {
        if (loops++ == 0) Log.add("loop");
        telemetry.addData("loops", loops);
        telemetry.update();
    }
    @Override public void stop() { Log.add("stop loops=" + loops); }
}

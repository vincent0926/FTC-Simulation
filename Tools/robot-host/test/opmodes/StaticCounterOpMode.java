package org.firstinspires.ftc.teamcode.test;
import com.qualcomm.robotcore.eventloop.opmode.*;
import java.util.List;

@TeleOp(name = "Static", group = "Test")
public class StaticCounterOpMode extends OpMode {
    static int count;
    @Override public void init() { count++; Log.add("count=" + count); }
    @Override public void loop() {}
}

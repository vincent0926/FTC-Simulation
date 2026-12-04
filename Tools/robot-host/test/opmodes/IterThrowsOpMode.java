package org.firstinspires.ftc.teamcode.test;
import com.qualcomm.robotcore.eventloop.opmode.*;
import java.util.List;

@TeleOp(name = "IterThrows", group = "Test")
public class IterThrowsOpMode extends OpMode {
    @Override public void init() { hardwareMap.get(com.qualcomm.robotcore.hardware.DcMotor.class, "noSuchMotor"); }
    @Override public void loop() {}
    @Override public void stop() { Log.add("stop-after-init-failure"); }
}

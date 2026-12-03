package mixed;

import com.qualcomm.robotcore.eventloop.opmode.TeleOp;
import com.qualcomm.robotcore.eventloop.opmode.LinearOpMode;

@TeleOp(name = "普通")
public class Plain extends LinearOpMode {
    @Override
    public void runOpMode() { waitForStart(); }
}

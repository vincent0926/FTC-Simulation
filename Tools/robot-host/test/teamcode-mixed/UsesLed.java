package mixed;

import com.qualcomm.robotcore.eventloop.opmode.TeleOp;
import com.qualcomm.robotcore.eventloop.opmode.LinearOpMode;

@TeleOp(name = "用到 LED")
public class UsesLed extends LinearOpMode {
    @Override
    public void runOpMode() {
        waitForStart();
        teamlib.LedHelper.blink(hardwareMap);
    }
}

package fixtures;

import com.qualcomm.robotcore.eventloop.opmode.LinearOpMode;
import com.qualcomm.robotcore.hardware.DcMotor;

public class CleanOpMode extends LinearOpMode {
    @Override
    public void runOpMode() {
        DcMotor m = hardwareMap.get(DcMotor.class, "frontLeft");
        waitForStart();
        m.setPower(telemetry == null ? 0 : 1);
    }
}

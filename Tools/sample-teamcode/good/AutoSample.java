package org.firstinspires.ftc.teamcode.sample;

import com.qualcomm.robotcore.eventloop.opmode.Autonomous;
import com.qualcomm.robotcore.eventloop.opmode.LinearOpMode;
import com.qualcomm.robotcore.hardware.DcMotor;

/** 自動階段範例：開 1 秒（模擬時間）後停止。 */
@Autonomous(name = "自動範例", group = "Sample", preselectTeleOp = "FTCLib 麥克納姆")
public class AutoSample extends LinearOpMode {
    @Override
    public void runOpMode() {
        DcMotor fl = hardwareMap.get(DcMotor.class, "frontLeft");
        DcMotor fr = hardwareMap.get(DcMotor.class, "frontRight");
        DcMotor bl = hardwareMap.get(DcMotor.class, "backLeft");
        DcMotor br = hardwareMap.get(DcMotor.class, "backRight");
        waitForStart();
        fl.setPower(0.5); bl.setPower(0.5); fr.setPower(-0.5); br.setPower(-0.5);
        sleep(1000);
        fl.setPower(0); bl.setPower(0); fr.setPower(0); br.setPower(0);
    }
}

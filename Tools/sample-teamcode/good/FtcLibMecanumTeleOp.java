package org.firstinspires.ftc.teamcode.sample;

import com.arcrobotics.ftclib.command.CommandOpMode;
import com.arcrobotics.ftclib.command.RunCommand;
import com.arcrobotics.ftclib.drivebase.MecanumDrive;
import com.arcrobotics.ftclib.gamepad.GamepadEx;
import com.arcrobotics.ftclib.hardware.motors.Motor;
import com.qualcomm.robotcore.eventloop.opmode.TeleOp;

/** 完成標準範例：FTCLib CommandOpMode 麥克納姆 TeleOp，不改一行就要能在模擬器開。 */
@TeleOp(name = "FTCLib 麥克納姆", group = "Sample")
public class FtcLibMecanumTeleOp extends CommandOpMode {
    private MecanumDrive drive;
    private GamepadEx driver;

    @Override
    public void initialize() {
        Motor fl = new Motor(hardwareMap, "frontLeft");
        Motor fr = new Motor(hardwareMap, "frontRight");
        Motor bl = new Motor(hardwareMap, "backLeft");
        Motor br = new Motor(hardwareMap, "backRight");
        // FTCLib 的 MecanumDrive 預設 rightSideInverted = true，會自行把右側功率反號，
        // 所以這裡不要再 setInverted(true)（否則反號兩次，四輪同向、車會原地打轉）。

        drive = new MecanumDrive(fl, fr, bl, br);
        driver = new GamepadEx(gamepad1);

        schedule(new RunCommand(() -> {
            drive.driveRobotCentric(driver.getLeftX(), driver.getLeftY(), driver.getRightX());
            telemetry.addData("leftY", driver.getLeftY());
            telemetry.update();
        }));
    }
}

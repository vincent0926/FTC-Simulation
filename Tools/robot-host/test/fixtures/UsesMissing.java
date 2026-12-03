package fixtures;

import com.qualcomm.robotcore.eventloop.opmode.LinearOpMode;
import com.qualcomm.robotcore.hardware.LED;

/** 可達並引用假 SDK 沒有的 LED（類別缺少）。 */
public class UsesMissing extends LinearOpMode {
    @Override
    public void runOpMode() {
        Object o = hardwareMap.get(LED.class, "led");
    }
}

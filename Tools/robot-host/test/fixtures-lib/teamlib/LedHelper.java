package teamlib;

import com.qualcomm.robotcore.hardware.HardwareMap;
import com.qualcomm.robotcore.hardware.LED;

/** 預先編好的團隊函式庫：內部用到假 SDK 沒有的 LED，但簽名不外露（TeamCode 編譯得過）。 */
public class LedHelper {
    public static void blink(HardwareMap hw) {
        LED led = hw.get(LED.class, "led");
        led.enable(true);
    }
}

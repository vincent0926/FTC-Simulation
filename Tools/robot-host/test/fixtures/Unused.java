package fixtures;

import com.qualcomm.robotcore.hardware.LED;

/** 沒有任何 OpMode 走得到它，即使引用缺少的 LED 也不該被報告。 */
public class Unused {
    public Object x() { return LED.class; }
}

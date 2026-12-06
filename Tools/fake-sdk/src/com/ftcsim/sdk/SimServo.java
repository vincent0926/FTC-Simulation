package com.ftcsim.sdk;

import com.qualcomm.robotcore.hardware.Servo;

/** 額外裝置的伺服（如 compression）。位置 [0,1]；送給 Unity 的是套用 Direction 與 scaleRange 之後的位置，-1 = 從未指令。 */
final class SimServo {
    final Servo device;
    volatile double position = Double.NaN;
    volatile Servo.Direction direction = Servo.Direction.FORWARD;
    volatile double scaleMin = 0, scaleMax = 1;

    SimServo() { device = Stub.proxy(Servo.class, this::handle); }

    private Object handle(Object proxy, java.lang.reflect.Method m, Object[] a) {
        switch (m.getName()) {
            case "setPosition": position = Math.max(0.0, Math.min(1.0, (Double) a[0])); return null;
            case "getPosition": return Double.isNaN(position) ? 0.0 : position;
            case "setDirection": direction = (Servo.Direction) a[0]; return null;
            case "getDirection": return direction;
            case "scaleRange": scaleMin = Math.max(0, Math.min(1, (Double) a[0])); scaleMax = Math.max(0, Math.min(1, (Double) a[1])); return null;
            case "getDeviceName": return "Sim Servo";
            default: return Stub.NOT_HANDLED;
        }
    }

    float outPosition() {
        double p = position;
        if (Double.isNaN(p)) return -1f;
        if (direction == Servo.Direction.REVERSE) p = 1.0 - p;
        return (float) (scaleMin + p * (scaleMax - scaleMin));
    }
}

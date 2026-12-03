package com.qualcomm.robotcore.hardware;

/**
 * 假 SDK 的 Gamepad：欄位名稱、型別（volatile float/boolean）與真 SDK 12.0.0 相同。
 * 符號慣例同真 SDK：搖桿往上推 left_stick_y = -1。
 * 不含 Robocol 序列化、LED/震動佇列（rumble/LED 方法為 no-op）。
 */
public class Gamepad {
    public enum Type { UNKNOWN, LOGITECH_F310, XBOX_360, SONY_PS4, SONY_PS4_SUPPORTED_BY_KERNEL }

    public static final int ID_UNASSOCIATED = -1;
    public static final int ID_SYNTHETIC = -2;
    public static final float DEFAULT_TRIGGER_THRESHOLD = 0.75f;
    public static final int LED_DURATION_CONTINUOUS = -1;
    public static final int RUMBLE_DURATION_CONTINUOUS = -1;

    public volatile Type type = Type.XBOX_360;
    public volatile float left_stick_x, left_stick_y, right_stick_x, right_stick_y;
    public volatile boolean dpad_up, dpad_down, dpad_left, dpad_right;
    public volatile boolean a, b, x, y;
    public volatile boolean guide, start, back;
    public volatile boolean left_bumper, right_bumper;
    public volatile boolean left_stick_button, right_stick_button;
    public volatile float left_trigger, right_trigger;
    public volatile boolean left_trigger_pressed, right_trigger_pressed;
    public volatile boolean circle, cross, triangle, square, share, options, touchpad;
    public volatile boolean touchpad_finger_1, touchpad_finger_2;
    public volatile float touchpad_finger_1_x, touchpad_finger_1_y, touchpad_finger_2_x, touchpad_finger_2_y;
    public volatile boolean ps;
    public volatile int id = ID_UNASSOCIATED;
    public volatile long timestamp;

    private float triggerThreshold = DEFAULT_TRIGGER_THRESHOLD;
    // 邊緣偵測：每個按鈕上次被查詢時的值
    private final java.util.Map<String, Boolean> lastSeen = new java.util.HashMap<>();

    public Gamepad() {}

    public void setTriggerThreshold(float threshold) { triggerThreshold = Math.max(0f, Math.min(1f, threshold)); }
    public float getTriggerThreshold() { return triggerThreshold; }
    public void setGamepadId(int id) { this.id = id; }
    public int getGamepadId() { return id; }
    public void setTimestamp(long ts) { timestamp = ts; }
    public void refreshTimestamp() { timestamp = com.ftcsim.host.SimClock.nanoTime() / 1000000L; }
    public Type type() { return type; }

    /** 橋接層每個 tick 呼叫：更新由數值衍生的欄位。 */
    public void updateDerived() {
        left_trigger_pressed = left_trigger > triggerThreshold;
        right_trigger_pressed = right_trigger > triggerThreshold;
        cross = a; circle = b; square = x; triangle = y;
        share = back; options = start; ps = guide;
    }

    public void copy(Gamepad o) {
        type = o.type;
        left_stick_x = o.left_stick_x; left_stick_y = o.left_stick_y; right_stick_x = o.right_stick_x; right_stick_y = o.right_stick_y;
        dpad_up = o.dpad_up; dpad_down = o.dpad_down; dpad_left = o.dpad_left; dpad_right = o.dpad_right;
        a = o.a; b = o.b; x = o.x; y = o.y; guide = o.guide; start = o.start; back = o.back;
        left_bumper = o.left_bumper; right_bumper = o.right_bumper;
        left_stick_button = o.left_stick_button; right_stick_button = o.right_stick_button;
        left_trigger = o.left_trigger; right_trigger = o.right_trigger;
        id = o.id; timestamp = o.timestamp;
        updateDerived();
    }

    public void reset() { copy(new Gamepad()); }

    public boolean atRest() {
        return left_stick_x == 0 && left_stick_y == 0 && right_stick_x == 0 && right_stick_y == 0
            && left_trigger == 0 && right_trigger == 0;
    }

    // --- 回饋（模擬器不處理）---
    public void setLedColor(double r, double g, double b, int durationMs) {}
    public void rumble(int durationMs) {}
    public void rumble(double leftStrength, double rightStrength, int durationMs) {}
    public void stopRumble() {}
    public void rumbleBlips(int count) {}
    public boolean isRumbling() { return false; }

    // --- 邊緣偵測 ---
    public void resetEdgeDetection() { lastSeen.clear(); }

    private boolean pressed(String k, boolean now) { boolean was = lastSeen.getOrDefault(k, false); lastSeen.put(k, now); return now && !was; }
    private boolean released(String k, boolean now) { boolean was = lastSeen.getOrDefault(k, false); lastSeen.put(k, now); return !now && was; }

    public boolean dpadUpWasPressed() { return pressed("dpad_up", dpad_up); }
    public boolean dpadUpWasReleased() { return released("dpad_up", dpad_up); }
    public boolean dpadDownWasPressed() { return pressed("dpad_down", dpad_down); }
    public boolean dpadDownWasReleased() { return released("dpad_down", dpad_down); }
    public boolean dpadLeftWasPressed() { return pressed("dpad_left", dpad_left); }
    public boolean dpadLeftWasReleased() { return released("dpad_left", dpad_left); }
    public boolean dpadRightWasPressed() { return pressed("dpad_right", dpad_right); }
    public boolean dpadRightWasReleased() { return released("dpad_right", dpad_right); }
    public boolean aWasPressed() { return pressed("a", a); }
    public boolean aWasReleased() { return released("a", a); }
    public boolean bWasPressed() { return pressed("b", b); }
    public boolean bWasReleased() { return released("b", b); }
    public boolean xWasPressed() { return pressed("x", x); }
    public boolean xWasReleased() { return released("x", x); }
    public boolean yWasPressed() { return pressed("y", y); }
    public boolean yWasReleased() { return released("y", y); }
    public boolean guideWasPressed() { return pressed("guide", guide); }
    public boolean guideWasReleased() { return released("guide", guide); }
    public boolean startWasPressed() { return pressed("start", start); }
    public boolean startWasReleased() { return released("start", start); }
    public boolean backWasPressed() { return pressed("back", back); }
    public boolean backWasReleased() { return released("back", back); }
    public boolean leftBumperWasPressed() { return pressed("lb", left_bumper); }
    public boolean leftBumperWasReleased() { return released("lb", left_bumper); }
    public boolean rightBumperWasPressed() { return pressed("rb", right_bumper); }
    public boolean rightBumperWasReleased() { return released("rb", right_bumper); }
    public boolean leftStickButtonWasPressed() { return pressed("lsb", left_stick_button); }
    public boolean leftStickButtonWasReleased() { return released("lsb", left_stick_button); }
    public boolean rightStickButtonWasPressed() { return pressed("rsb", right_stick_button); }
    public boolean rightStickButtonWasReleased() { return released("rsb", right_stick_button); }
    public boolean circleWasPressed() { return pressed("circle", circle); }
    public boolean circleWasReleased() { return released("circle", circle); }
    public boolean crossWasPressed() { return pressed("cross", cross); }
    public boolean crossWasReleased() { return released("cross", cross); }
    public boolean triangleWasPressed() { return pressed("triangle", triangle); }
    public boolean triangleWasReleased() { return released("triangle", triangle); }
    public boolean squareWasPressed() { return pressed("square", square); }
    public boolean squareWasReleased() { return released("square", square); }
    public boolean shareWasPressed() { return pressed("share", share); }
    public boolean shareWasReleased() { return released("share", share); }
    public boolean optionsWasPressed() { return pressed("options", options); }
    public boolean optionsWasReleased() { return released("options", options); }
    public boolean touchpadWasPressed() { return pressed("touchpad", touchpad); }
    public boolean touchpadWasReleased() { return released("touchpad", touchpad); }
    public boolean psWasPressed() { return pressed("ps", ps); }
    public boolean psWasReleased() { return released("ps", ps); }
    public boolean leftTriggerWasPressed() { return pressed("lt", left_trigger_pressed); }
    public boolean leftTriggerWasReleased() { return released("lt", left_trigger_pressed); }
    public boolean rightTriggerWasPressed() { return pressed("rt", right_trigger_pressed); }
    public boolean rightTriggerWasReleased() { return released("rt", right_trigger_pressed); }

    @Override
    public String toString() {
        return String.format("id=%d lx=%.2f ly=%.2f rx=%.2f ry=%.2f lt=%.2f rt=%.2f", id,
            left_stick_x, left_stick_y, right_stick_x, right_stick_y, left_trigger, right_trigger);
    }
}

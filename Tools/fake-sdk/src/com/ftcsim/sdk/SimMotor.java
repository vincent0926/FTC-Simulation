package com.ftcsim.sdk;

import com.qualcomm.robotcore.hardware.DcMotor;
import com.qualcomm.robotcore.hardware.DcMotorEx;
import com.qualcomm.robotcore.hardware.DcMotorSimple;
import com.qualcomm.robotcore.hardware.configuration.typecontainers.MotorConfigurationType;
import org.firstinspires.ftc.robotcore.external.navigation.AngleUnit;

/** 內建車的一顆馬達：TeamCode 看到的是 DcMotorEx，狀態存在這裡，每個 tick 由 SimSession 快照成 MOTORS。 */
final class SimMotor {
    final int index;
    final DcMotorEx device;
    final MotorConfigurationType type = new MotorConfigurationType();

    volatile double power = 0;
    volatile DcMotorSimple.Direction direction = DcMotorSimple.Direction.FORWARD;
    volatile DcMotor.RunMode mode = DcMotor.RunMode.RUN_WITHOUT_ENCODER;
    volatile DcMotor.ZeroPowerBehavior zeroPower = DcMotor.ZeroPowerBehavior.BRAKE;
    volatile int targetPosition = 0;
    volatile boolean resetPending = false;
    // 來自最近一個 TICK（已套用 mountSign、尚未套用 Direction）。語意與測試在 Task 7。
    volatile double encoderTicks = 0, encoderVel = 0;
    // STOP_AND_RESET_ENCODER 在 Java 端用偏移實作：Unity 的底盤編碼器維持累計（輪子外觀才不會跳動），
    // 所以 MOTORS 的 resetEncoder 旗標對 Unity 只是資訊，Unity 不會把底盤編碼器歸零（protocol.md §4）。
    private double encoderOffset = 0;

    SimMotor(int index, double ticksPerRev, double maxRpm) {
        this.index = index;
        type.setTicksPerRev(ticksPerRev);
        type.setMaxRPM(maxRpm);
        device = Stub.proxy(DcMotorEx.class, this::handle);
    }

    private double sign() { return direction == DcMotorSimple.Direction.REVERSE ? -1 : 1; }

    private void setPower(double p) { power = Math.max(-1.0, Math.min(1.0, p)); }

    private double maxTicksPerSec() { return type.getAchieveableMaxTicksPerSecond(); }

    private Object handle(Object proxy, java.lang.reflect.Method m, Object[] a) {
        switch (m.getName()) {
            case "setPower": setPower((Double) a[0]); return null;
            case "getPower": return power;
            case "setDirection": direction = (DcMotorSimple.Direction) a[0]; return null;
            case "getDirection": return direction;
            case "setMode": {
                DcMotor.RunMode rm = (DcMotor.RunMode) a[0];
                mode = rm;
                if (rm == DcMotor.RunMode.STOP_AND_RESET_ENCODER) { resetPending = true; encoderOffset = encoderTicks; }
                return null;
            }
            case "getMode": return mode;
            case "setZeroPowerBehavior": zeroPower = (DcMotor.ZeroPowerBehavior) a[0]; return null;
            case "getZeroPowerBehavior": return zeroPower;
            case "setPowerFloat": zeroPower = DcMotor.ZeroPowerBehavior.FLOAT; power = 0; return null;
            case "getPowerFloat": return zeroPower == DcMotor.ZeroPowerBehavior.FLOAT && power == 0;
            case "setTargetPosition": targetPosition = (Integer) a[0]; return null;
            case "getTargetPosition": return targetPosition;
            case "getCurrentPosition": {
                if (mode == DcMotor.RunMode.STOP_AND_RESET_ENCODER) { encoderOffset = encoderTicks; return 0; }   // 與真硬體一樣：重置模式下讀數維持 0
                return (int) Math.round((encoderTicks - encoderOffset) * sign());
            }
            case "getMotorType": return type;
            case "setMotorType": {
                MotorConfigurationType t = (MotorConfigurationType) a[0];
                type.setTicksPerRev(t.getTicksPerRev()); type.setMaxRPM(t.getMaxRPM());
                type.setAchieveableMaxRPMFraction(t.getAchieveableMaxRPMFraction());
                return null;
            }
            case "getPortNumber": return index;
            case "isMotorEnabled": return true;
            case "setVelocity": {
                double v = (Double) a[0];
                if (a.length == 2) {                       // 角速度 → ticks/s
                    AngleUnit u = (AngleUnit) a[1];
                    double rad = u == AngleUnit.DEGREES ? Math.toRadians(v) : v;
                    v = rad / (2 * Math.PI) * type.getTicksPerRev();
                }
                double max = maxTicksPerSec();
                setPower(max > 0 ? v / max : 0);          // Phase 2：以功率近似速度閉迴路（protocol.md §4）
                return null;
            }
            case "getVelocity": {
                double v = encoderVel * sign();
                if (a.length == 1) {
                    double rad = v / type.getTicksPerRev() * 2 * Math.PI;
                    return ((AngleUnit) a[0]) == AngleUnit.DEGREES ? Math.toDegrees(rad) : rad;
                }
                return v;
            }
            case "getDeviceName": return "Sim DC Motor " + index;
            default: return Stub.NOT_HANDLED;
        }
    }

    /** 送給 Unity 的功率：Direction 已套用。 */
    float outPower() { return (float) (power * sign()); }

    int outRunMode() {
        return switch (mode.name()) {
            case "RUN_USING_ENCODER", "RUN_USING_ENCODERS" -> 1;
            case "RUN_TO_POSITION" -> 2;
            case "STOP_AND_RESET_ENCODER", "RESET_ENCODERS" -> 3;
            default -> 0;
        };
    }

    int outZeroPower() { return zeroPower == DcMotor.ZeroPowerBehavior.FLOAT ? 1 : 0; }
}

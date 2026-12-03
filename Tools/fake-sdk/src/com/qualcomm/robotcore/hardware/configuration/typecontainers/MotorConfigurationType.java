package com.qualcomm.robotcore.hardware.configuration.typecontainers;

/** 馬達型號資料（tick/rev、最高轉速）。公開 API 取自真 SDK 12.0.0 的 MotorConfigurationType。 */
public final class MotorConfigurationType implements Cloneable {
    private double ticksPerRev = 0;
    private double gearing = 0;
    private double maxRPM = 0;
    private double achieveableMaxRPMFraction = 1.0;

    public MotorConfigurationType() {}

    public double getTicksPerRev() { return ticksPerRev; }
    public void setTicksPerRev(double v) { ticksPerRev = v; }
    public double getMaxRPM() { return maxRPM; }
    public void setMaxRPM(double v) { maxRPM = v; }
    public double getAchieveableMaxRPMFraction() { return achieveableMaxRPMFraction; }
    public void setAchieveableMaxRPMFraction(double v) { achieveableMaxRPMFraction = v; }
    public double getAchieveableMaxTicksPerSecond() { return ticksPerRev * maxRPM * achieveableMaxRPMFraction / 60.0; }
    public int getAchieveableMaxTicksPerSecondRounded() { return (int) Math.round(getAchieveableMaxTicksPerSecond()); }

    @Override
    public MotorConfigurationType clone() {
        try { return (MotorConfigurationType) super.clone(); }
        catch (CloneNotSupportedException e) { throw new RuntimeException(e); }
    }
}

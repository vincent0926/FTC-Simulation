package com.qualcomm.robotcore.util;

import com.ftcsim.host.SimClock;

import java.util.Locale;
import java.util.concurrent.TimeUnit;

/** 與真 SDK 的 ElapsedTime 相同的 API；時間來源改為模擬時鐘。 */
public class ElapsedTime {
    public static final long SECOND_IN_NANO = 1000000000L;
    public static final long MILLIS_IN_NANO = 1000000L;

    public enum Resolution { SECONDS, MILLISECONDS }

    protected long nsStartTime;
    protected double resolution;

    public ElapsedTime() { reset(); resolution = SECOND_IN_NANO; }

    public ElapsedTime(long startTime) { nsStartTime = startTime; resolution = SECOND_IN_NANO; }

    public ElapsedTime(Resolution resolution) {
        reset();
        this.resolution = resolution == Resolution.SECONDS ? SECOND_IN_NANO : MILLIS_IN_NANO;
    }

    public long now(TimeUnit unit) { return unit.convert(nsNow(), TimeUnit.NANOSECONDS); }

    private long nsNow() { return SimClock.nanoTime(); }

    public void reset() { nsStartTime = nsNow(); }

    public double startTime() { return nsStartTime / resolution; }

    public long startTimeNanoseconds() { return nsStartTime; }

    public double time() { return (nsNow() - nsStartTime) / resolution; }

    public long time(TimeUnit unit) { return unit.convert(nanoseconds(), TimeUnit.NANOSECONDS); }

    public double seconds() { return nanoseconds() / (double) SECOND_IN_NANO; }

    public double milliseconds() { return seconds() * 1000.0; }

    public long nanoseconds() { return nsNow() - nsStartTime; }

    public Resolution getResolution() {
        return resolution == SECOND_IN_NANO ? Resolution.SECONDS : Resolution.MILLISECONDS;
    }

    public void log(String label) { System.err.println(String.format(Locale.getDefault(), "TIMER: %20s - %1.3f %s", label, time(), getResolution().toString())); }

    @Override
    public String toString() { return String.format(Locale.getDefault(), "%1.4f %s", time(), getResolution().toString()); }
}

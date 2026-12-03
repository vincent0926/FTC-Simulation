package com.qualcomm.robotcore.hardware;

public class PIDCoefficients {
    public double p, i, d;
    public PIDCoefficients() { this(0, 0, 0); }
    public PIDCoefficients(double p, double i, double d) { this.p = p; this.i = i; this.d = d; }
    public String toString() { return String.format("pid(%.3f, %.3f, %.3f)", p, i, d); }
}

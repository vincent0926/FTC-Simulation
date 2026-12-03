package com.qualcomm.robotcore.hardware;

public class PIDFCoefficients {
    public double p, i, d, f;
    public MotorControlAlgorithm algorithm = MotorControlAlgorithm.PIDF;
    public PIDFCoefficients() { this(0, 0, 0, 0, MotorControlAlgorithm.PIDF); }
    public PIDFCoefficients(double p, double i, double d, double f, MotorControlAlgorithm algorithm) { this.p = p; this.i = i; this.d = d; this.f = f; this.algorithm = algorithm; }
    public PIDFCoefficients(double p, double i, double d, double f) { this(p, i, d, f, MotorControlAlgorithm.PIDF); }
    public PIDFCoefficients(PIDFCoefficients o) { this(o.p, o.i, o.d, o.f, o.algorithm); }
    public PIDFCoefficients(PIDCoefficients o) { this(o.p, o.i, o.d, 0, MotorControlAlgorithm.PIDF); }
    public String toString() { return String.format("pidf(%.3f, %.3f, %.3f, %.3f)", p, i, d, f); }
}

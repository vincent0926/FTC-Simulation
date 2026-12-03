package org.firstinspires.ftc.robotcore.external.navigation;

/** 最小版 Orientation：只含 public 欄位、建構子與 toAngleUnit（FTCLib 與常見範例只讀三個角度）。 */
public class Orientation {
    public AxesReference axesReference;
    public AxesOrder axesOrder;
    public AngleUnit angleUnit;
    public float firstAngle;
    public float secondAngle;
    public float thirdAngle;
    public long acquisitionTime;

    public Orientation() { this(AxesReference.EXTRINSIC, AxesOrder.XYZ, AngleUnit.RADIANS, 0, 0, 0, 0); }

    public Orientation(AxesReference axesReference, AxesOrder axesOrder, AngleUnit angleUnit,
                       float firstAngle, float secondAngle, float thirdAngle, long acquisitionTime) {
        this.axesReference = axesReference;
        this.axesOrder = axesOrder;
        this.angleUnit = angleUnit;
        this.firstAngle = firstAngle;
        this.secondAngle = secondAngle;
        this.thirdAngle = thirdAngle;
        this.acquisitionTime = acquisitionTime;
    }

    public Orientation toAngleUnit(AngleUnit unit) {
        if (unit == angleUnit) return this;
        return new Orientation(axesReference, axesOrder, unit,
            (float) unit.fromUnit(angleUnit, firstAngle), (float) unit.fromUnit(angleUnit, secondAngle), (float) unit.fromUnit(angleUnit, thirdAngle), acquisitionTime);
    }
}

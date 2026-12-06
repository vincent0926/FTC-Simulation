using System;
using System.Collections.Generic;

namespace FtcSim
{
    /// <summary>Datasheet constants of one motor (output shaft of its built-in gearbox).</summary>
    public class MotorSpec
    {
        public string Id;
        public float FreeSpeedRpm;
        public float StallTorqueNm;
        public float StallCurrentA;
        public float FreeCurrentA;
        public double TicksPerRev;
    }

    public static class MotorCatalog
    {
        static readonly Dictionary<string, MotorSpec> Specs = new Dictionary<string, MotorSpec>
        {
            ["gobilda-5203-312"] = Make("gobilda-5203-312", 312f, 2.38f, 9.2f, 0.25f, 537.7),
            ["gobilda-5203-435"] = Make("gobilda-5203-435", 435f, 1.85f, 9.2f, 0.25f, 384.5),
            ["gobilda-5203-1150"] = Make("gobilda-5203-1150", 1150f, 0.71f, 9.2f, 0.25f, 145.1),
            ["gobilda-5203-6000"] = Make("gobilda-5203-6000", 6000f, 0.147f, 9.2f, 0.25f, 28),
            ["rev-core-hex"] = Make("rev-core-hex", 125f, 3.2f, 4.4f, 0.25f, 288),
            ["rev-hd-hex-40"] = Make("rev-hd-hex-40", 150f, 4.2f, 8.5f, 0.25f, 1120),
        };

        static MotorSpec Make(string id, float rpm, float stallNm, float stallA, float freeA, double ticks) =>
            new MotorSpec { Id = id, FreeSpeedRpm = rpm, StallTorqueNm = stallNm, StallCurrentA = stallA, FreeCurrentA = freeA, TicksPerRev = ticks };

        public static IEnumerable<string> Ids => Specs.Keys;

        public static MotorSpec Get(string id)
        {
            if (id != null && Specs.TryGetValue(id, out var spec)) return spec;
            throw new ArgumentException($"Unknown motor id '{id}'", nameof(id));
        }
    }
}

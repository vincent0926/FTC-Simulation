using System;

namespace FtcSim
{
    /// <summary>
    /// HIVE TIP detection (manual 10.5.1). Angle -stop = Cell 0 up, +stop = Cell 1 up.
    /// A TIP counts when the hive leaves a stable stop and reaches the opposite stop
    /// (within contact tolerance), which necessarily crosses 0 degrees.
    /// </summary>
    public class HiveTipDetector
    {
        readonly float stopAngleDeg;
        readonly float toleranceDeg;
        bool hasStableSide;

        public int TipCount { get; private set; }
        public int UpCell { get; private set; }
        public event Action<int> Tipped;

        public HiveTipDetector(float stopAngleDeg, float contactToleranceDeg = 1f)
        {
            this.stopAngleDeg = stopAngleDeg;
            toleranceDeg = contactToleranceDeg;
        }

        public void Update(float angleDeg)
        {
            bool atCell0 = Math.Abs(angleDeg + stopAngleDeg) <= toleranceDeg;
            bool atCell1 = Math.Abs(angleDeg - stopAngleDeg) <= toleranceDeg;

            if (!hasStableSide)
            {
                if (atCell0 || atCell1)
                {
                    hasStableSide = true;
                    UpCell = atCell1 ? 1 : 0;
                }
                return;
            }

            int opposite = 1 - UpCell;
            bool atOpposite = opposite == 1 ? atCell1 : atCell0;
            if (!atOpposite) return;

            UpCell = opposite;
            TipCount++;
            Tipped?.Invoke(TipCount);
        }
    }
}

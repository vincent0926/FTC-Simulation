namespace FtcSim
{
    public enum GamePieceKind { Pollen, NectarRed, NectarBlue }
    public enum Alliance { Red, Blue }

    // BIOBUZZ Competition Manual TU11 場地常數,全部為公尺
    public static class FieldSpec
    {
        public static float In(float inches) => inches * 0.0254f;

        public static readonly float FieldSize = In(144);
        public static readonly float TileSize = In(24);
        public static readonly float TileThickness = In(0.59f);
        public static readonly float HiveFrameWidth = In(49.46f);
        public static readonly float HiveFrameDepth = In(38.95f);
        public static readonly float HivePivotHeight = In(43.95f);
        public static readonly float CellSpacing = In(18.8f);
        public static readonly float CellOpeningW = In(20);
        public static readonly float CellOpeningH = In(14);
        public static readonly float CellDepth = In(12);
        public static readonly float FlowerTopDiameter = In(4);
        public static readonly float FlowerTopHeight = In(21.5f);
        public static readonly float FlowerRetrievalHeight = In(3.55f);
        public static readonly float FlowerRetrievalDepth = In(3.57f);
        public static readonly float FlowerLowerRingHole = In(2.79f);
        public static readonly float LoadingZoneW = In(23);
        public static readonly float LoadingZoneD = In(11);
        public static readonly float GardenL = In(23);
        public static readonly float GardenW = In(2);
        public static readonly float AllianceAreaW = In(97);
        public static readonly float AllianceAreaD = In(54);
        public static readonly float AprilTagSize = In(3.25f);
    }
}

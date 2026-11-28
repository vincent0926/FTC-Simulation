using UnityEngine;

namespace FtcSim
{
    // 從官方 BIOBUZZ 場地 CAD(am-5850)量出的位置與尺寸,本專案場地座標、公尺。
    // 量測方法與手冊對照見 docs/field-measurements.md;這些是量測值不是估計值(估計值放 physics.json)。
    // CAD 為右手座標、Y 向上,換算:場地 (x, y, z) = (x_cad, y_cad, -z_cad)
    public static class FieldCad
    {
        // 場邊牆:內面(= 地墊邊緣、FTC Rail 內側)與高度
        public const float WallInner = 1.7929f;
        public const float WallHeight = 0.2958f;
        public const float WallThickness = 0.027f;   // Rail 1.7929..1.8199
        public const float TileThickness = 0.015f;

        // HIVE 支架(am-5854 Frame)
        public const float FootBarInnerX = 0.5778f, FootBarOuterX = 0.6281f, FootBarHalfZ = 0.4946f, FootBarHeight = 0.0546f;
        public static readonly Vector3 LegLow = new Vector3(0.6034f, 0.0179f, 0.4695f);    // 4 支腳,各象限取正負號
        public static readonly Vector3 LegHigh = new Vector3(0.3170f, 1.0382f, 0.0153f);
        public const float LegSection = 0.0254f;                                           // 1 in 方管
        public const float TopBarHalfX = 0.3050f, TopBarYMin = 1.0401f, TopBarYMax = 1.0655f, TopBarHalfZ = 0.0127f;
        public const float TopCornerInnerX = 0.2669f, TopCornerOuterX = 0.3494f, TopCornerYMin = 1.0030f, TopCornerYMax = 1.1255f, TopCornerHalfZ = 0.0388f;
        public const float PanelInnerX = 0.3330f, PanelOuterX = 0.3832f, PanelYMin = 0.8654f, PanelYMax = 1.0165f, PanelHalfZ = 0.1088f;

        // HIVE 樞軸:紅方 -X、藍方 +X;軸沿 X;開場傾角 30°(紅方觀眾側 CELL 朝上 = 高端在 -Z,藍方相反)
        public const float HivePivotX = 0.3238f;
        public const float HivePivotY = 1.1163f;
        public const float HiveStopAngleDeg = 30.0f;

        // HIVE 本體(am-5853,會翻的部分),HIVE 本地座標:原點 = 樞軸、+X = 鉸鏈軸、+Z = 長軸(兩個 CELL 在 ±Z 兩端)、
        // +Y = 水平擺放時朝上。量法:紅方 HIVE 頂點轉到本地座標(先把開場 30° 轉回水平)取外框。
        // CELL = 長方形通道,開口在長軸兩端(|z| = HiveOpeningZ),後壁(Back Skin)在 |z| = HiveBackSkinZ,深 0.305 = 12 in;
        // 地板(Bottom Skin)在 y = HiveFloorY、頂板(Top Skin)在 y = HiveRoofY,高 0.361 ≈ 14 in;內寬 0.513 ≈ 20 in。
        public const float HiveCellInnerHalfX = 0.2565f;   // Bottom Skin x -0.580..-0.067(相對樞軸 ±0.2565)
        public const float HiveOuterHalfX = 0.2665f;       // Goal Rib x -0.590..-0.057
        public const float HiveBackSkinZ = 0.240f;         // Back Skin |z| 0.240
        public const float HiveOpeningZ = 0.545f;          // Rib / Bottom Skin 端點 |z| 0.545
        public const float HiveFloorY = -0.038f;           // Bottom Skin 底面(AprilTag 貼在這裡朝下)
        public const float HiveRoofY = 0.323f;             // Top Skin 上緣

        // FLOWER(am-5855):管軸位置與各層高度/孔徑
        public static readonly Vector3[] FlowerAxis =
        {
            new Vector3(-0.5942f, 0f, 1.7283f),   // CAD Flower <1>:遠端牆(+Z)
            new Vector3(0.5942f, 0f, -1.7283f),   // CAD Flower <2>:觀眾側牆(-Z)
            new Vector3(-1.7283f, 0f, -0.5942f),  // CAD Flower <3>:紅方牆(-X)
            new Vector3(1.7283f, 0f, 0.5942f),    // CAD Flower <4>:藍方牆(+X)
        };
        public static readonly Vector3[] FlowerOutward = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
        public const float FlowerRingOuterR = 0.079f;
        public const float LayerXYMin = -0.005f, LayerXYMax = 0.009f, LayerXHoleR = 0.0385f;    // 底環
        public const float LayerBYMin = 0.099f, LayerBYMax = 0.133f;                            // 中環
        public const float LayerBHoleTangentR = 0.049f, LayerBHoleRadialR = 0.0429f;           // 中環孔(橢圓:沿牆方向較長)
        public const float PipeYMin = 0.133f, PipeYMax = 0.514f, PipeInnerR = 0.0486f, PipeOuterR = 0.0573f;
        public const float LayerCYMin = 0.514f, LayerCYMax = 0.544f, LayerCHoleR = 0.0506f;    // 上環(上開口)
        public const float PeanutYMin = 0.009f, PeanutYMax = 0.099f, PeanutInnerR = 0.043f, PeanutOuterR = 0.0705f; // 底部靠牆側擋塊
        public const float BackstopYMin = 0.569f, BackstopYMax = 0.575f, BackstopInnerR = 0.050f, BackstopOuterR = 0.0712f; // 上方靠牆側月牙擋板
        public const float BackstopPostR = 0.0648f, BackstopPostSize = 0.0095f;                 // 擋板兩根支柱(沿牆方向兩側)
        // 計分範圍:中環上緣到上環上緣
        public const float FlowerScoreYMin = LayerBYMax, FlowerScoreYMax = LayerCYMax, FlowerScoreR = LayerCHoleR;

        // 膠帶區(外緣,紅方;藍方為點對稱 (x,z)→(-x,-z))
        public const float LoadingZoneTapeX = 1.501f;              // 紅方 x ∈ [-WallInner, -1.501]
        public const float LoadingZoneZMin = 0.607f, LoadingZoneZMax = 1.184f;  // 紅方 z ∈ [0.607, 1.184]
        public const float LoadingZoneTapeStartX = 1.781f;         // 膠帶從離牆 1.2 cm 開始
        public const float GardenTapeEndX = 1.204f;                // 紅方 x ∈ [-WallInner, -1.204]
        public const float GardenTapeInnerZ = 1.730f, GardenTapeOuterZ = 1.781f;  // 紅方 z ∈ [-WallInner, -1.730](觀眾側牆角)
        public const float AllianceAreaInnerX = 1.820f, AllianceAreaOuterX = 3.192f, AllianceAreaHalfZ = 1.230f; // 場外,紅方 -X
        public const float TapeWidth = 0.0254f;
    }
}

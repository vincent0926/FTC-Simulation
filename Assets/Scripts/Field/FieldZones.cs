using UnityEngine;

namespace FtcSim
{
    // 場地區域判定(場地座標、公尺),邊界來自 FieldCad(官方 CAD 膠帶外緣,見 docs/field-measurements.md)。
    // LOADING ZONE / GARDEN 只看地面投影 (x, z):三邊是膠帶外緣、第四邊(或兩邊)是場邊牆內面。
    public static class FieldZones
    {
        const float FloorSlack = 0.02f;   // 低於地墊上表面這麼多就算掉出場地

        static float S(Alliance a) => a == Alliance.Red ? 1f : -1f;   // 紅方座標;藍方點對稱 (x,z)→(-x,-z)

        // 紅方:x ∈ [-牆內面, -1.501],z ∈ [0.607, 1.184](CAD 紅方 LOADING ZONE 在 A5 地墊)
        public static bool InLoadingZone(Alliance a, Vector3 p)
        {
            float s = S(a), x = p.x * s, z = p.z * s;
            return x >= -FieldCad.WallInner && x <= -FieldCad.LoadingZoneTapeX && z >= FieldCad.LoadingZoneZMin && z <= FieldCad.LoadingZoneZMax;
        }

        // 紅方:x ∈ [-牆內面, -1.204],z ∈ [-牆內面, -1.730](紅方牆與觀眾側牆的牆角,CAD 在 A1 地墊)
        public static bool InGarden(Alliance a, Vector3 p)
        {
            float s = S(a), x = p.x * s, z = p.z * s;
            return x >= -FieldCad.WallInner && x <= -FieldCad.GardenTapeEndX && z >= -FieldCad.WallInner && z <= -FieldCad.GardenTapeInnerZ;
        }

        // FLOWER 計分範圍:管軸周圍半徑 ≤ 上開口半徑、高度在中環上緣與上環上緣之間
        public static bool InFlowerScoringVolume(int flower, Vector3 p)
        {
            if (flower < 0 || flower >= FieldCad.FlowerAxis.Length) return false;
            var c = FieldCad.FlowerAxis[flower];
            float dx = p.x - c.x, dz = p.z - c.z;
            return dx * dx + dz * dz <= FieldCad.FlowerScoreR * FieldCad.FlowerScoreR && p.y >= FieldCad.FlowerScoreYMin && p.y <= FieldCad.FlowerScoreYMax;
        }

        // 在四面牆內面以內、且沒有掉到地墊下面(高度不設上限:飛過頭再落回場內仍算)
        public static bool InsideField(Vector3 p) =>
            Mathf.Abs(p.x) <= FieldCad.WallInner && Mathf.Abs(p.z) <= FieldCad.WallInner && p.y >= -FloorSlack;

        public static Vector3 LoadingZoneCenter(Alliance a) =>
            S(a) * new Vector3(-(FieldCad.WallInner + FieldCad.LoadingZoneTapeX) / 2f, 0f, (FieldCad.LoadingZoneZMin + FieldCad.LoadingZoneZMax) / 2f);

        public static Vector3 GardenCenter(Alliance a) =>
            S(a) * new Vector3(-(FieldCad.WallInner + FieldCad.GardenTapeEndX) / 2f, 0f, -(FieldCad.WallInner + FieldCad.GardenTapeInnerZ) / 2f);
    }
}

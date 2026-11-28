using System.Collections.Generic;
using UnityEngine;

namespace FtcSim
{
    // 場上所有 POLLEN / NECTAR:生成、移除、開場擺放(手冊 10.3.1;場地設定指南 11.1–11.3;位置取自官方 CAD 的預擺球)。
    public static class GamePieceManager
    {
        static readonly List<GamePiece> all = new List<GamePiece>();
        public static IReadOnlyList<GamePiece> All => all;

        // 階段 1 只有一台機器人:預載的 4 顆 POLLEN 放在這個聯盟的機器人旁(見 PreloadPositions)
        public static Alliance PreloadAlliance = Alliance.Red;

        static Transform root;
        static readonly Material[] mats = new Material[3];
        static readonly PhysicsMaterial[] physMats = new PhysicsMaterial[3];
        static PhysicsConfig matsFor;   // 物理材質依哪一份 PhysicsConfig 建立(換設定檔就重建)

        static readonly Color PollenColor = new Color(0.98f, 0.85f, 0.10f);
        static readonly Color NectarRedColor = new Color(0.90f, 0.12f, 0.12f);
        static readonly Color NectarBlueColor = new Color(0.12f, 0.32f, 0.92f);

        const float Gap = 0.002f;   // 擺放時球與球、球與牆之間留的空隙(不重疊才不會一開場被彈開)

        static void EnsureAssets()
        {
            if (root == null) root = new GameObject("GamePieces").transform;
            var cfg = PhysicsConfig.Current;
            if (matsFor == cfg && physMats[0] != null) return;
            matsFor = cfg;
            for (int i = 0; i < 3; i++)
            {
                var kind = (GamePieceKind)i;
                var p = cfg.Piece(kind);   // 共用物件,只讀
                physMats[i] = new PhysicsMaterial(kind.ToString())
                {
                    bounciness = p.Bounciness, staticFriction = p.StaticFriction, dynamicFriction = p.DynamicFriction,
                    bounceCombine = PhysicsMaterialCombine.Maximum, frictionCombine = PhysicsMaterialCombine.Average,
                };
                if (mats[i] == null)
                {
                    mats[i] = FieldBuilder.MakeMat(kind == GamePieceKind.Pollen ? PollenColor : kind == GamePieceKind.NectarRed ? NectarRedColor : NectarBlueColor);
                    mats[i].enableInstancing = true;
                }
            }
        }

        public static GamePiece Spawn(GamePieceKind k, Vector3 pos, Vector3 vel)
        {
            EnsureAssets();
            var p = PhysicsConfig.Current.Piece(k);
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = k.ToString();
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * p.Diameter;
            go.GetComponent<Renderer>().sharedMaterial = mats[(int)k];
            go.GetComponent<SphereCollider>().sharedMaterial = physMats[(int)k];
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = p.Mass;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.linearVelocity = vel;
            var piece = go.AddComponent<GamePiece>();
            piece.Init(k, rb, p);
            all.Add(piece);
            return piece;
        }

        public static void Remove(GamePiece p)
        {
            if (p == null) { all.RemoveAll(x => x == null); return; }
            all.Remove(p);
            // 先停用:立刻離開物理世界(Destroy 要等到這一幀結束,期間可能還會跑好幾個物理步)
            p.gameObject.SetActive(false);
            Object.Destroy(p.gameObject);
        }

        public static void ClearAll()
        {
            foreach (var p in all)
                if (p != null) { p.gameObject.SetActive(false); Object.Destroy(p.gameObject); }
            all.Clear();
        }

        // 開場:清掉所有球、HIVE 回到開場姿勢,再照手冊擺放。
        // 場上 POLLEN 24(4 FLOWER × 4、2 GARDEN × 4)+ 預載 4;NECTAR 6(每個朝上 CELL 3 顆同色)。
        // 聯盟區的 5 顆 NECTAR 不在場上(階段 4 由自動人類玩家放入)。
        public static void ResetToMatchStart(bool includeRobotPreload)
        {
            ClearAll();
            Hive.EnsureBuilt();
            Hive.ResetAllToMatchStart();

            var pollen = PhysicsConfig.Current.Piece(GamePieceKind.Pollen);
            float rp = pollen.Diameter / 2f;

            // FLOWER:4 顆疊在管軸上,最下面一顆坐在地墊上(設定指南 11.2;CAD 預擺球心高 0.0356/0.1090/0.1824/0.2558)
            foreach (var axis in FieldCad.FlowerAxis)
                for (int i = 0; i < 4; i++)
                    Spawn(GamePieceKind.Pollen, new Vector3(axis.x, rp + Gap + i * (pollen.Diameter + Gap), axis.z), Vector3.zero);

            // GARDEN:4 顆排成一列,從聯盟牆那個牆角開始,貼兩面牆(設定指南 11.3)
            foreach (var a in new[] { Alliance.Red, Alliance.Blue })
            {
                float s = a == Alliance.Red ? 1f : -1f;   // 紅方座標,藍方點對稱
                float z = -(FieldCad.WallInner - rp - Gap);
                for (int i = 0; i < 4; i++)
                {
                    float x = -(FieldCad.WallInner - rp - Gap) + i * (pollen.Diameter + Gap);
                    Spawn(GamePieceKind.Pollen, new Vector3(s * x, rp + Gap, s * z), Vector3.zero);
                }
            }

            // 朝上 CELL:3 顆同色 NECTAR 貼 CELL 後壁、靠同色聯盟區那側的側壁、彼此相鄰(設定指南 11.1)
            foreach (var a in new[] { Alliance.Red, Alliance.Blue })
            {
                var kind = a == Alliance.Red ? GamePieceKind.NectarRed : GamePieceKind.NectarBlue;
                float rn = PhysicsConfig.Current.Piece(kind).Diameter / 2f;
                foreach (var local in Hive.MatchStartNectarLocal(a, rn, Gap))
                    Spawn(kind, Hive.MatchStartLocalToWorld(a, local), Vector3.zero);
            }

            if (includeRobotPreload)
                foreach (var pos in PreloadPositions(PreloadAlliance, rp))
                    Spawn(GamePieceKind.Pollen, pos, Vector3.zero);
        }

        // 機器人預載(階段 1 放地上):內建機器人起始位置見 BuiltinRobot.StartPose(紅方車中心 (-1.559, 0)、車頭朝 +X、18 in 見方)。
        // 4 顆沿車身排在車子左側(紅方 +Z 側)地上:離牆 0.13 m 起往場內排,z = 車半寬 + 5 cm + 球半徑 ≈ 0.314
        // (在車身 |z| ≤ 0.229 與 LOADING ZONE z ≥ 0.607 之間)。藍方點對稱。
        public static IEnumerable<Vector3> PreloadPositions(Alliance a, float r)
        {
            float s = a == Alliance.Red ? 1f : -1f;
            BuiltinRobot.StartPose(Alliance.Red, out var start, out _);
            float z = start.y + BuiltinRobot.HalfSize + 0.05f + r;
            for (int i = 0; i < 4; i++)
            {
                float x = -(FieldCad.WallInner - 0.13f) + i * (2f * r + 0.004f);
                yield return new Vector3(s * x, r + Gap, s * z);
            }
        }
    }
}

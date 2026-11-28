using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FtcSim
{
    [Serializable]
    public class PieceParams
    {
        public float Diameter;
        public float Mass;
        public float Bounciness;
        public float StaticFriction;
        public float DynamicFriction;
        public float RollingResistance;

        public PieceParams Clone() => (PieceParams)MemberwiseClone();
    }

    // 物理參數(估計值放 StreamingAssets/physics.json)。缺欄位或不合法值 → 用預設並警告,不默默讀成 0。
    public class PhysicsConfig
    {
        const float Unset = -1f; // JSON 缺欄位時保留的哨兵值

        [Serializable] class PieceDto
        {
            public float diameter = Unset, mass = Unset, bounciness = Unset,
                staticFriction = Unset, dynamicFriction = Unset, rollingResistance = Unset;
        }

        [Serializable] class Dto
        {
            public PieceDto pollen = new PieceDto();
            public PieceDto nectarRed = new PieceDto();
            public PieceDto nectarBlue = new PieceDto();
            public float hiveOverCenterTorque = Unset, hiveDamping = Unset, hiveMass = Unset, tileFriction = Unset, robotRollingResistance = Unset;
        }

        readonly PieceParams[] _pieces = new PieceParams[3];
        public float HiveOverCenterTorque = 3.0f;
        public float HiveDamping = 2.0f;
        public float HiveMass = 4.0f;   // HIVE 本體(會翻的部分)質量 kg
        public float TileFriction = 0.9f;
        // 內建底盤的滾動阻力係數(減速度 = 係數 · g);只在 FLOAT 滑行、推不動時看得出來
        public float RobotRollingResistance = 0.03f;

        public PieceParams Piece(GamePieceKind k) => _pieces[(int)k];

        PhysicsConfig()
        {
            _pieces[(int)GamePieceKind.Pollen] = DefaultPiece(0.071f, 0.030f);
            _pieces[(int)GamePieceKind.NectarRed] = DefaultPiece(0.091f, 0.050f);
            _pieces[(int)GamePieceKind.NectarBlue] = DefaultPiece(0.091f, 0.050f);
        }

        static PieceParams DefaultPiece(float d, float m) => new PieceParams
        {
            Diameter = d, Mass = m, Bounciness = 0.45f,
            StaticFriction = 0.6f, DynamicFriction = 0.5f, RollingResistance = 0.02f,
        };

        public static PhysicsConfig Defaults() => new PhysicsConfig();

        // 永不為 null:載入前就是預設值
        public static PhysicsConfig Current = Defaults();

        // 讀 StreamingAssets/physics.json 並設為 Current;檔案不存在也只警告
        public static List<string> LoadFromStreamingAssets()
        {
            var path = Path.Combine(Application.streamingAssetsPath, "physics.json");
            string json = null;
            try { json = File.ReadAllText(path); } catch (Exception) { }
            if (json == null)
            {
                Current = Defaults();
                return new List<string> { "physics.json 讀取失敗,使用預設值" };
            }
            Current = Load(json, out var w);
            return w;
        }

        public static PhysicsConfig Load(string json, out List<string> warnings)
        {
            warnings = new List<string>();
            var cfg = Defaults();
            Dto dto;
            try { dto = JsonUtility.FromJson<Dto>(json); }
            catch (Exception e) { dto = null; warnings.Add("physics.json 格式錯誤,使用預設值: " + e.Message); }
            if (dto == null)
            {
                if (warnings.Count == 0) warnings.Add("physics.json 為空,使用預設值");
                return cfg;
            }

            ApplyPiece(cfg.Piece(GamePieceKind.Pollen), dto.pollen, "pollen", warnings);
            ApplyPiece(cfg.Piece(GamePieceKind.NectarRed), dto.nectarRed, "nectarRed", warnings);
            ApplyPiece(cfg.Piece(GamePieceKind.NectarBlue), dto.nectarBlue, "nectarBlue", warnings);
            cfg.HiveOverCenterTorque = Pick(dto.hiveOverCenterTorque, cfg.HiveOverCenterTorque, false, "hiveOverCenterTorque", warnings);
            cfg.HiveDamping = Pick(dto.hiveDamping, cfg.HiveDamping, true, "hiveDamping", warnings);
            cfg.HiveMass = Pick(dto.hiveMass, cfg.HiveMass, false, "hiveMass", warnings);
            cfg.TileFriction = Pick(dto.tileFriction, cfg.TileFriction, true, "tileFriction", warnings);
            cfg.RobotRollingResistance = Pick(dto.robotRollingResistance, cfg.RobotRollingResistance, true, "robotRollingResistance", warnings);
            return cfg;
        }

        static void ApplyPiece(PieceParams p, PieceDto d, string key, List<string> w)
        {
            if (d == null) d = new PieceDto();
            p.Diameter = Pick(d.diameter, p.Diameter, false, key + ".diameter", w);
            p.Mass = Pick(d.mass, p.Mass, false, key + ".mass", w);
            p.Bounciness = Pick(d.bounciness, p.Bounciness, true, key + ".bounciness", w);
            p.StaticFriction = Pick(d.staticFriction, p.StaticFriction, true, key + ".staticFriction", w);
            p.DynamicFriction = Pick(d.dynamicFriction, p.DynamicFriction, true, key + ".dynamicFriction", w);
            p.RollingResistance = Pick(d.rollingResistance, p.RollingResistance, true, key + ".rollingResistance", w);
        }

        // allowZero=false:必須 > 0;true:允許 0 但不可為負(缺欄位以 -1 哨兵辨識)
        static float Pick(float v, float def, bool allowZero, string key, List<string> w)
        {
            bool missing = v == Unset;
            bool bad = float.IsNaN(v) || float.IsInfinity(v) || v < 0f || (!allowZero && v <= 0f);
            if (missing) { w.Add(key); return def; }
            if (bad) { w.Add(key); return def; }
            return v;
        }
    }
}

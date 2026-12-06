using NUnit.Framework;
using UnityEngine;

namespace FtcSim.Tests
{
    public class RobotModelLoaderTests
    {
        GameObject _root;
        [TearDown] public void Td() { if (_root) Object.DestroyImmediate(_root); }

        static Transform Child(Transform p, string n) { var g = new GameObject(n); g.transform.SetParent(p, false); return g.transform; }

        [Test]
        public void PathOf_UsesNames_AndDisambiguatesSiblings()
        {
            _root = new GameObject("root");
            var body = Child(_root.transform, "Body");
            var w1 = Child(body, "Wheel");
            var w2 = Child(body, "Wheel");
            Assert.AreEqual("Body", RobotModelLoader.PathOf(_root.transform, body));
            Assert.AreEqual("Body/Wheel", RobotModelLoader.PathOf(_root.transform, w1));
            Assert.AreEqual("Body/Wheel#2", RobotModelLoader.PathOf(_root.transform, w2));
        }

        [Test]
        public void Paths_AreStable_WhenSiblingOrderOfOtherNamesChanges()
        {
            _root = new GameObject("root");
            var a = Child(_root.transform, "Intake");
            var b = Child(_root.transform, "Flywheel");
            string before = RobotModelLoader.PathOf(_root.transform, b);
            a.SetAsLastSibling();   // simulates re-export reordering nodes
            Assert.AreEqual(before, RobotModelLoader.PathOf(_root.transform, b));
        }

        [Test]
        public void UnwrapScene_RemovesSingleWrapper_KeepsChildren()
        {
            _root = new GameObject("root");
            var scene = Child(_root.transform, "Scene");
            var a = Child(scene, "Body"); Child(a, "Wheel");
            RobotModelLoader.UnwrapScene(_root.transform);
            var parts = RobotModelLoader.Enumerate(_root.transform);
            Assert.IsNotNull(parts.Find(p => p.Path == "Body/Wheel"));
            Assert.IsNull(parts.Find(p => p.Path.StartsWith("Scene")));
        }

        [Test]
        public void UnwrapScene_TwoRootNodes_LeftAlone()
        {
            _root = new GameObject("root");
            Child(_root.transform, "A"); Child(_root.transform, "B");
            RobotModelLoader.UnwrapScene(_root.transform);
            Assert.AreEqual(2, _root.transform.childCount);
        }

        [Test]
        public void Enumerate_ListsAllDescendants()
        {
            _root = new GameObject("root");
            var body = Child(_root.transform, "Body");
            Child(body, "A"); Child(body, "B");
            var parts = RobotModelLoader.Enumerate(_root.transform);
            Assert.AreEqual(3, parts.Count);
            Assert.IsNotNull(parts.Find(p => p.Path == "Body/B"));
        }

        [Test]
        public void ApplyCorrection_SetsScaleAndRotation()
        {
            _root = new GameObject("root");
            var cfg = new RobotConfig { ModelScale = 0.001f, ModelRotationEuler = new Vector3(0, 90, 0) };
            RobotModelLoader.ApplyCorrection(_root.transform, cfg);
            Assert.AreEqual(0.001f, _root.transform.localScale.x, 1e-9f);
            Assert.AreEqual(90f, _root.transform.localEulerAngles.y, 1e-3f);
        }

        [Test]
        public void CheckSize_FlagsMillimetreExport()
        {
            var m = new LoadedRobotModel { Bounds = new Bounds(Vector3.zero, new Vector3(457f, 300f, 457f)) };
            RobotModelLoader.CheckSize(m);
            Assert.AreEqual(1, m.Warnings.Count);
            StringAssert.Contains("ModelScale", m.Warnings[0]);
        }

        [Test]
        public void CheckSize_AcceptsNormalRobot()
        {
            var m = new LoadedRobotModel { Bounds = new Bounds(Vector3.zero, new Vector3(0.45f, 0.3f, 0.45f)) };
            RobotModelLoader.CheckSize(m);
            Assert.IsEmpty(m.Warnings);
        }
    }
}

namespace FtcSim.Tests
{
    public class ConfiguredRobotTests
    {
        [Test]
        public void DeriveGeometry_AveragesWheelPositions()
        {
            var pos = new Vector3?[]
            {
                new Vector3(-0.2f, 0, 0.15f), new Vector3(0.2f, 0, 0.15f),
                new Vector3(-0.2f, 0, -0.15f), new Vector3(0.2f, 0, -0.15f),
            };
            var g = ConfiguredRobot.DeriveGeometry(pos);
            Assert.AreEqual(0.2f, g.HalfTrack, 1e-5f);
            Assert.AreEqual(0.15f, g.HalfWheelbase, 1e-5f);
            Assert.IsTrue(g.Complete);
        }

        [Test]
        public void DeriveGeometry_MissingWheels_FallsBackAndIsIncomplete()
        {
            var g = ConfiguredRobot.DeriveGeometry(new Vector3?[4]);
            Assert.IsFalse(g.Complete);
            Assert.AreEqual(0.190f, g.HalfTrack, 1e-5f);
        }

        [Test]
        public void CornerIndex_MatchesChassisOrder()
        {
            Assert.AreEqual(0, ConfiguredRobot.CornerIndex(WheelCorner.FrontLeft));
            Assert.AreEqual(3, ConfiguredRobot.CornerIndex(WheelCorner.BackRight));
            Assert.AreEqual(-1, ConfiguredRobot.CornerIndex(WheelCorner.None));
        }
    }
}

namespace FtcSim.Tests
{
    public class ModelBoundsTests
    {
        GameObject _root;
        [TearDown] public void Td() { if (_root) Object.DestroyImmediate(_root); }

        static GameObject Cube(Transform parent, Vector3 size)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localScale = size;
            return g;
        }

        [Test]
        public void Bounds_IncludeRootScale_SoMillimetreFixClearsWarning()
        {
            _root = new GameObject("root");
            Cube(_root.transform, new Vector3(457f, 300f, 457f));          // 以 mm 匯出的 18 in 方塊
            var m = new LoadedRobotModel { Root = _root };
            m.Bounds = RobotModelLoader.ComputeBounds(_root.transform);
            RobotModelLoader.CheckSize(m);
            Assert.AreEqual(1, m.Warnings.Count);                           // 還沒縮放：提示
            RobotModelLoader.ApplyCorrection(_root.transform, new RobotConfig { ModelScale = 0.001f });
            m.Warnings.Clear();
            m.Bounds = RobotModelLoader.ComputeBounds(_root.transform);
            RobotModelLoader.CheckSize(m);
            Assert.IsEmpty(m.Warnings);                                     // 縮放後 0.457 m：不再提示
            Assert.AreEqual(0.457f, m.Bounds.size.x, 1e-3f);
        }

        [Test]
        public void Bounds_IncludeRootRotation_ZUpExportLiftsToFloor()
        {
            _root = new GameObject("robotRoot");
            var model = new GameObject("model");
            model.transform.SetParent(_root.transform, false);
            Cube(model.transform, new Vector3(0.4f, 0.4f, 0.1f));          // Z 向上匯出：「高」是 Z = 0.1，Y 方向是 0.4
            model.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // 轉正：Z 軸變成 Y 軸
            var b = RobotModelLoader.ComputeBounds(_root.transform, _root.transform);
            Assert.AreEqual(0.1f, b.size.y, 1e-3f);
            Assert.AreEqual(0.4f, b.size.z, 1e-3f);
            // 和 ConfiguredRobot.Create 一樣把最低點抬到 y = 0
            var lp = model.transform.localPosition; lp.y -= b.min.y; model.transform.localPosition = lp;
            Assert.AreEqual(0f, RobotModelLoader.ComputeBounds(_root.transform, _root.transform).min.y, 1e-4f);
        }
    }

    public class RobotConfigValidationTests
    {
        static RobotConfig WithWheel(string motor, float gear, bool reversed)
        {
            var c = new RobotConfig();
            c.Parts.Add(new PartConfig { NodePath = "w", Role = PartRole.Wheel, Corner = WheelCorner.FrontLeft, MotorId = motor, GearRatio = gear, Reversed = reversed });
            return c;
        }

        [Test] public void Wheel312Gear1_Valid() => Assert.IsEmpty(WithWheel("gobilda-5203-312", 1f, false).Validate());
        [Test] public void Wheel435_Rejected() => Assert.IsTrue(WithWheel("gobilda-5203-435", 1f, false).Validate().Exists(e => e.Contains("312")));
        [Test] public void WheelGear2_Rejected() => Assert.IsTrue(WithWheel("gobilda-5203-312", 2f, false).Validate().Exists(e => e.Contains("gear ratio")));
        [Test] public void WheelReversed_Rejected() => Assert.IsTrue(WithWheel("gobilda-5203-312", 1f, true).Validate().Exists(e => e.Contains("reversing")));
    }
}

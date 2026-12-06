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

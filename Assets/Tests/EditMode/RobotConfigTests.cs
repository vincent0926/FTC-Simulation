using NUnit.Framework;
using UnityEngine;

namespace FtcSim.Tests
{
    public class RobotConfigTests
    {
        static RobotConfig Sample()
        {
            var c = new RobotConfig { Name = "t", GlbFile = "t.glb", Capacity = 4, MassKg = 11.5f };
            c.Parts.Add(new PartConfig { NodePath = "Body/WheelFL", Role = PartRole.Wheel, Corner = WheelCorner.FrontLeft, HardwareName = "frontLeft" });
            c.Parts.Add(new PartConfig { NodePath = "Body/Roller", Role = PartRole.Intake, HardwareName = "intake", Reversed = true, GearRatio = 2f });
            return c;
        }

        [Test]
        public void Json_RoundTrip_KeepsParts()
        {
            var back = RobotConfig.FromJson(Sample().ToJson());
            Assert.AreEqual(4, back.Capacity);
            Assert.AreEqual(2, back.Parts.Count);
            var roller = back.FindByHardware("intake");
            Assert.AreEqual("Body/Roller", roller.NodePath);
            Assert.IsTrue(roller.Reversed);
            Assert.AreEqual(2f, roller.GearRatio);
            Assert.AreEqual(PartRole.Intake, roller.Role);
        }

        [Test]
        public void Compression_DefaultIsLinear()
        {
            var c = new RobotConfig();
            Assert.AreEqual(0.3f, c.CompressionEfficiency(0f), 1e-4f);
            Assert.AreEqual(0.65f, c.CompressionEfficiency(90f), 1e-4f);
            Assert.AreEqual(1f, c.CompressionEfficiency(180f), 1e-4f);
            Assert.AreEqual(1f, c.CompressionEfficiency(400f), 1e-4f); // clamps
        }

        [Test]
        public void Compression_CustomTable_Interpolates_AndSurvivesJson()
        {
            var c = new RobotConfig();
            c.Compression.Clear();
            c.Compression.Add(new CompressionPoint { Angle = 100, Efficiency = 0.8f });
            c.Compression.Add(new CompressionPoint { Angle = 0, Efficiency = 0.2f });
            var back = RobotConfig.FromJson(c.ToJson());
            Assert.AreEqual(0.5f, back.CompressionEfficiency(50f), 1e-4f);
        }

        [Test]
        public void Validate_FlagsDuplicateNamesAndMissingCorner()
        {
            var c = Sample();
            c.Parts.Add(new PartConfig { NodePath = "x", Role = PartRole.Flywheel, HardwareName = "intake" });
            c.Parts.Add(new PartConfig { NodePath = "y", Role = PartRole.Wheel });
            var errs = c.Validate();
            Assert.IsTrue(errs.Exists(e => e.Contains("duplicate")));
            Assert.IsTrue(errs.Exists(e => e.Contains("corner")));
        }

        [Test]
        public void Validate_CleanConfig_HasNoErrors() => Assert.IsEmpty(Sample().Validate());

        [Test]
        public void FromJson_NewerVersion_Throws()
        {
            var c = Sample(); c.Version = 99;
            Assert.Throws<System.ArgumentException>(() => RobotConfig.FromJson(c.ToJson()));
        }
    }
}

namespace FtcSim.Tests
{
    public class RobotSetupModelTests
    {
        [Test]
        public void GetOrAdd_ReusesExistingPart()
        {
            var c = new RobotConfig();
            var a = RobotSetupModel.GetOrAdd(c, "Body/A");
            var b = RobotSetupModel.GetOrAdd(c, "Body/A");
            Assert.AreSame(a, b);
            Assert.AreEqual(1, c.Parts.Count);
        }

        [Test]
        public void CycleRole_GivesDefaultsAndUniqueNames()
        {
            var c = new RobotConfig();
            var p1 = RobotSetupModel.GetOrAdd(c, "A");
            var p2 = RobotSetupModel.GetOrAdd(c, "B");
            p1.Role = PartRole.Wheel; RobotSetupModel.CycleRole(c, p1);   // Wheel -> Intake
            Assert.AreEqual(PartRole.Intake, p1.Role);
            Assert.AreEqual("intake", p1.HardwareName);
            p2.Role = PartRole.Wheel; RobotSetupModel.CycleRole(c, p2);   // 也變 Intake,名稱已被占用
            Assert.AreEqual("", p2.HardwareName);
            Assert.IsTrue(c.Validate().Exists(e => e.Contains("hardware name")));
        }

        [Test]
        public void CycleCorner_WrapsAround()
        {
            var p = new PartConfig { Corner = WheelCorner.BackRight };
            RobotSetupModel.CycleCorner(p);
            Assert.AreEqual(WheelCorner.None, p.Corner);
        }

        [Test]
        public void CycleMotor_StaysInCatalog()
        {
            var p = new PartConfig { MotorId = "gobilda-5203-312" };
            for (int i = 0; i < 12; i++) { RobotSetupModel.CycleMotor(p); Assert.DoesNotThrow(() => MotorCatalog.Get(p.MotorId)); }
        }

        [Test]
        public void TryFloat_IsCultureInvariant_AndRejectsGarbage()
        {
            Assert.IsTrue(RobotSetupModel.TryFloat("0.25", out var v)); Assert.AreEqual(0.25f, v);
            Assert.IsFalse(RobotSetupModel.TryFloat("abc", out _));
            Assert.IsFalse(RobotSetupModel.TryFloat("NaN", out _));
        }

        [Test]
        public void CompressionRows_AddAndRemove_KeepAtLeastOne()
        {
            var c = new RobotConfig();
            RobotSetupModel.AddCompressionRow(c);
            Assert.AreEqual(3, c.Compression.Count);
            RobotSetupModel.RemoveCompressionRow(c, 0); RobotSetupModel.RemoveCompressionRow(c, 0); RobotSetupModel.RemoveCompressionRow(c, 0);
            Assert.AreEqual(1, c.Compression.Count);
        }
    }
}

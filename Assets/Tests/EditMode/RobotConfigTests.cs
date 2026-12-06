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

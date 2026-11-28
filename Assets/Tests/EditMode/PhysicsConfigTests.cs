using System.Collections.Generic;
using NUnit.Framework;

namespace FtcSim.Tests
{
    public class PhysicsConfigTests
    {
        [Test]
        public void Defaults_MatchManualDiameters()
        {
            var c = PhysicsConfig.Load("{}", out _);
            Assert.AreEqual(0.071f, c.Piece(GamePieceKind.Pollen).Diameter, 1e-6);
            Assert.AreEqual(0.091f, c.Piece(GamePieceKind.NectarRed).Diameter, 1e-6);
            Assert.AreEqual(0.091f, c.Piece(GamePieceKind.NectarBlue).Diameter, 1e-6);
        }

        [Test]
        public void Current_IsNeverNull() => Assert.IsNotNull(PhysicsConfig.Current);

        [Test]
        public void MissingField_UsesDefaultAndWarns()
        {
            var c = PhysicsConfig.Load("{\"pollen\":{\"diameter\":0.071}}", out List<string> w);
            Assert.Greater(c.Piece(GamePieceKind.Pollen).Mass, 0f);
            Assert.Contains("pollen.mass", w);
        }

        [Test]
        public void ZeroMass_Rejected()
        {
            var c = PhysicsConfig.Load("{\"pollen\":{\"mass\":0}}", out List<string> w);
            Assert.Greater(c.Piece(GamePieceKind.Pollen).Mass, 0f);
            Assert.Contains("pollen.mass", w);
        }

        [Test]
        public void ValidValue_IsUsed()
        {
            var c = PhysicsConfig.Load("{\"pollen\":{\"mass\":0.5},\"tileFriction\":0.7}", out _);
            Assert.AreEqual(0.5f, c.Piece(GamePieceKind.Pollen).Mass, 1e-6);
            Assert.AreEqual(0.7f, c.TileFriction, 1e-6);
        }

        [Test]
        public void MalformedJson_UsesAllDefaults()
        {
            PhysicsConfig c = null;
            List<string> w = null;
            Assert.DoesNotThrow(() => c = PhysicsConfig.Load("{oops", out w));
            Assert.GreaterOrEqual(w.Count, 1);
            Assert.Greater(c.HiveOverCenterTorque, 0f);
        }
    }
}

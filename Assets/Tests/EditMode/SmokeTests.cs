using NUnit.Framework;
using UnityEngine;

namespace FtcSim.Tests
{
    public class SmokeTests
    {
        [Test]
        public void Physics_Is120Hz()
        {
            SimBootstrap.ConfigurePhysics();
            Assert.AreEqual(1f / 120f, Time.fixedDeltaTime, 1e-6);
        }
    }
}

using FtcSim.Bridge;
using NUnit.Framework;

namespace FtcSim.Tests
{
    public class CompileReportTests
    {
        static Protocol.CompileResult Failed()
        {
            var r = new Protocol.CompileResult { Ok = false };
            r.Diagnostics.Add(new Protocol.Diagnostic { File = "BadCompile.java", Line = 10, Col = 17, Message = "incompatible types" });
            return r;
        }

        static Protocol.CompileResult WithMissing()
        {
            var r = new Protocol.CompileResult { Ok = true };
            r.Missing.Add(new Protocol.MissingSymbol { FromClass = "mixed.UsesLed", Owner = "com/qualcomm/robotcore/hardware/LED", Member = "", Reason = "notImplemented" });
            r.Missing.Add(new Protocol.MissingSymbol { FromClass = "mixed.UsesLed", Owner = "com/qualcomm/robotcore/hardware/LED", Member = "enable(Z)V", Reason = "notImplemented" });
            r.Missing.Add(new Protocol.MissingSymbol { FromClass = "team.PedroAuto", Owner = "com/qualcomm/hardware/gobilda/GoBildaPinpointDriver", Member = "", Reason = "phase5" });
            return r;
        }

        [Test]
        public void CompileError_ShowsFileLineColMessage()
        {
            var s = CompileReport.Format(Failed());
            StringAssert.Contains("編譯失敗（1 個錯誤）", s);
            StringAssert.Contains("BadCompile.java:10:17  incompatible types", s);
        }

        [Test]
        public void Success_NoMissing()
        {
            Assert.AreEqual("編譯成功", CompileReport.Format(new Protocol.CompileResult { Ok = true }));
        }

        [Test]
        public void Missing_GroupedByReason_WithReadableNames()
        {
            var s = CompileReport.Format(WithMissing());
            StringAssert.Contains("【模擬器尚未實作】", s);
            StringAssert.Contains("【之後階段（Phase 5）才支援】", s);
            StringAssert.Contains("com.qualcomm.robotcore.hardware.LED.enable()", s);
            StringAssert.Contains("com.qualcomm.hardware.gobilda.GoBildaPinpointDriver", s);
        }

        [Test]
        public void BlockedOpModes_OnlyThoseWithMissing()
        {
            var blocked = CompileReport.BlockedOpModes(WithMissing());
            Assert.IsTrue(blocked.Contains("mixed.UsesLed"));
            Assert.IsTrue(blocked.Contains("team.PedroAuto"));
            Assert.IsFalse(blocked.Contains("mixed.Plain"));
        }

        [Test]
        public void BlockedOpModes_EmptyWhenCompileFailed()
        {
            Assert.AreEqual(0, CompileReport.BlockedOpModes(Failed()).Count);
        }

        [Test]
        public void MissingFor_ListsOnlyThatOpMode()
        {
            var l = CompileReport.MissingFor(WithMissing(), "mixed.UsesLed");
            Assert.AreEqual(2, l.Count);
            CollectionAssert.Contains(l, "com.qualcomm.robotcore.hardware.LED");
            CollectionAssert.Contains(l, "com.qualcomm.robotcore.hardware.LED.enable()");
        }
    }
}

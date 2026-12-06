using System.Collections.Generic;

namespace FtcSim.Bridge
{
    /// <summary>
    /// 底盤四顆馬達以外的裝置（吸球、飛輪、送球馬達、伺服…）。由機器人機構實作，RobotLink 負責與 Java 對接：
    /// 裝置清單在 INIT 之前以 HARDWARE 送出，之後每個 tick 送 AUX_TICK（編碼器）並從 MOTORS 第 4 筆起取回指令。
    /// </summary>
    public interface IAuxHardware
    {
        /// <summary>清單變動時遞增，RobotLink 會重送 HARDWARE。</summary>
        int Version { get; }
        IList<Protocol.AuxDevice> Devices { get; }
        /// <summary>馬達編碼器的絕對累計值與速度（ticks、ticks/s）；伺服項目填 0。長度 = Devices.Count。</summary>
        void ReadEncoders(double[] ticks, double[] vel);
        /// <summary>Java 的指令：cmds[offset + k] 對應 Devices[k]。伺服的 Power = 位置（-1 = 未指令）。</summary>
        void Apply(Protocol.MotorCmd[] cmds, int offset);
        /// <summary>OpMode 結束或中斷時呼叫：全部歸零。</summary>
        void ZeroAll();
    }
}

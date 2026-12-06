using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace FtcSim.Bridge
{
    /// <summary>Unity ↔ Java 協定編解碼（docs/spec/protocol.md）。位元組序 little-endian。</summary>
    public static class Protocol
    {
        public const int Version = 1;
        public const int MaxFrame = 1 << 20;

        public const byte Hello = 0x01, ListOpmodes = 0x10, CompileResultType = 0x11, OpmodeList = 0x12,
            Init = 0x20, Start = 0x21, Stop = 0x22, Shutdown = 0x23, HardwareType = 0x24,
            State = 0x30, Error = 0x31, Telemetry = 0x32, TickType = 0x40, MotorsType = 0x41, AuxTickType = 0x42;
        public const byte AuxMotor = 0, AuxServo = 1;
        /// <summary>MOTORS 項目的 runMode 若為此值，代表伺服：Power 欄位 = 位置 [0,1]，-1 = 尚未指令。</summary>
        public const byte RunModeServo = 10;

        public static readonly string[] ButtonNames =
        {
            "a", "b", "x", "y", "dpad_up", "dpad_down", "dpad_left", "dpad_right",
            "left_bumper", "right_bumper", "back", "start", "guide", "left_stick_button", "right_stick_button",
        };

        public readonly struct Frame
        {
            public readonly byte Type;
            public readonly byte[] Payload;
            public Frame(byte type, byte[] payload) { Type = type; Payload = payload; }
        }

        public class ProtocolException : IOException { public ProtocolException(string m) : base(m) { } }

        public struct GamepadBlock
        {
            public bool Connected;
            public float Lx, Ly, Rx, Ry, Lt, Rt;
            public int Buttons;
        }

        public class TickMsg
        {
            public uint TickIndex;
            public long SimTimeNs;
            public GamepadBlock Gamepad1, Gamepad2;
            public double[] EncoderTicks = new double[4];
            public double[] EncoderVel = new double[4];
            public float Yaw, Pitch, Roll, YawRate, Battery = 12.5f;
        }

        public struct MotorCmd
        {
            public float Power;
            public byte RunMode, ZeroPower;
            public bool ResetEncoder;
        }

        public class MotorsMsg
        {
            public uint TickIndex;
            public MotorCmd[] Motors = new MotorCmd[0];
        }

        public class AuxDevice
        {
            public string Name; public byte Kind; public double TicksPerRev, MaxRpm;
        }

        public class AuxTickMsg
        {
            public uint TickIndex;
            public double[] Ticks = new double[0];
            public double[] Vel = new double[0];
        }

        public class Diagnostic { public string File; public int Line, Col; public string Message; }
        public class MissingSymbol { public string FromClass, Owner, Member, Reason; }
        public class CompileResult { public bool Ok; public List<Diagnostic> Diagnostics = new List<Diagnostic>(); public List<MissingSymbol> Missing = new List<MissingSymbol>(); }
        public class OpModeInfo { public string ClassName, Name, Group; public byte Kind; public string PreselectTeleOp; }
        public class ErrorMsg { public string Kind, Message, StackTrace; }

        // ---------- 框架 ----------
        public static byte[] FrameBytes(byte type, byte[] payload)
        {
            var b = new byte[4 + 1 + payload.Length];
            BitConverter.GetBytes(1 + payload.Length).CopyTo(b, 0);   // 小端（x86/x64/ARM Windows）
            b[4] = type;
            Buffer.BlockCopy(payload, 0, b, 5, payload.Length);
            return b;
        }

        /// <summary>讀一個框架；在邊界結束回傳 false；中途結束或過大丟例外。</summary>
        public static bool TryReadFrame(Stream s, out Frame frame)
        {
            frame = default;
            var head = new byte[4];
            int n = ReadFully(s, head, 4);
            if (n == 0) return false;
            if (n < 4) throw new EndOfStreamException("framing: 標頭不完整");
            uint len = BitConverter.ToUInt32(head, 0);
            if (len < 1 || len > MaxFrame) throw new ProtocolException("framing: 長度不合法 " + len);
            var body = new byte[len];
            if (ReadFully(s, body, (int)len) < len) throw new EndOfStreamException("framing: 內容不完整");
            var payload = new byte[len - 1];
            Buffer.BlockCopy(body, 1, payload, 0, payload.Length);
            frame = new Frame(body[0], payload);
            return true;
        }

        static int ReadFully(Stream s, byte[] buf, int len)
        {
            int got = 0;
            while (got < len)
            {
                int r = s.Read(buf, got, len - got);
                if (r <= 0) break;
                got += r;
            }
            return got;
        }

        // ---------- 編解碼 ----------
        static void Str(BinaryWriter w, string s)
        {
            s = s ?? "";
            if (s.Length > 20000) s = s.Substring(0, 20000) + "…(截斷)";
            var b = Encoding.UTF8.GetBytes(s);
            w.Write((ushort)b.Length);
            w.Write(b);
        }

        static string Str(BinaryReader r)
        {
            int n = r.ReadUInt16();
            return Encoding.UTF8.GetString(r.ReadBytes(n));
        }

        static void Gp(BinaryWriter w, GamepadBlock g)
        {
            w.Write((byte)(g.Connected ? 1 : 0));
            w.Write(g.Lx); w.Write(g.Ly); w.Write(g.Rx); w.Write(g.Ry); w.Write(g.Lt); w.Write(g.Rt);
            w.Write(g.Buttons);
        }

        static GamepadBlock Gp(BinaryReader r) => new GamepadBlock
        {
            Connected = r.ReadByte() != 0,
            Lx = r.ReadSingle(), Ly = r.ReadSingle(), Rx = r.ReadSingle(), Ry = r.ReadSingle(), Lt = r.ReadSingle(), Rt = r.ReadSingle(),
            Buttons = r.ReadInt32(),
        };

        static byte[] Build(Action<BinaryWriter> f)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                f(w);
                w.Flush();
                return ms.ToArray();
            }
        }

        static T Parse<T>(byte[] p, Func<BinaryReader, T> f)
        {
            using (var ms = new MemoryStream(p))
            using (var r = new BinaryReader(ms)) return f(r);
        }

        public static byte[] EncodeHello() => Build(w => w.Write((ushort)Version));
        public static int DecodeHello(byte[] p) => Parse(p, r => (int)r.ReadUInt16());

        public static byte[] EncodeString(string s) => Build(w => Str(w, s));
        public static string DecodeString(byte[] p) => Parse(p, Str);

        public static byte[] EncodeState(int state) => Build(w => w.Write((byte)state));
        public static int DecodeState(byte[] p) => p[0];

        public static byte[] EncodeTick(TickMsg t) => Build(w =>
        {
            w.Write(t.TickIndex); w.Write(t.SimTimeNs);
            Gp(w, t.Gamepad1); Gp(w, t.Gamepad2);
            for (int i = 0; i < 4; i++) w.Write(t.EncoderTicks[i]);
            for (int i = 0; i < 4; i++) w.Write(t.EncoderVel[i]);
            w.Write(t.Yaw); w.Write(t.Pitch); w.Write(t.Roll); w.Write(t.YawRate); w.Write(t.Battery);
        });

        public static TickMsg DecodeTick(byte[] p) => Parse(p, r =>
        {
            var t = new TickMsg { TickIndex = r.ReadUInt32(), SimTimeNs = r.ReadInt64() };
            t.Gamepad1 = Gp(r); t.Gamepad2 = Gp(r);
            for (int i = 0; i < 4; i++) t.EncoderTicks[i] = r.ReadDouble();
            for (int i = 0; i < 4; i++) t.EncoderVel[i] = r.ReadDouble();
            t.Yaw = r.ReadSingle(); t.Pitch = r.ReadSingle(); t.Roll = r.ReadSingle(); t.YawRate = r.ReadSingle(); t.Battery = r.ReadSingle();
            return t;
        });

        public static byte[] EncodeMotors(MotorsMsg m) => Build(w =>
        {
            w.Write(m.TickIndex); w.Write((byte)m.Motors.Length);
            foreach (var c in m.Motors) { w.Write(c.Power); w.Write(c.RunMode); w.Write(c.ZeroPower); w.Write((byte)(c.ResetEncoder ? 1 : 0)); }
        });

        public static MotorsMsg DecodeMotors(byte[] p) => Parse(p, r =>
        {
            var m = new MotorsMsg { TickIndex = r.ReadUInt32() };
            int n = r.ReadByte();
            m.Motors = new MotorCmd[n];
            for (int i = 0; i < n; i++)
                m.Motors[i] = new MotorCmd { Power = r.ReadSingle(), RunMode = r.ReadByte(), ZeroPower = r.ReadByte(), ResetEncoder = r.ReadByte() != 0 };
            return m;
        });

        public static byte[] EncodeHardware(IList<AuxDevice> l) => Build(w =>
        {
            w.Write((byte)l.Count);
            foreach (var d in l) { Str(w, d.Name); w.Write(d.Kind); w.Write(d.TicksPerRev); w.Write(d.MaxRpm); }
        });

        public static List<AuxDevice> DecodeHardware(byte[] p) => Parse(p, r =>
        {
            var l = new List<AuxDevice>();
            for (int i = 0, n = r.ReadByte(); i < n; i++)
                l.Add(new AuxDevice { Name = Str(r), Kind = r.ReadByte(), TicksPerRev = r.ReadDouble(), MaxRpm = r.ReadDouble() });
            return l;
        });

        public static byte[] EncodeAuxTick(AuxTickMsg t) => Build(w =>
        {
            w.Write(t.TickIndex); w.Write((byte)t.Ticks.Length);
            for (int i = 0; i < t.Ticks.Length; i++) { w.Write(t.Ticks[i]); w.Write(t.Vel[i]); }
        });

        public static AuxTickMsg DecodeAuxTick(byte[] p) => Parse(p, r =>
        {
            var t = new AuxTickMsg { TickIndex = r.ReadUInt32() };
            int n = r.ReadByte();
            t.Ticks = new double[n]; t.Vel = new double[n];
            for (int i = 0; i < n; i++) { t.Ticks[i] = r.ReadDouble(); t.Vel[i] = r.ReadDouble(); }
            return t;
        });

        public static byte[] EncodeCompileResult(CompileResult c) => Build(w =>
        {
            w.Write((byte)(c.Ok ? 1 : 0));
            w.Write((ushort)c.Diagnostics.Count);
            foreach (var d in c.Diagnostics) { Str(w, d.File); w.Write(d.Line); w.Write(d.Col); Str(w, d.Message); }
            w.Write((ushort)c.Missing.Count);
            foreach (var m in c.Missing) { Str(w, m.FromClass); Str(w, m.Owner); Str(w, m.Member); Str(w, m.Reason); }
        });

        public static CompileResult DecodeCompileResult(byte[] p) => Parse(p, r =>
        {
            var c = new CompileResult { Ok = r.ReadByte() != 0 };
            for (int i = 0, n = r.ReadUInt16(); i < n; i++)
                c.Diagnostics.Add(new Diagnostic { File = Str(r), Line = r.ReadInt32(), Col = r.ReadInt32(), Message = Str(r) });
            for (int i = 0, n = r.ReadUInt16(); i < n; i++)
                c.Missing.Add(new MissingSymbol { FromClass = Str(r), Owner = Str(r), Member = Str(r), Reason = Str(r) });
            return c;
        });

        public static List<OpModeInfo> DecodeOpModeList(byte[] p) => Parse(p, r =>
        {
            var l = new List<OpModeInfo>();
            for (int i = 0, n = r.ReadUInt16(); i < n; i++)
                l.Add(new OpModeInfo { ClassName = Str(r), Name = Str(r), Group = Str(r), Kind = r.ReadByte(), PreselectTeleOp = Str(r) });
            return l;
        });

        public static byte[] EncodeOpModeList(List<OpModeInfo> l) => Build(w =>
        {
            w.Write((ushort)l.Count);
            foreach (var o in l) { Str(w, o.ClassName); Str(w, o.Name); Str(w, o.Group); w.Write(o.Kind); Str(w, o.PreselectTeleOp); }
        });

        public static ErrorMsg DecodeError(byte[] p) => Parse(p, r => new ErrorMsg { Kind = Str(r), Message = Str(r), StackTrace = Str(r) });
        public static byte[] EncodeError(ErrorMsg e) => Build(w => { Str(w, e.Kind); Str(w, e.Message); Str(w, e.StackTrace); });
    }
}

package com.ftcsim.host;

import java.io.ByteArrayOutputStream;
import java.io.EOFException;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.List;

/** Unity ↔ Java 協定的編解碼（docs/spec/protocol.md）。位元組序 little-endian。 */
public final class Protocol {
    private Protocol() {}

    public static final int VERSION = 1;
    public static final int MAX_FRAME = 1 << 20;

    // type
    public static final int HELLO = 0x01, LIST_OPMODES = 0x10, COMPILE_RESULT = 0x11, OPMODE_LIST = 0x12,
        INIT = 0x20, START = 0x21, STOP = 0x22, SHUTDOWN = 0x23, HARDWARE = 0x24,
        STATE = 0x30, ERROR = 0x31, TELEMETRY = 0x32, TICK = 0x40, MOTORS = 0x41, AUX_TICK = 0x42;

    public record Frame(int type, byte[] payload) {}

    public static final class ProtocolException extends IOException {
        public ProtocolException(String m) { super(m); }
    }

    // ---------- 框架 ----------
    public static byte[] frameBytes(int type, byte[] payload) {
        ByteBuffer b = ByteBuffer.allocate(4 + 1 + payload.length).order(ByteOrder.LITTLE_ENDIAN);
        b.putInt(1 + payload.length).put((byte) type).put(payload);
        return b.array();
    }

    public static void writeFrame(OutputStream out, int type, byte[] payload) throws IOException {
        out.write(frameBytes(type, payload));
        out.flush();
    }

    /** 讀一個框架；串流在框架邊界結束回傳 null；框架中途結束或過大丟例外。 */
    public static Frame readFrame(InputStream in) throws IOException {
        byte[] head = new byte[4];
        int n = readFully(in, head, 0, 4);
        if (n == 0) return null;
        if (n < 4) throw new EOFException("framing: 標頭不完整");
        long len = ByteBuffer.wrap(head).order(ByteOrder.LITTLE_ENDIAN).getInt() & 0xFFFFFFFFL;
        if (len < 1 || len > MAX_FRAME) throw new ProtocolException("framing: 長度不合法 " + len);
        byte[] body = new byte[(int) len];
        if (readFully(in, body, 0, body.length) < body.length) throw new EOFException("framing: 內容不完整");
        byte[] payload = new byte[body.length - 1];
        System.arraycopy(body, 1, payload, 0, payload.length);
        return new Frame(body[0] & 0xFF, payload);
    }

    private static int readFully(InputStream in, byte[] buf, int off, int len) throws IOException {
        int got = 0;
        while (got < len) {
            int r = in.read(buf, off + got, len - got);
            if (r < 0) break;
            got += r;
        }
        return got;
    }

    // ---------- 資料型別 ----------
    public record GamepadBlock(boolean connected, float lx, float ly, float rx, float ry, float lt, float rt, int buttons) {
        public static final GamepadBlock EMPTY = new GamepadBlock(false, 0, 0, 0, 0, 0, 0, 0);
        public static final String[] BUTTONS = {"a", "b", "x", "y", "dpad_up", "dpad_down", "dpad_left", "dpad_right",
            "left_bumper", "right_bumper", "back", "start", "guide", "left_stick_button", "right_stick_button"};
    }

    public record Tick(long tickIndex, long simTimeNs, GamepadBlock gamepad1, GamepadBlock gamepad2,
                       double[] encoderTicks, double[] encoderVel, float yaw, float pitch, float roll, float yawRate, float battery) {}

    public record MotorCmd(float power, int runMode, int zeroPower, boolean resetEncoder) {}

    public record Motors(long tickIndex, List<MotorCmd> motors) {}

    /** 額外裝置（階段 3）：kind 0 = 馬達、1 = 伺服。依順序對應 MOTORS 第 4 筆起的項目。 */
    public record AuxDevice(String name, int kind, double ticksPerRev, double maxRpm) {}
    public static final int AUX_MOTOR = 0, AUX_SERVO = 1;
    /** MOTORS 項目中 runMode 的伺服標記：power 欄位 = 位置 [0,1]（-1 = 尚未指令）。 */
    public static final int RUNMODE_SERVO = 10;
    public record AuxTick(long tickIndex, double[] ticks, double[] vel) {}

    public record Diagnostic(String file, int line, int col, String message) {}
    public record MissingSymbol(String fromClass, String owner, String member, String reason) {}
    public record CompileResult(boolean ok, List<Diagnostic> diagnostics, List<MissingSymbol> missing) {}
    public record OpModeInfo(String className, String name, String group, int kind, String preselectTeleOp) {}
    public record ErrorMsg(String kind, String message, String stackTrace) {}

    // ---------- 編碼 ----------
    private static final class W {
        final ByteArrayOutputStream bos = new ByteArrayOutputStream();
        ByteBuffer t = ByteBuffer.allocate(8).order(ByteOrder.LITTLE_ENDIAN);
        W u8(int v) { bos.write(v); return this; }
        W u16(int v) { t.clear(); t.putShort((short) v); bos.write(t.array(), 0, 2); return this; }
        W i32(int v) { t.clear(); t.putInt(v); bos.write(t.array(), 0, 4); return this; }
        W i64(long v) { t.clear(); t.putLong(v); bos.write(t.array(), 0, 8); return this; }
        W f32(float v) { return i32(Float.floatToRawIntBits(v)); }
        W f64(double v) { return i64(Double.doubleToRawLongBits(v)); }
        W str(String s) { if (s.length() > 20000) s = s.substring(0, 20000) + "…(截斷)"; byte[] b = s.getBytes(StandardCharsets.UTF_8); u16(b.length); bos.write(b, 0, b.length); return this; }
        byte[] bytes() { return bos.toByteArray(); }
    }

    private static final class R {
        final ByteBuffer b;
        R(byte[] p) { b = ByteBuffer.wrap(p).order(ByteOrder.LITTLE_ENDIAN); }
        int u8() { return b.get() & 0xFF; }
        int u16() { return b.getShort() & 0xFFFF; }
        int i32() { return b.getInt(); }
        long i64() { return b.getLong(); }
        float f32() { return b.getFloat(); }
        double f64() { return b.getDouble(); }
        String str() { int n = u16(); byte[] s = new byte[n]; b.get(s); return new String(s, StandardCharsets.UTF_8); }
    }

    public static byte[] encodeHello() { return new W().u16(VERSION).bytes(); }
    public static int decodeHello(byte[] p) { return new R(p).u16(); }

    public static byte[] encodeString(String s) { return new W().str(s).bytes(); }
    public static String decodeString(byte[] p) { return new R(p).str(); }

    private static void gp(W w, GamepadBlock g) {
        w.u8(g.connected() ? 1 : 0).f32(g.lx()).f32(g.ly()).f32(g.rx()).f32(g.ry()).f32(g.lt()).f32(g.rt()).i32(g.buttons());
    }
    private static GamepadBlock gp(R r) {
        return new GamepadBlock(r.u8() != 0, r.f32(), r.f32(), r.f32(), r.f32(), r.f32(), r.f32(), r.i32());
    }

    public static byte[] encodeTick(Tick t) {
        W w = new W().i32((int) t.tickIndex()).i64(t.simTimeNs());
        gp(w, t.gamepad1()); gp(w, t.gamepad2());
        for (double d : t.encoderTicks()) w.f64(d);
        for (double d : t.encoderVel()) w.f64(d);
        return w.f32(t.yaw()).f32(t.pitch()).f32(t.roll()).f32(t.yawRate()).f32(t.battery()).bytes();
    }

    public static Tick decodeTick(byte[] p) {
        R r = new R(p);
        long idx = r.i32() & 0xFFFFFFFFL; long ns = r.i64();
        GamepadBlock g1 = gp(r), g2 = gp(r);
        double[] enc = new double[4], vel = new double[4];
        for (int i = 0; i < 4; i++) enc[i] = r.f64();
        for (int i = 0; i < 4; i++) vel[i] = r.f64();
        return new Tick(idx, ns, g1, g2, enc, vel, r.f32(), r.f32(), r.f32(), r.f32(), r.f32());
    }

    public static byte[] encodeMotors(Motors m) {
        W w = new W().i32((int) m.tickIndex()).u8(m.motors().size());
        for (MotorCmd c : m.motors()) w.f32(c.power()).u8(c.runMode()).u8(c.zeroPower()).u8(c.resetEncoder() ? 1 : 0);
        return w.bytes();
    }

    public static Motors decodeMotors(byte[] p) {
        R r = new R(p);
        long idx = r.i32() & 0xFFFFFFFFL; int n = r.u8();
        List<MotorCmd> l = new ArrayList<>();
        for (int i = 0; i < n; i++) l.add(new MotorCmd(r.f32(), r.u8(), r.u8(), r.u8() != 0));
        return new Motors(idx, l);
    }

    public static byte[] encodeHardware(List<AuxDevice> l) {
        W w = new W().u8(l.size());
        for (AuxDevice d : l) w.str(d.name()).u8(d.kind()).f64(d.ticksPerRev()).f64(d.maxRpm());
        return w.bytes();
    }

    public static List<AuxDevice> decodeHardware(byte[] p) {
        R r = new R(p);
        List<AuxDevice> l = new ArrayList<>();
        for (int i = 0, n = r.u8(); i < n; i++) l.add(new AuxDevice(r.str(), r.u8(), r.f64(), r.f64()));
        return l;
    }

    public static byte[] encodeAuxTick(AuxTick t) {
        W w = new W().i32((int) t.tickIndex()).u8(t.ticks().length);
        for (int i = 0; i < t.ticks().length; i++) w.f64(t.ticks()[i]).f64(t.vel()[i]);
        return w.bytes();
    }

    public static AuxTick decodeAuxTick(byte[] p) {
        R r = new R(p);
        long idx = r.i32() & 0xFFFFFFFFL; int n = r.u8();
        double[] t = new double[n], v = new double[n];
        for (int i = 0; i < n; i++) { t[i] = r.f64(); v[i] = r.f64(); }
        return new AuxTick(idx, t, v);
    }

    public static byte[] encodeCompileResult(CompileResult c) {
        W w = new W().u8(c.ok() ? 1 : 0).u16(c.diagnostics().size());
        for (Diagnostic d : c.diagnostics()) w.str(d.file()).i32(d.line()).i32(d.col()).str(d.message());
        w.u16(c.missing().size());
        for (MissingSymbol m : c.missing()) w.str(m.fromClass()).str(m.owner()).str(m.member()).str(m.reason());
        return w.bytes();
    }

    public static CompileResult decodeCompileResult(byte[] p) {
        R r = new R(p);
        boolean ok = r.u8() != 0;
        List<Diagnostic> ds = new ArrayList<>();
        for (int i = 0, n = r.u16(); i < n; i++) ds.add(new Diagnostic(r.str(), r.i32(), r.i32(), r.str()));
        List<MissingSymbol> ms = new ArrayList<>();
        for (int i = 0, n = r.u16(); i < n; i++) ms.add(new MissingSymbol(r.str(), r.str(), r.str(), r.str()));
        return new CompileResult(ok, ds, ms);
    }

    public static byte[] encodeOpModeList(List<OpModeInfo> l) {
        W w = new W().u16(l.size());
        for (OpModeInfo o : l) w.str(o.className()).str(o.name()).str(o.group()).u8(o.kind()).str(o.preselectTeleOp());
        return w.bytes();
    }

    public static List<OpModeInfo> decodeOpModeList(byte[] p) {
        R r = new R(p);
        List<OpModeInfo> l = new ArrayList<>();
        for (int i = 0, n = r.u16(); i < n; i++) l.add(new OpModeInfo(r.str(), r.str(), r.str(), r.u8(), r.str()));
        return l;
    }

    public static byte[] encodeState(int state) { return new W().u8(state).bytes(); }
    public static int decodeState(byte[] p) { return new R(p).u8(); }

    public static byte[] encodeError(ErrorMsg e) { return new W().str(e.kind()).str(e.message()).str(e.stackTrace()).bytes(); }
    public static ErrorMsg decodeError(byte[] p) { R r = new R(p); return new ErrorMsg(r.str(), r.str(), r.str()); }
}

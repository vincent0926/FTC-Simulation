import com.ftcsim.host.Protocol;
import com.ftcsim.host.Protocol.*;
import java.io.*;
import java.net.*;
import java.nio.file.*;
import java.util.*;

/** 用法：java -cp <classes> BridgeTest <golden.hex> <classesDir> [--write-golden] */
public class BridgeTest {
    static int failed = 0;
    static void check(String name, boolean ok, String detail) {
        System.out.println((ok ? "PASS " : "FAIL ") + name + (ok ? "" : "  -> " + detail));
        if (!ok) failed++;
    }
    static String hex(byte[] b) { StringBuilder s = new StringBuilder(); for (byte x : b) s.append(String.format("%02x", x)); return s.toString(); }

    static Map<String, byte[]> canonical() {
        Map<String, byte[]> m = new LinkedHashMap<>();
        m.put("HELLO", Protocol.frameBytes(Protocol.HELLO, Protocol.encodeHello()));
        GamepadBlock g1 = new GamepadBlock(true, 0, -1f, 0, 0, 0, 0, 0);
        m.put("TICK", Protocol.frameBytes(Protocol.TICK, Protocol.encodeTick(new Tick(1, 8333333L, g1, GamepadBlock.EMPTY,
            new double[4], new double[4], 0, 0, 0, 0, 12.5f))));
        m.put("MOTORS", Protocol.frameBytes(Protocol.MOTORS, Protocol.encodeMotors(new Motors(1, List.of(
            new MotorCmd(0.5f, 1, 0, false), new MotorCmd(-0.5f, 1, 0, false), new MotorCmd(0.25f, 1, 0, false), new MotorCmd(0f, 1, 0, false))))));
        m.put("HARDWARE", Protocol.frameBytes(Protocol.HARDWARE, Protocol.encodeHardware(List.of(
            new AuxDevice("intake", Protocol.AUX_MOTOR, 537.7, 312), new AuxDevice("compression", Protocol.AUX_SERVO, 0, 0)))));
        m.put("AUX_TICK", Protocol.frameBytes(Protocol.AUX_TICK, Protocol.encodeAuxTick(new AuxTick(1, new double[]{10, 0}, new double[]{-2.5, 0}))));
        m.put("COMPILE_RESULT", Protocol.frameBytes(Protocol.COMPILE_RESULT, Protocol.encodeCompileResult(new CompileResult(false,
            List.of(new Diagnostic("Bad.java", 10, 5, "型別錯誤")), List.of()))));
        return m;
    }

    public static void main(String[] a) throws Exception {
        Path golden = Path.of(a[0]);
        Map<String, byte[]> canon = canonical();
        if (a.length > 2 && a[2].equals("--write-golden")) {
            List<String> lines = new ArrayList<>();
            canon.forEach((k, v) -> lines.add(k + " " + hex(v)));
            Files.write(golden, lines);
            System.out.println("wrote " + golden);
            return;
        }

        // golden：與雙邊共用的檔案一致
        Map<String, String> g = new HashMap<>();
        for (String l : Files.readAllLines(golden)) { String[] p = l.split(" "); g.put(p[0], p[1]); }
        for (var e : canon.entrySet())
            check("Golden_" + e.getKey(), hex(e.getValue()).equals(g.get(e.getKey())), hex(e.getValue()) + " vs " + g.get(e.getKey()));

        // 來回
        Tick t0 = new Tick(7, 123456789L, new GamepadBlock(true, .1f, -.2f, .3f, -.4f, .5f, .6f, 0b101),
            GamepadBlock.EMPTY, new double[]{1, 2, 3, 4}, new double[]{5, 6, 7, 8}, .1f, .2f, .3f, .4f, 12.5f);
        Tick t1 = Protocol.decodeTick(Protocol.encodeTick(t0));
        check("Tick_RoundTrip", t1.tickIndex() == 7 && t1.simTimeNs() == 123456789L && t1.gamepad1().equals(t0.gamepad1())
            && Arrays.equals(t1.encoderTicks(), t0.encoderTicks()) && Arrays.equals(t1.encoderVel(), t0.encoderVel()) && t1.battery() == 12.5f, t1.toString());
        Motors m1 = Protocol.decodeMotors(Protocol.encodeMotors(new Motors(9, List.of(new MotorCmd(-1f, 2, 1, true)))));
        check("Motors_RoundTrip", m1.tickIndex() == 9 && m1.motors().get(0).equals(new MotorCmd(-1f, 2, 1, true)), m1.toString());
        List<AuxDevice> h1 = Protocol.decodeHardware(Protocol.encodeHardware(List.of(new AuxDevice("flywheel", 0, 28, 6000), new AuxDevice("compression", 1, 0, 0))));
        check("Hardware_RoundTrip", h1.size() == 2 && h1.get(0).equals(new AuxDevice("flywheel", 0, 28, 6000)) && h1.get(1).kind() == 1, h1.toString());
        AuxTick a1 = Protocol.decodeAuxTick(Protocol.encodeAuxTick(new AuxTick(5, new double[]{1, 2}, new double[]{3, 4})));
        check("AuxTick_RoundTrip", a1.tickIndex() == 5 && Arrays.equals(a1.ticks(), new double[]{1, 2}) && Arrays.equals(a1.vel(), new double[]{3, 4}), a1.toString());
        ErrorMsg e1 = Protocol.decodeError(Protocol.encodeError(new ErrorMsg("exception", "中文訊息", "at x.y(Z.java:1)")));
        check("Error_RoundTrip", e1.message().equals("中文訊息"), e1.toString());
        ErrorMsg big = Protocol.decodeError(Protocol.encodeError(new ErrorMsg("exception", "m", "x".repeat(100000))));
        check("LongString_Truncated", big.stackTrace().length() < 30000, "" + big.stackTrace().length());

        // 框架：過大、截斷
        byte[] huge = {(byte) 0xFF, (byte) 0xFF, (byte) 0xFF, 0x7F, 1};
        boolean threw = false;
        try { Protocol.readFrame(new ByteArrayInputStream(huge)); } catch (Protocol.ProtocolException ex) { threw = true; }
        check("Frame_TooLargeRejected", threw, "no exception");
        threw = false;
        try { Protocol.readFrame(new ByteArrayInputStream(new byte[]{5, 0, 0, 0, 1, 2})); } catch (EOFException ex) { threw = true; }
        check("Frame_TruncatedRejected", threw, "no exception");
        check("Frame_CleanEofIsNull", Protocol.readFrame(new ByteArrayInputStream(new byte[0])) == null, "");

        // Disconnect_JavaExits：真的啟動 Main，Unity 端（這裡的 ServerSocket）斷線，Java 必須自己結束
        try (ServerSocket ss = new ServerSocket(0, 1, InetAddress.getLoopbackAddress())) {
            Process p = new ProcessBuilder("java", "-cp", a[1], "com.ftcsim.host.Main", "--port", "" + ss.getLocalPort())
                .redirectErrorStream(true).redirectOutput(ProcessBuilder.Redirect.DISCARD).start();
            try {
                ss.setSoTimeout(15000);
                Socket s = ss.accept();
                InputStream in = s.getInputStream();
                Frame hello = Protocol.readFrame(in);
                check("Handshake_JavaSendsHello", hello != null && hello.type() == Protocol.HELLO && Protocol.decodeHello(hello.payload()) == 1, "" + hello);
                Protocol.writeFrame(s.getOutputStream(), Protocol.HELLO, Protocol.encodeHello());
                Thread.sleep(300);
                check("Java_StillRunningWhileConnected", p.isAlive(), "exited early");
                s.close();   // 模擬 Unity 關閉或崩潰
                boolean exited = p.waitFor(5, java.util.concurrent.TimeUnit.SECONDS);
                check("Disconnect_JavaExits", exited, "Java 程序沒有在 5 秒內結束");
            } finally { p.destroyForcibly(); }
        }

        // 版本不符：Java 應結束
        try (ServerSocket ss = new ServerSocket(0, 1, InetAddress.getLoopbackAddress())) {
            Process p = new ProcessBuilder("java", "-cp", a[1], "com.ftcsim.host.Main", "--port", "" + ss.getLocalPort())
                .redirectErrorStream(true).redirectOutput(ProcessBuilder.Redirect.DISCARD).start();
            try {
                ss.setSoTimeout(15000);
                Socket s = ss.accept();
                Protocol.readFrame(s.getInputStream());
                Protocol.writeFrame(s.getOutputStream(), Protocol.HELLO, new byte[]{99, 0});
                check("VersionMismatch_JavaExits", p.waitFor(5, java.util.concurrent.TimeUnit.SECONDS) && p.exitValue() != 0, "exit=" + (p.isAlive() ? "alive" : p.exitValue()));
            } finally { p.destroyForcibly(); }
        }
        System.exit(failed == 0 ? 0 : 1);
    }
}

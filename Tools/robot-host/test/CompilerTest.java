import com.ftcsim.host.Compiler;
import com.ftcsim.host.Protocol;
import com.ftcsim.host.Protocol.*;
import java.io.*;
import java.net.*;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.TimeUnit;

/** 用法：java -cp <test;classes> CompilerTest <classesDir> <sampleTeamCodeDir> <workDir> <lib>... （lib 名稱含 pedro 者視為 phase5） */
public class CompilerTest {
    static boolean awaitState(InputStream in, int want) throws Exception {
        for (int i = 0; i < 200; i++) {
            Frame f = Protocol.readFrame(in);
            if (f == null) return false;
            if (f.type() == Protocol.STATE && Protocol.decodeState(f.payload()) == want) return true;
        }
        return false;
    }

    static int failed = 0;
    static void check(String name, boolean ok, String detail) {
        System.out.println((ok ? "PASS " : "FAIL ") + name + (ok ? "" : "  -> " + detail));
        if (!ok) failed++;
    }

    public static void main(String[] a) throws Exception {
        String classes = a[0];
        Path samples = Path.of(a[1]), work = Path.of(a[2]);
        List<Path> libs = new ArrayList<>();
        for (int i = 3; i < a.length; i++) libs.add(Path.of(a[i]));

        // 1. 合法範例：編譯成功、列出 OpMode（排除 @Disabled）
        Compiler.Result ok = Compiler.compile(samples.resolve("good"), work.resolve("c1"), libs);
        check("Compile_SampleFtcLibOpMode_Succeeds", ok.ok() && ok.diagnostics().isEmpty(), ok.diagnostics().toString());
        List<OpModeInfo> ops = Compiler.listOpModes(work.resolve("c1"), libs);
        Map<String, OpModeInfo> byName = new HashMap<>();
        for (OpModeInfo o : ops) byName.put(o.name(), o);
        check("ListOpModes_FindsTeleOp", byName.containsKey("FTCLib 麥克納姆") && byName.get("FTCLib 麥克納姆").kind() == 0
            && byName.get("FTCLib 麥克納姆").group().equals("Sample"), ops.toString());
        check("ListOpModes_FindsLinear", byName.containsKey("Linear 麥克納姆"), ops.toString());
        OpModeInfo auto = byName.get("自動範例");
        check("ListOpModes_AutonomousWithPreselect", auto != null && auto.kind() == 1 && auto.preselectTeleOp().equals("FTCLib 麥克納姆"), "" + auto);
        check("ListOpModes_ExcludesDisabled", !byName.containsKey("被停用"), ops.toString());
        check("ListOpModes_ClassName", byName.containsKey("FTCLib 麥克納姆")
            && byName.get("FTCLib 麥克納姆").className().equals("org.firstinspires.ftc.teamcode.sample.FtcLibMecanumTeleOp"), ops.toString());

        // 2. 編譯錯誤：檔名、行號、訊息
        Compiler.Result bad = Compiler.compile(samples.resolve("bad-compile"), work.resolve("c2"), libs);
        Diagnostic d = bad.diagnostics().isEmpty() ? null : bad.diagnostics().get(0);
        check("CompileError_ReportsFileLineMessage", !bad.ok() && d != null && d.file().equals("BadCompile.java")
            && d.line() == 10 && d.col() > 0 && !d.message().isBlank(), bad.diagnostics().toString());

        // 3. 空資料夾
        Path empty = Files.createDirectories(work.resolve("empty"));
        Compiler.Result none = Compiler.compile(empty, work.resolve("c3"), libs);
        check("Compile_EmptyDir_Fails", !none.ok() && !none.diagnostics().isEmpty(), none.toString());

        // 4. 端到端：透過真的 Main 子程序與 socket
        List<String> cmd = new ArrayList<>(List.of("java", "-cp", classes, "com.ftcsim.host.Main", "--work", work.resolve("host").toString()));
        for (Path p : libs) { cmd.add(p.toString().contains("pedro") ? "--lib5" : "--lib"); cmd.add(p.toString()); }
        try (ServerSocket ss = new ServerSocket(0, 1, InetAddress.getLoopbackAddress())) {
            cmd.add("--port"); cmd.add("" + ss.getLocalPort());
            Process p = new ProcessBuilder(cmd).redirectErrorStream(true).redirectOutput(ProcessBuilder.Redirect.DISCARD).start();
            try {
                ss.setSoTimeout(15000);
                Socket s = ss.accept();
                s.setSoTimeout(60000);
                InputStream in = s.getInputStream();
                OutputStream out = s.getOutputStream();
                Protocol.readFrame(in);
                Protocol.writeFrame(out, Protocol.HELLO, Protocol.encodeHello());

                Protocol.writeFrame(out, Protocol.LIST_OPMODES, Protocol.encodeString(samples.resolve("good").toAbsolutePath().toString()));
                Frame f1 = Protocol.readFrame(in);
                CompileResult cr = f1.type() == Protocol.COMPILE_RESULT ? Protocol.decodeCompileResult(f1.payload()) : null;
                check("E2E_ListOpModes_CompileOk", cr != null && cr.ok(), "" + cr);
                check("E2E_ListOpModes_NoMissingSymbols", cr != null && cr.missing().isEmpty(), cr == null ? "" : cr.missing().toString());
                Frame f2 = Protocol.readFrame(in);
                List<OpModeInfo> l = f2.type() == Protocol.OPMODE_LIST ? Protocol.decodeOpModeList(f2.payload()) : List.of();
                check("E2E_ListOpModes_ReturnsList", l.size() == 3, l.toString());

                Protocol.writeFrame(out, Protocol.LIST_OPMODES, Protocol.encodeString(samples.resolve("bad-compile").toAbsolutePath().toString()));
                Frame f3 = Protocol.readFrame(in);
                CompileResult cr3 = f3.type() == Protocol.COMPILE_RESULT ? Protocol.decodeCompileResult(f3.payload()) : null;
                check("E2E_CompileError_Reported", cr3 != null && !cr3.ok() && cr3.diagnostics().get(0).line() == 10, "" + cr3);

                Protocol.writeFrame(out, Protocol.LIST_OPMODES, Protocol.encodeString(work.resolve("no-such-dir").toString()));
                Frame f4 = Protocol.readFrame(in);
                CompileResult cr4 = f4.type() == Protocol.COMPILE_RESULT ? Protocol.decodeCompileResult(f4.payload()) : null;
                check("E2E_MissingDir_Reported", cr4 != null && !cr4.ok(), "" + cr4);

                // 每個 OpMode 分開掃：只有走到團隊函式庫 LedHelper（內含 LED）的 OpMode 被標記
                String mixed = System.getProperty("mixedDir");
                if (mixed != null) {
                    Protocol.writeFrame(out, Protocol.LIST_OPMODES, Protocol.encodeString(mixed));
                    Frame f5 = Protocol.readFrame(in);
                    CompileResult cr5 = f5.type() == Protocol.COMPILE_RESULT ? Protocol.decodeCompileResult(f5.payload()) : null;
                    check("E2E_Mixed_CompileOk", cr5 != null && cr5.ok(), "" + cr5);
                    Set<String> from = new HashSet<>();
                    if (cr5 != null) for (MissingSymbol m : cr5.missing()) from.add(m.fromClass());
                    check("E2E_PerOpModeScan_OnlyBlocksReachingOpMode", from.equals(Set.of("mixed.UsesLed")), from.toString());
                    check("E2E_PerOpModeScan_ReportsLed", cr5 != null && cr5.missing().stream()
                        .anyMatch(m -> m.owner().equals("com/qualcomm/robotcore/hardware/LED") && m.reason().equals("notImplemented")), "" + cr5);
                    Protocol.readFrame(in);   // OPMODE_LIST
                }

                // 真的 Main 子程序跑生命週期：LIST → INIT → START → TICK → MOTORS → STOP
                Protocol.writeFrame(out, Protocol.LIST_OPMODES, Protocol.encodeString(samples.resolve("good").toAbsolutePath().toString()));
                Protocol.readFrame(in); Protocol.readFrame(in);   // COMPILE_RESULT、OPMODE_LIST
                Protocol.writeFrame(out, Protocol.INIT, Protocol.encodeString("org.firstinspires.ftc.teamcode.sample.LinearMecanumTeleOp"));
                check("E2E_Init_ReachesInited", awaitState(in, 1), "");
                Protocol.writeFrame(out, Protocol.START, new byte[0]);
                check("E2E_Start_ReachesRunning", awaitState(in, 2), "");
                Protocol.Motors mm = null;
                int telemetryFrames = 0;
                for (long i = 0; i < 40 && mm == null; i++) {
                    Protocol.GamepadBlock g = new Protocol.GamepadBlock(true, 0, -1f, 0, 0, 0, 0, 0);
                    Protocol.writeFrame(out, Protocol.TICK, Protocol.encodeTick(new Protocol.Tick(i, i * 8_333_333L, g,
                        Protocol.GamepadBlock.EMPTY, new double[4], new double[4], 0, 0, 0, 0, 12.5f)));
                    for (Frame f; (f = Protocol.readFrame(in)) != null; ) {   // 每個 TICK 一定會回一個 MOTORS，中間可能夾 TELEMETRY
                        if (f.type() == Protocol.TELEMETRY) telemetryFrames++;
                        if (f.type() == Protocol.MOTORS) { Protocol.Motors m = Protocol.decodeMotors(f.payload()); if (m.motors().get(0).power() != 0) mm = m; break; }
                    }
                }
                check("E2E_Tick_DrivesMotors", mm != null && mm.motors().get(0).power() == 1f && mm.motors().get(1).power() == -1f
                    && mm.motors().get(2).power() == 1f && mm.motors().get(3).power() == -1f, String.valueOf(mm));
                check("E2E_Tick_TelemetryArrives", telemetryFrames > 0, "" + telemetryFrames);
                Protocol.writeFrame(out, Protocol.STOP, new byte[0]);
                boolean stopped = false;
                for (int i = 0; i < 200 && !stopped; i++) {
                    Protocol.Frame f = Protocol.readFrame(in);
                    if (f.type() == Protocol.STATE && Protocol.decodeState(f.payload()) == 3) stopped = true;
                    else if (f.type() == Protocol.MOTORS) { /* 忽略 */ }
                }
                check("E2E_Stop_ReachesStopped", stopped, "");

                Protocol.writeFrame(out, Protocol.SHUTDOWN, new byte[0]);
                check("E2E_Shutdown_Exits", p.waitFor(5, TimeUnit.SECONDS), "still alive");
            } finally { p.destroyForcibly(); }
        }
        System.exit(failed == 0 ? 0 : 1);
    }
}

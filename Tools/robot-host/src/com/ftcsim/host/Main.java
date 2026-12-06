package com.ftcsim.host;

import java.io.IOException;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Set;

/**
 * 機器人程序進入點（模擬 Control Hub）。
 * 用法：java -cp robot-host Main --port N --lib fake-sdk.jar --lib ftclib.jar [--lib5 pedro.jar ...] [--work dir]
 *   --lib  ：編譯與執行 TeamCode 的 classpath（假 SDK 必須放第一個）
 *   --lib5 ：同上，但其中缺少的符號歸類為「Phase 5 實作」（Pedro 等）
 * 連線中斷時自行結束，Unity 關閉或崩潰時不會留下孤兒程序。
 */
public final class Main {
    final Bridge bridge;
    final List<Path> libs = new ArrayList<>();
    final Set<Path> phase5Libs = new HashSet<>();
    final Path work;
    private OpModeRunner runner;

    Main(Bridge bridge, Path work) { this.bridge = bridge; this.work = work; }

    /** INIT 時才建立：classpath＝假 SDK 與函式庫（--lib 順序）＋剛編好的 TeamCode classes。 */
    private synchronized OpModeRunner runner() {
        if (runner == null) {
            List<Path> cp = new ArrayList<>(libs);
            cp.add(classesDir());
            runner = new OpModeRunner(this::send, cp);
        }
        return runner;
    }

    public static void main(String[] args) throws IOException {
        int port = -1;
        List<Path> libs = new ArrayList<>(), libs5 = new ArrayList<>();
        Path work = Path.of(System.getProperty("java.io.tmpdir"), "ftcsim-teamcode");
        for (int i = 0; i < args.length - 1; i++) {
            switch (args[i]) {
                case "--port" -> port = Integer.parseInt(args[++i]);
                case "--lib" -> libs.add(Path.of(args[++i]));
                case "--lib5" -> libs5.add(Path.of(args[++i]));
                case "--work" -> work = Path.of(args[++i]);
                default -> { }
            }
        }
        if (port <= 0) {
            System.err.println("用法：Main --port <n> --lib <jar> ...");
            System.exit(2);
        }
        Bridge bridge;
        try {
            bridge = Bridge.connect(port);
        } catch (IOException e) {
            System.err.println("連線失敗：" + e.getMessage());
            System.exit(3);
            return;
        }
        Main m = new Main(bridge, work);
        m.libs.addAll(libs);
        m.libs.addAll(libs5);
        m.phase5Libs.addAll(libs5);
        bridge.run(m::handle);
        System.exit(0);
    }

    void handle(Protocol.Frame f) {
        try {
            switch (f.type()) {
                case Protocol.SHUTDOWN -> { if (runner != null) runner.shutdown(); bridge.close(); }
                case Protocol.HARDWARE -> AuxHardware.devices = Protocol.decodeHardware(f.payload());
                case Protocol.AUX_TICK -> AuxHardware.latest = Protocol.decodeAuxTick(f.payload());
                case Protocol.INIT -> runner().init(Protocol.decodeString(f.payload()));
                case Protocol.START -> runner().start();
                case Protocol.STOP -> runner().stop();
                case Protocol.TICK -> {
                    Protocol.Tick t = Protocol.decodeTick(f.payload());
                    send(Protocol.MOTORS, Protocol.encodeMotors(runner().onTick(t)));
                }
                case Protocol.LIST_OPMODES -> listOpModes(Path.of(Protocol.decodeString(f.payload())));
                default -> { }
            }
        } catch (Throwable t) {
            sendError("internal", t);
        }
    }

    Path classesDir() { return work.resolve("classes"); }

    /** 編譯 → 掃描缺少符號 → 回傳 COMPILE_RESULT；成功時再送 OPMODE_LIST。 */
    void listOpModes(Path teamCodeDir) throws IOException {
        if (!Files.isDirectory(teamCodeDir)) {
            send(Protocol.COMPILE_RESULT, Protocol.encodeCompileResult(new Protocol.CompileResult(false,
                List.of(new Protocol.Diagnostic(teamCodeDir.toString(), 0, 0, "找不到資料夾")), List.of())));
            return;
        }
        Compiler.Result r = Compiler.compile(teamCodeDir, classesDir(), libs);
        if (!r.ok()) {
            send(Protocol.COMPILE_RESULT, Protocol.encodeCompileResult(new Protocol.CompileResult(false, r.diagnostics(), List.of())));
            return;
        }
        List<Protocol.OpModeInfo> opModes = Compiler.listOpModes(classesDir(), libs);
        send(Protocol.COMPILE_RESULT, Protocol.encodeCompileResult(new Protocol.CompileResult(true, List.of(), scan(opModes))));
        send(Protocol.OPMODE_LIST, Protocol.encodeOpModeList(opModes));
    }

    /** 從每個 OpMode 出發只掃可達的部分（按 INIT 之前就知道缺什麼）。 */
    List<Protocol.MissingSymbol> scan(List<Protocol.OpModeInfo> opModes) throws IOException {
        Scanner s = new Scanner();
        s.add(classesDir(), false);
        for (Path p : libs) s.add(p, phase5Libs.contains(p));
        s.phase5Prefix("com/qualcomm/hardware/gobilda/")
         .phase5Prefix("com/qualcomm/hardware/digitalchickenlabs/")
         .phase5Prefix("com/qualcomm/hardware/sparkfun/")
         .phase5Prefix("com/qualcomm/hardware/lynx/")
         .phase5Prefix("org/firstinspires/ftc/vision/");
        // 每個 OpMode 分開掃，fromClass 填 OpMode 本身（protocol.md §6），Unity 才能只擋住真的會失敗的那幾個
        List<Protocol.MissingSymbol> out = new ArrayList<>();
        for (Protocol.OpModeInfo o : opModes) {
            Set<String> seen = new HashSet<>();
            for (Scanner.Missing m : s.scan(Set.of(o.className().replace('.', '/'))))
                if (seen.add(m.owner() + "#" + m.member()))
                    out.add(new Protocol.MissingSymbol(o.className(), m.owner(), m.member(), m.reason()));
        }
        return out;
    }

    void send(int type, byte[] payload) {
        try { bridge.send(type, payload); } catch (IOException e) { bridge.close(); }
    }

    void sendError(String kind, Throwable t) {
        java.io.StringWriter sw = new java.io.StringWriter();
        t.printStackTrace(new java.io.PrintWriter(sw));
        send(Protocol.ERROR, Protocol.encodeError(new Protocol.ErrorMsg(kind, String.valueOf(t), sw.toString())));
    }
}

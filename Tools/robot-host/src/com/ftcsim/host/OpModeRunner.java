package com.ftcsim.host;

import java.net.MalformedURLException;
import java.net.URL;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.List;

/**
 * OpMode 生命週期（INIT / START / STOP）與每個 TICK 的處理。不依賴 socket：訊息從 {@link Outbox} 送出，測試可直接餵。
 *
 * STOP：設旗標＋中斷 OpMode 執行緒 → 最多等 {@link #stopTimeoutMs} → 還沒結束就放棄該執行緒（JDK 20 起
 * Thread.stop() 已不能用，純計算死迴圈無法強制結束）。被放棄的執行緒是 daemon，之後不能再影響新的工作階段
 * （SimClock 擁有者檢查＋事件世代檢查＋馬達快照只看目前的 Session）。
 */
public final class OpModeRunner {
    /** 送出訊息（thread-safe）。 */
    public interface Outbox { void send(int type, byte[] payload); }

    public static final String SESSION_CLASS = "com.ftcsim.sdk.SimSession";
    public static final int MOTOR_COUNT = 4;

    public volatile long stopTimeoutMs = 1000;

    private final Outbox out;
    private final List<Path> classpath;
    private final Object lock = new Object();
    private volatile Session session;
    private volatile SimLoader loader;
    private volatile long generation = 0;
    private volatile int state = 0;

    /** @param classpath 假 SDK、函式庫、TeamCode classes（假 SDK 放最前面）。 */
    public OpModeRunner(Outbox out, List<Path> classpath) {
        this.out = out;
        this.classpath = List.copyOf(classpath);
    }

    public int state() { return state; }

    private final class Events implements SessionEvents {
        final long gen;
        Events(long gen) { this.gen = gen; }

        @Override public void state(int s) { setState(gen, s); }

        @Override public void error(String kind, String message, String stackTrace) {
            if (gen != generation) return;
            out.send(Protocol.ERROR, Protocol.encodeError(new Protocol.ErrorMsg(kind, message, stackTrace)));
        }

        @Override public void telemetry(String text) {
            if (gen != generation) return;
            out.send(Protocol.TELEMETRY, Protocol.encodeString(text));
        }
    }

    private synchronized void setState(long gen, int s) {
        if (gen != generation || state == s) return;
        state = s;
        out.send(Protocol.STATE, Protocol.encodeState(s));
    }

    /** INIT：用全新的 ClassLoader 載入 OpMode 並開始執行 init。失敗送 ERROR 並進入 ERROR 狀態。 */
    public void init(String className) {
        synchronized (lock) {
            retireCurrent();
            long gen = ++generation;
            synchronized (this) { state = 0; }
            try {
                URL[] urls = new URL[classpath.size()];
                for (int i = 0; i < urls.length; i++) urls[i] = classpath.get(i).toUri().toURL();
                SimLoader l = new SimLoader(urls, OpModeRunner.class.getClassLoader());
                Class<?> c = Class.forName(SESSION_CLASS, true, l);
                Session s = (Session) c.getConstructor(String.class, SessionEvents.class).newInstance(className, new Events(gen));
                loader = l;
                session = s;
                s.begin();
            } catch (Throwable t) {
                session = null;
                Throwable r = t instanceof java.lang.reflect.InvocationTargetException ite && ite.getCause() != null ? ite.getCause() : t;
                java.io.StringWriter sw = new java.io.StringWriter();
                r.printStackTrace(new java.io.PrintWriter(sw));
                out.send(Protocol.ERROR, Protocol.encodeError(new Protocol.ErrorMsg("internal", String.valueOf(r), sw.toString())));
                setState(gen, 4);
            }
        }
    }

    /** START：只在 INITED 有效。 */
    public void start() {
        Session s = session;
        if (s != null && state == 1) s.start();
    }

    /** STOP：立刻回傳，結果以 STATE=STOPPED 通知（逾時放棄時另有 ERROR kind=stuck）。 */
    public void stop() {
        final Session s = session;
        final long gen = generation;
        if (s == null || s.isFinished()) return;
        s.requestStop();
        Thread t = new Thread(() -> {
            if (!s.awaitFinished(stopTimeoutMs)) {
                s.abandon();
                if (gen == generation) {
                    out.send(Protocol.ERROR, Protocol.encodeError(new Protocol.ErrorMsg("stuck",
                        "OpMode 在 STOP 後 " + stopTimeoutMs + " ms 仍未結束（可能有不檢查 opModeIsActive() 的死迴圈），已放棄該執行緒",
                        "")));
                    setState(gen, 3);
                }
            }
        }, "opmode-stop-watch");
        t.setDaemon(true);
        t.start();
    }

    /** 結束目前的工作階段（INIT 重來、關閉程序時）。同步等待，逾時放棄。 */
    private void retireCurrent() {
        Session s = session;
        SimLoader l = loader;
        session = null; loader = null;
        if (s == null) return;
        if (!s.isFinished()) {
            s.requestStop();
            if (!s.awaitFinished(stopTimeoutMs)) { s.abandon(); return; }   // 殭屍還在用 loader，不能關
        }
        try { if (l != null) l.close(); } catch (java.io.IOException ignored) {}
    }

    public void shutdown() { synchronized (lock) { retireCurrent(); } }

    /** 處理一個 TICK：回傳要送給 Unity 的 MOTORS。沒有執行中的 OpMode、已結束或例外時，馬達功率一律為 0。 */
    public Protocol.Motors onTick(Protocol.Tick t) {
        Session s = session;
        if (s == null || s.isFinished()) return zeros(t.tickIndex());
        s.onTick(t);
        if (s.isFinished()) return zeros(t.tickIndex());
        return s.motors(t.tickIndex());
    }

    static Protocol.Motors zeros(long tickIndex) {
        List<Protocol.MotorCmd> l = new ArrayList<>();
        for (int i = 0; i < MOTOR_COUNT; i++) l.add(new Protocol.MotorCmd(0f, 0, 0, false));
        return new Protocol.Motors(tickIndex, l);
    }
}

package com.ftcsim.host;

import java.io.BufferedInputStream;
import java.io.BufferedOutputStream;
import java.io.Closeable;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.InetAddress;
import java.net.Socket;
import java.util.function.Consumer;

/** Java 端的連線：連到 Unity（server）、HELLO 交握、框架收送。送出為 thread-safe。 */
public final class Bridge implements Closeable {
    private final InputStream in;
    private final OutputStream out;
    private final Closeable underlying;
    private volatile boolean closed;

    public Bridge(InputStream in, OutputStream out, Closeable underlying) {
        this.in = in; this.out = out; this.underlying = underlying;
    }

    /** 連到 127.0.0.1:port 並完成 HELLO 交握。 */
    public static Bridge connect(int port) throws IOException {
        Socket s = new Socket(InetAddress.getLoopbackAddress(), port);
        s.setTcpNoDelay(true);
        Bridge b = new Bridge(new BufferedInputStream(s.getInputStream()), new BufferedOutputStream(s.getOutputStream()), s);
        b.handshake();
        return b;
    }

    /** 送 HELLO、等對方 HELLO；版本不同丟例外。 */
    public void handshake() throws IOException {
        send(Protocol.HELLO, Protocol.encodeHello());
        Protocol.Frame f = Protocol.readFrame(in);
        if (f == null || f.type() != Protocol.HELLO) throw new Protocol.ProtocolException("handshake: 沒收到 HELLO");
        int v = Protocol.decodeHello(f.payload());
        if (v != Protocol.VERSION) throw new Protocol.ProtocolException("協定版本不符：Unity=" + v + "，Java=" + Protocol.VERSION);
    }

    public synchronized void send(int type, byte[] payload) throws IOException {
        if (closed) throw new IOException("bridge closed");
        Protocol.writeFrame(out, type, payload);
    }

    /** 阻塞讀下一個框架；對方關閉連線回傳 null。 */
    public Protocol.Frame next() throws IOException { return Protocol.readFrame(in); }

    /**
     * 一路讀到連線結束（對方關閉、讀取錯誤）才返回。呼叫端返回後應結束程序，避免孤兒程序。
     * handler 在讀取執行緒上執行，不可長時間阻塞。
     */
    public void run(Consumer<Protocol.Frame> handler) {
        try {
            for (Protocol.Frame f; (f = next()) != null; ) handler.accept(f);
        } catch (IOException ignored) {
            // 連線中斷視同結束
        } finally {
            close();
        }
    }

    @Override
    public void close() {
        closed = true;
        try { underlying.close(); } catch (IOException ignored) {}
    }

    public boolean isClosed() { return closed; }
}

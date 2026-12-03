package com.ftcsim.host;

/**
 * 模擬時間：Unity 模擬時間為唯一時鐘（docs/spec/protocol.md §2）。
 * 假 SDK 的 ElapsedTime / getRuntime() / sleep() 都讀這裡，不使用 System.nanoTime()。
 * 由橋接層在收到每個 TICK 時呼叫 advance()。
 */
public final class SimClock {
    private static volatile long nowNs = 0;
    private static final Object LOCK = new Object();

    private SimClock() {}

    public static long nanoTime() { return nowNs; }

    /** 橋接層：收到 TICK 後設定模擬時間（ns），並喚醒等待下一個 tick 的 OpMode 執行緒。 */
    public static void advance(long simTimeNs) {
        synchronized (LOCK) {
            nowNs = simTimeNs;
            LOCK.notifyAll();
        }
    }

    /** INIT 時歸零。 */
    public static void reset() { advance(0); }

    /** 阻塞到模擬時間超過 untilNs；被中斷時丟 InterruptedException。 */
    public static void awaitAtLeast(long untilNs) throws InterruptedException {
        synchronized (LOCK) {
            while (nowNs < untilNs) LOCK.wait();
        }
    }

    /** 阻塞到下一個 tick（時間比呼叫當下大）。 */
    public static void awaitNextTick() throws InterruptedException {
        synchronized (LOCK) {
            long start = nowNs;
            while (nowNs == start) LOCK.wait();
        }
    }
}

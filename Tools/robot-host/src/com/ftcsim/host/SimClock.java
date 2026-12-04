package com.ftcsim.host;

import java.util.function.BooleanSupplier;

/**
 * 模擬時間：Unity 模擬時間為唯一時鐘（docs/spec/protocol.md §2）。
 * 假 SDK 的 ElapsedTime / getRuntime() / sleep() 都讀這裡，不使用 System.nanoTime()。
 *
 * 這個類別屬於 host（以及假 SDK 編譯用的共用來源），執行時永遠只有一份：
 * {@link SimLoader} 對 com.ftcsim.host.* 一律委派給 parent，所以每次 INIT 新建的 ClassLoader 也共用這份時鐘。
 *
 * 「停駐」：OpMode 執行緒在 awaitNextTick / awaitAtLeast 等待時，代表它已把這個 tick 的工作做完。
 * host 用 {@link #advanceAndWait} 推進時間後等 OpMode 停駐，才取馬達快照送出 MOTORS。
 */
public final class SimClock {
    private static volatile long nowNs = 0;
    private static final Object LOCK = new Object();
    private static long gen = 0;          // 每次推進 +1（單調遞增，不重設）
    private static long parkedGen = -1;   // OpMode 執行緒最後一次停駐時看到的 gen
    private static Thread owner = null;   // null＝不限制；否則只有這條執行緒可以等待

    /** 殭屍執行緒（已被放棄的 OpMode 執行緒）呼叫等待時丟出，讓它自己跳出去。 */
    public static final class ZombieError extends Error {
        public ZombieError() { super("OpMode 執行緒已被模擬器放棄", null, false, false); }
    }

    private static final Thread NOBODY = new Thread(() -> { }, "no-owner");

    private SimClock() {}

    public static long nanoTime() { return nowNs; }

    /** 只有 owner 執行緒可以等待；其他（殭屍）執行緒一律 ZombieError。 */
    public static void bindOwner(Thread t) { synchronized (LOCK) { owner = t; LOCK.notifyAll(); } }

    /** 沒有任何 OpMode：所有等待都視為殭屍。只有 owner 仍是 {@code expected} 時才解除（避免舊工作階段解掉新工作階段的綁定）。 */
    public static void unbindOwner(Thread expected) {
        synchronized (LOCK) { if (owner == expected) { owner = NOBODY; LOCK.notifyAll(); } }
    }

    private static void checkOwner() {
        if (owner != null && owner != Thread.currentThread()) throw new ZombieError();
    }

    /** 橋接層：收到 TICK 後設定模擬時間（ns），並喚醒等待下一個 tick 的 OpMode 執行緒（不等它停駐）。 */
    public static void advance(long simTimeNs) {
        synchronized (LOCK) { nowNs = simTimeNs; gen++; LOCK.notifyAll(); }
    }

    /**
     * 推進時間後，等 OpMode 執行緒停駐（或 {@code finished} 為真、或牆鐘逾時）。
     * @return 是否在逾時前完成
     */
    public static boolean advanceAndWait(long simTimeNs, long timeoutMs, BooleanSupplier finished) {
        synchronized (LOCK) {
            nowNs = simTimeNs; gen++;
            long target = gen;
            LOCK.notifyAll();
            long deadline = System.nanoTime() + timeoutMs * 1_000_000L;
            try {
                while (parkedGen < target && !finished.getAsBoolean()) {
                    long rem = deadline - System.nanoTime();
                    if (rem <= 0) return false;
                    LOCK.wait(rem / 1_000_000L, (int) (rem % 1_000_000L));
                }
            } catch (InterruptedException e) {
                Thread.currentThread().interrupt();
                return false;
            }
            return true;
        }
    }

    /** 叫醒所有等待者（OpMode 執行緒結束時，讓 host 的 advanceAndWait 重新檢查 finished）。 */
    public static void poke() { synchronized (LOCK) { LOCK.notifyAll(); } }

    /** INIT 時歸零。 */
    public static void reset() { synchronized (LOCK) { nowNs = 0; gen++; parkedGen = -1; LOCK.notifyAll(); } }

    /** 阻塞到模擬時間達到 untilNs；被中斷時丟 InterruptedException。 */
    public static void awaitAtLeast(long untilNs) throws InterruptedException {
        synchronized (LOCK) {
            checkOwner();
            while (nowNs < untilNs) {
                parkedGen = gen; LOCK.notifyAll();
                long g = gen;
                while (gen == g) { LOCK.wait(); checkOwner(); }
            }
        }
    }

    /** 阻塞到下一個 tick。 */
    public static void awaitNextTick() throws InterruptedException {
        synchronized (LOCK) {
            checkOwner();
            parkedGen = gen; LOCK.notifyAll();
            long g = gen;
            while (gen == g) { LOCK.wait(); checkOwner(); }
        }
    }
}

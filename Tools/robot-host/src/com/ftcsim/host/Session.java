package com.ftcsim.host;

/**
 * 一次 INIT 到 STOP 的 OpMode 工作階段。實作在假 SDK 裡（com.ftcsim.sdk.SimSession），
 * 由 {@link OpModeRunner} 以反射建立；host 只透過這個介面與它互動，不直接引用任何 SDK 型別，
 * 這樣每次 INIT 換新的 ClassLoader 時，SDK 與 TeamCode 的 static 狀態才會真的重來。
 * 這個介面與 {@link SessionEvents}、{@link SimClock}、{@link Protocol} 屬於「共用型別」（com.ftcsim.host.*）。
 */
public interface Session {
    /** 開始（建立 OpMode 執行緒，執行 init）。不阻塞。 */
    void begin();
    /** START：OpMode 之後的第一輪會先呼叫 start()。 */
    void start();
    /** 設停止旗標並中斷 OpMode 執行緒。不阻塞。 */
    void requestStop();
    /** 等 OpMode 執行緒結束（牆鐘毫秒）。 */
    boolean awaitFinished(long wallMs);
    /** 放棄仍在跑的執行緒（無法強制結束時）：之後它的任何輸出與等待都被忽略。 */
    void abandon();
    boolean isFinished();
    /** 套用 TICK 的輸入、推進模擬時間，並等 OpMode 停駐（或逾時）。 */
    void onTick(Protocol.Tick tick);
    /** 目前的馬達指令快照（已套用 Direction）。 */
    Protocol.Motors motors(long tickIndex);
}

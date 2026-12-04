package com.ftcsim.host;

/** Session → host 的回報。可能在 OpMode 執行緒上被呼叫。 */
public interface SessionEvents {
    /** 狀態值同 protocol.md §3 的 STATE：0 IDLE、1 INITED、2 RUNNING、3 STOPPED、4 ERROR。 */
    void state(int state);
    void error(String kind, String message, String stackTrace);
    void telemetry(String text);
}

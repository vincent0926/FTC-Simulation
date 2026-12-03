package android.util;

/** android.util.Log 最小替身：印到 stderr（模擬器會收進 log）。 */
public final class Log {
    public static final int VERBOSE = 2, DEBUG = 3, INFO = 4, WARN = 5, ERROR = 6, ASSERT = 7;
    private Log() {}

    public static int println(int priority, String tag, String msg) {
        System.err.println("[" + priority + "/" + tag + "] " + msg);
        return 0;
    }
    public static int v(String tag, String msg) { return println(VERBOSE, tag, msg); }
    public static int d(String tag, String msg) { return println(DEBUG, tag, msg); }
    public static int i(String tag, String msg) { return println(INFO, tag, msg); }
    public static int w(String tag, String msg) { return println(WARN, tag, msg); }
    public static int e(String tag, String msg) { return println(ERROR, tag, msg); }
}

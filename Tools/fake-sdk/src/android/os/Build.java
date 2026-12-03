package android.os;

/** android.os.Build 最小替身（FTCLib 讀 VERSION.SDK_INT）。模擬 Control Hub 的 Android 版本。 */
public class Build {
    public static class VERSION {
        public static final int SDK_INT = 30;   // Control Hub = Android 11
    }
    public static class VERSION_CODES {
        public static final int LOLLIPOP = 21, M = 23, N = 24, O = 26, P = 28, Q = 29, R = 30;
    }
}

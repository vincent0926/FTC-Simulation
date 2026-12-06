package com.ftcsim.host;

import java.util.List;

/**
 * 階段 3：機器人設定檔帶來的額外裝置（吸球／飛輪／送球馬達、壓縮量伺服…）與最新的編碼器讀數。
 * 屬於共用型別（com.ftcsim.host.*）：Main 收到 HARDWARE / AUX_TICK 就寫入，假 SDK 的 SimSession 讀取。
 * 沒收到 HARDWARE 時為空 = 只有內建車的四顆底盤馬達（階段 2 的行為）。
 */
public final class AuxHardware {
    private AuxHardware() {}

    public static volatile List<Protocol.AuxDevice> devices = List.of();
    public static volatile Protocol.AuxTick latest = null;
}

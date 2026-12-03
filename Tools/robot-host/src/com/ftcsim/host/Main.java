package com.ftcsim.host;

import java.io.IOException;

/**
 * 機器人程序進入點（模擬 Control Hub）。用法：java -cp ... com.ftcsim.host.Main --port N
 * 連線中斷時自行結束，Unity 關閉或崩潰時不會留下孤兒程序。
 */
public final class Main {
    public static void main(String[] args) {
        int port = -1;
        for (int i = 0; i < args.length - 1; i++) if (args[i].equals("--port")) port = Integer.parseInt(args[i + 1]);
        if (port <= 0) {
            System.err.println("用法：Main --port <n>");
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
        bridge.run(f -> {
            if (f.type() == Protocol.SHUTDOWN) bridge.close();
            // 其餘訊息（LIST_OPMODES / INIT / START / STOP / TICK）於 Task 4、5 接上
        });
        System.exit(0);
    }
}

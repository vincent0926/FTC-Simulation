package org.firstinspires.ftc.teamcode.test;

import java.util.List;

/** 測試用：寫進 JVM 共用的 System properties（跨 ClassLoader 都看得到），測試程式再讀出來比對。 */
public final class Log {
    @SuppressWarnings("unchecked")
    public static void add(String s) { ((List<String>) System.getProperties().get("ftcsim.log")).add(s); }
}

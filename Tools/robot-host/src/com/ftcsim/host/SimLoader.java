package com.ftcsim.host;

import java.net.URL;
import java.net.URLClassLoader;

/**
 * 每次 INIT 新建的 ClassLoader：假 SDK、FTCLib 等函式庫與 TeamCode 都在這裡面，child-first。
 * 只有 java.* 等 JDK 類別與 com.ftcsim.host.*（共用型別、SimClock）委派給 parent，
 * 所以 FTCLib 的 CommandScheduler 之類 static 單例、TeamCode 的 static 欄位，每次 INIT 都是全新的。
 */
final class SimLoader extends URLClassLoader {
    SimLoader(URL[] urls, ClassLoader parent) { super(urls, parent); }

    static boolean isShared(String n) {
        return n.startsWith("java.") || n.startsWith("javax.") || n.startsWith("jdk.") || n.startsWith("sun.")
            || n.startsWith("com.ftcsim.host.");
    }

    @Override
    protected Class<?> loadClass(String name, boolean resolve) throws ClassNotFoundException {
        synchronized (getClassLoadingLock(name)) {
            Class<?> c = findLoadedClass(name);
            if (c == null) {
                if (isShared(name)) {
                    c = getParent().loadClass(name);
                } else {
                    try { c = findClass(name); }
                    catch (ClassNotFoundException e) { c = getParent().loadClass(name); }
                }
            }
            if (resolve) resolveClass(c);
            return c;
        }
    }
}

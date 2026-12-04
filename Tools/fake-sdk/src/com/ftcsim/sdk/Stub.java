package com.ftcsim.sdk;

import java.lang.reflect.InvocationHandler;
import java.lang.reflect.Method;
import java.lang.reflect.Proxy;

/** 以動態代理實作 SDK 介面：只處理用得到的方法，其餘回傳預設值（0 / false / null），避免手寫幾十個空方法。 */
final class Stub {
    private Stub() {}

    interface Handler { Object handle(Object proxy, Method m, Object[] a) throws Throwable; }

    static <T> T proxy(Class<T> iface, Handler h) { return proxy(iface, h, new Class<?>[]{iface}); }

    /** 同一個代理實作多個介面（內建 IMU 同時是新版 IMU 與舊版 BNO055IMU）。 */
    @SuppressWarnings("unchecked")
    static <T> T proxy(Class<T> iface, Handler h, Class<?>[] ifaces) {
        InvocationHandler ih = (p, m, a) -> {
            if (m.getDeclaringClass() == Object.class) {
                return switch (m.getName()) {
                    case "equals" -> p == a[0];
                    case "hashCode" -> System.identityHashCode(p);
                    default -> iface.getSimpleName() + "@sim";
                };
            }
            Object r = h.handle(p, m, a == null ? new Object[0] : a);
            return r == NOT_HANDLED ? defaultValue(m.getReturnType()) : r;
        };
        return (T) Proxy.newProxyInstance(iface.getClassLoader(), ifaces, ih);
    }

    static final Object NOT_HANDLED = new Object();

    static Object defaultValue(Class<?> t) {
        if (!t.isPrimitive() || t == void.class) return null;
        if (t == boolean.class) return false;
        if (t == int.class) return 0;
        if (t == long.class) return 0L;
        if (t == double.class) return 0.0;
        if (t == float.class) return 0f;
        if (t == short.class) return (short) 0;
        if (t == byte.class) return (byte) 0;
        return (char) 0;
    }
}

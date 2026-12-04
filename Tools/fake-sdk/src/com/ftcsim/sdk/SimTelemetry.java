package com.ftcsim.sdk;

import org.firstinspires.ftc.robotcore.external.Func;
import org.firstinspires.ftc.robotcore.external.Telemetry;

import java.lang.reflect.Method;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;
import java.util.function.Consumer;

/** Telemetry 實作：update() 時把所有項目排成文字，交給 Consumer（SimSession → TELEMETRY 訊息）。 */
final class SimTelemetry {
    private final Consumer<String> sink;
    private final List<Object> entries = new ArrayList<>();   // Entry 或 LineEntry
    private final List<String> logLines = new ArrayList<>();
    private boolean autoClear = true;
    private String itemSeparator = " | ", captionValueSeparator = " : ";
    private int msInterval = 250;
    final Telemetry device;

    SimTelemetry(Consumer<String> sink) {
        this.sink = sink;
        device = Stub.proxy(Telemetry.class, this::handle);
    }

    private static final class Entry {
        String caption; Object value; boolean retained;
        Telemetry.Item item;
        String text() {
            Object v = value instanceof Func<?> f ? f.value() : value;
            return String.valueOf(v);
        }
    }

    private static final class LineEntry { String caption; final List<Entry> items = new ArrayList<>(); }

    private Object handle(Object proxy, Method m, Object[] a) {
        switch (m.getName()) {
            case "addData": return add(entries, a);
            case "addLine": {
                LineEntry l = new LineEntry();
                l.caption = a.length > 0 ? String.valueOf(a[0]) : "";
                entries.add(l);
                return Stub.proxy(Telemetry.Line.class, (p, mm, aa) -> {
                    if (mm.getName().equals("addData")) return add(l.items, aa);
                    return Stub.NOT_HANDLED;
                });
            }
            case "removeItem": return entries.removeIf(e -> e instanceof Entry en && en.item == a[0]);
            case "removeLine": return false;
            case "clear": entries.removeIf(e -> !(e instanceof Entry en) || !en.retained); return null;
            case "clearAll": entries.clear(); logLines.clear(); return null;
            case "update": update(); return true;
            case "isAutoClear": return autoClear;
            case "setAutoClear": autoClear = (Boolean) a[0]; return null;
            case "getMsTransmissionInterval": return msInterval;
            case "setMsTransmissionInterval": msInterval = (Integer) a[0]; return null;
            case "getItemSeparator": return itemSeparator;
            case "setItemSeparator": itemSeparator = (String) a[0]; return null;
            case "getCaptionValueSeparator": return captionValueSeparator;
            case "setCaptionValueSeparator": captionValueSeparator = (String) a[0]; return null;
            case "log": return Stub.proxy(Telemetry.Log.class, (p, mm, aa) -> {
                if (mm.getName().equals("add") && aa.length == 1) logLines.add(String.valueOf(aa[0]));
                else if (mm.getName().equals("clear")) logLines.clear();
                return Stub.NOT_HANDLED;
            });
            default: return Stub.NOT_HANDLED;
        }
    }

    /** addData 的四種多載：(caption, fmt, args...)、(caption, value)、(caption, Func)、(caption, fmt, Func)。 */
    private Telemetry.Item add(List<? super Entry> target, Object[] a) {
        Entry e = new Entry();
        e.caption = String.valueOf(a[0]);
        if (a.length == 3 && a[2] instanceof Func<?> f) {
            Func<?> func = f; String fmt = String.valueOf(a[1]);
            e.value = (Func<String>) () -> String.format(Locale.getDefault(), fmt, func.value());
        } else if (a.length == 3) {
            e.value = String.format(Locale.getDefault(), String.valueOf(a[1]), (Object[]) a[2]);
        } else {
            e.value = a[1];
        }
        e.item = Stub.proxy(Telemetry.Item.class, (p, mm, aa) -> itemCall(e, p, mm, aa));
        target.add(e);
        return e.item;
    }

    private Object itemCall(Entry e, Object self, Method m, Object[] a) {
        switch (m.getName()) {
            case "getCaption": return e.caption;
            case "setCaption": e.caption = String.valueOf(a[0]); return self;
            case "setValue":
                if (a.length == 2 && a[1] instanceof Func<?> f) { String fmt = String.valueOf(a[0]); e.value = (Func<String>) () -> String.format(Locale.getDefault(), fmt, f.value()); }
                else if (a.length == 2) e.value = String.format(Locale.getDefault(), String.valueOf(a[0]), (Object[]) a[1]);
                else e.value = a[0];
                return self;
            case "setRetained": e.retained = Boolean.TRUE.equals(a[0]); return self;
            case "isRetained": return e.retained;
            case "addData": return add(entries, a);
            default: return Stub.NOT_HANDLED;
        }
    }

    private void update() {
        StringBuilder sb = new StringBuilder();
        for (Object o : entries) {
            if (o instanceof Entry e) {
                sb.append(e.caption).append(captionValueSeparator).append(e.text()).append('\n');
            } else if (o instanceof LineEntry l) {
                sb.append(l.caption);
                for (int i = 0; i < l.items.size(); i++) {
                    sb.append(i == 0 ? "" : itemSeparator).append(l.items.get(i).caption).append(captionValueSeparator).append(l.items.get(i).text());
                }
                sb.append('\n');
            }
        }
        for (String s : logLines) sb.append(s).append('\n');
        if (sb.length() > 0) sb.setLength(sb.length() - 1);
        sink.accept(sb.toString());
        if (autoClear) entries.removeIf(e -> !(e instanceof Entry en) || !en.retained);
    }
}

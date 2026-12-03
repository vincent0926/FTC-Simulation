package com.ftcsim.host;

import java.lang.classfile.ClassFile;
import java.lang.classfile.ClassModel;
import java.lang.classfile.constantpool.ClassEntry;
import java.lang.classfile.constantpool.FieldRefEntry;
import java.lang.classfile.constantpool.MemberRefEntry;
import java.lang.classfile.constantpool.PoolEntry;
import java.io.IOException;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayDeque;
import java.util.ArrayList;
import java.util.Deque;
import java.util.HashMap;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.TreeSet;
import java.util.zip.ZipEntry;
import java.util.zip.ZipFile;

/**
 * 載入時掃描（docs/spec/fake-sdk-surface.md）：從 OpMode 類別出發，沿 constant pool 只走「可達」的類別，
 * 找出引用了、但 classpath 上找不到（類別/方法/欄位）的符號。不掃整個 FTCLib / Pedro jar。
 *
 * reason：fromClass 來自 phase5Roots 所列 jar（Pedro）或缺少的符號屬 phase5Prefixes → "phase5"，否則 "notImplemented"。
 */
public final class Scanner {
    public record Missing(String fromClass, String owner, String member, String reason) {
        @Override public String toString() {
            return fromClass + " → " + owner + (member.isEmpty() ? "" : "#" + member) + "（" + reason + "）";
        }
    }

    private final Map<String, ClassModel> classes = new HashMap<>();
    private final Map<String, String> origin = new HashMap<>();   // 類別 → 來源 jar/資料夾名稱
    private final Set<String> phase5Origins = new HashSet<>();
    private final List<String> phase5Prefixes = new ArrayList<>();

    /** 加入 classpath 項目（jar 或放 .class 的資料夾）。phase5=true 表示該項目的缺少符號歸類為 phase5。 */
    public Scanner add(Path entry, boolean phase5) throws IOException {
        String label = entry.getFileName().toString();
        if (phase5) phase5Origins.add(label);
        if (Files.isDirectory(entry)) {
            try (var s = Files.walk(entry)) {
                for (Path p : (Iterable<Path>) s.filter(x -> x.toString().endsWith(".class"))::iterator)
                    put(Files.readAllBytes(p), label);
            }
        } else {
            try (ZipFile z = new ZipFile(entry.toFile())) {
                for (var en = z.entries(); en.hasMoreElements(); ) {
                    ZipEntry e = en.nextElement();
                    if (e.getName().endsWith(".class")) put(z.getInputStream(e).readAllBytes(), label);
                }
            }
        }
        return this;
    }

    public boolean hasClass(String internalName) { return classes.containsKey(internalName); }

    public Scanner phase5Prefix(String internalNamePrefix) { phase5Prefixes.add(internalNamePrefix); return this; }

    private void put(byte[] b, String label) {
        ClassModel cm = ClassFile.of().parse(b);
        String n = cm.thisClass().asInternalName();
        classes.putIfAbsent(n, cm);     // 先加入的優先（fake SDK 應先於其他）
        origin.putIfAbsent(n, label);
    }

    public List<Missing> scan(Set<String> entryClasses) {
        TreeSet<String> seenMissing = new TreeSet<>();
        List<Missing> out = new ArrayList<>();
        Set<String> visited = new HashSet<>();
        Deque<String> q = new ArrayDeque<>(entryClasses);
        while (!q.isEmpty()) {
            String c = q.poll();
            if (!visited.add(c)) continue;
            ClassModel cm = classes.get(c);
            if (cm == null) continue;
            for (PoolEntry pe : cm.constantPool()) {
                if (pe instanceof ClassEntry ce) {
                    String n = ce.asInternalName();
                    if (n.startsWith("[") || isJdk(n)) continue;
                    if (classes.containsKey(n)) q.add(n);
                    else report(out, seenMissing, c, n, "");
                } else if (pe instanceof MemberRefEntry m) {
                    String o = m.owner().asInternalName();
                    if (o.startsWith("[") || isJdk(o) || !classes.containsKey(o)) continue;   // 缺類別會由 ClassEntry 報
                    String name = m.name().stringValue(), desc = m.type().stringValue();
                    boolean field = m instanceof FieldRefEntry;
                    if (!has(o, name, desc, field, new HashSet<>()))
                        report(out, seenMissing, c, o, name + (field ? ":" : "") + desc);
                }
            }
        }
        return out;
    }

    private void report(List<Missing> out, Set<String> seen, String from, String owner, String member) {
        String key = from + "|" + owner + "|" + member;
        if (!seen.add(key)) return;
        boolean p5 = phase5Origins.contains(origin.getOrDefault(from, ""));
        for (String pre : phase5Prefixes) if (owner.startsWith(pre)) p5 = true;
        out.add(new Missing(from, owner, member, p5 ? "phase5" : "notImplemented"));
    }

    private static boolean isJdk(String n) {
        return n.startsWith("java/") || n.startsWith("javax/") || n.startsWith("jdk/") || n.startsWith("sun/") || n.startsWith("kotlin/");
    }

    private boolean has(String owner, String name, String desc, boolean field, Set<String> seen) {
        if (isJdk(owner)) return true;
        if (!seen.add(owner)) return false;
        ClassModel cm = classes.get(owner);
        if (cm == null) return false;
        if (field) { for (var f : cm.fields()) if (f.fieldName().equalsString(name) && f.fieldType().equalsString(desc)) return true; }
        else { for (var me : cm.methods()) if (me.methodName().equalsString(name) && me.methodType().equalsString(desc)) return true; }
        if (cm.superclass().isPresent() && has(cm.superclass().get().asInternalName(), name, desc, field, seen)) return true;
        for (var i : cm.interfaces()) if (has(i.asInternalName(), name, desc, field, seen)) return true;
        return false;
    }
}

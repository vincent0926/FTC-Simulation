import java.lang.classfile.*;
import java.lang.classfile.constantpool.*;
import java.util.*;
import java.util.zip.*;

/** 檢查 target jar 引用的外部符號是否都存在於 fake jar（沿父類別/介面往上找）。
 *  用法：java CheckSurface.java <target.jar> <fake.jar> [ignorePrefix,...]
 *  結束碼：0 = 全部找到；1 = 有缺少（逐行列出）。 */
public class CheckSurface {
    static Map<String, ClassModel> fake = new HashMap<>();

    public static void main(String[] a) throws Exception {
        Set<String> ignore = new HashSet<>();
        if (a.length > 2) ignore.addAll(Arrays.asList(a[2].split(",")));
        Set<String> own = new HashSet<>();
        List<ClassModel> targets = new ArrayList<>();
        try (ZipFile z = new ZipFile(a[0])) {
            for (var en = z.entries(); en.hasMoreElements();) {
                ZipEntry e = en.nextElement();
                if (!e.getName().endsWith(".class")) continue;
                own.add(e.getName().substring(0, e.getName().length() - 6));
                targets.add(ClassFile.of().parse(z.getInputStream(e).readAllBytes()));
            }
        }
        try (ZipFile z = new ZipFile(a[1])) {
            for (var en = z.entries(); en.hasMoreElements();) {
                ZipEntry e = en.nextElement();
                if (!e.getName().endsWith(".class")) continue;
                ClassModel cm = ClassFile.of().parse(z.getInputStream(e).readAllBytes());
                fake.put(cm.thisClass().asInternalName(), cm);
            }
        }
        TreeSet<String> missing = new TreeSet<>();
        for (ClassModel cm : targets) {
            for (PoolEntry pe : cm.constantPool()) {
                if (pe instanceof ClassEntry ce) {
                    String n = ce.asInternalName();
                    if (n.startsWith("[") || own.contains(n) || skip(n, ignore)) continue;
                    if (!fake.containsKey(n)) missing.add("CLASS " + n);
                } else if (pe instanceof MemberRefEntry m) {
                    String o = m.owner().asInternalName();
                    if (o.startsWith("[") || own.contains(o) || skip(o, ignore)) continue;
                    boolean isField = m instanceof FieldRefEntry;
                    if (!fake.containsKey(o)) { missing.add("CLASS " + o); continue; }
                    if (!find(o, m.name().stringValue(), m.type().stringValue(), isField, new HashSet<>()))
                        missing.add((isField ? "FIELD " : "METHOD ") + o + "#" + m.name().stringValue() + m.type().stringValue());
                }
            }
        }
        missing.forEach(System.out::println);
        System.out.println(missing.isEmpty() ? "OK: 全部符號都找到" : "FAIL: 缺少 " + missing.size() + " 項");
        System.exit(missing.isEmpty() ? 0 : 1);
    }

    static boolean skip(String n, Set<String> ignore) {
        if (n.startsWith("java/") || n.startsWith("javax/") || n.startsWith("jdk/") || n.startsWith("kotlin/")) return true;
        for (String p : ignore) if (!p.isEmpty() && n.startsWith(p)) return true;
        return false;
    }

    static boolean find(String owner, String name, String desc, boolean field, Set<String> seen) {
        if (!seen.add(owner)) return false;
        ClassModel cm = fake.get(owner);
        if (cm == null) {
            // 父類別在 JDK：用反射粗略接受（只檢查類別存在）
            try { Class.forName(owner.replace('/', '.'), false, ClassLoader.getPlatformClassLoader()); return true; }
            catch (Throwable t) { return false; }
        }
        if (field) { for (var f : cm.fields()) if (f.fieldName().equalsString(name) && f.fieldType().equalsString(desc)) return true; }
        else { for (var me : cm.methods()) if (me.methodName().equalsString(name) && me.methodType().equalsString(desc)) return true; }
        if (cm.superclass().isPresent() && find(cm.superclass().get().asInternalName(), name, desc, field, seen)) return true;
        for (var i : cm.interfaces()) if (find(i.asInternalName(), name, desc, field, seen)) return true;
        return false;
    }
}

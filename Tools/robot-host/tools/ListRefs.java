import java.lang.classfile.*;
import java.lang.classfile.constantpool.*;
import java.nio.file.*;
import java.util.*;
import java.util.zip.*;

/** 列出 target jar 引用、但不在 target jar 自己裡面的外部符號（排除 java.* / javax.* / jdk.* / kotlin.*）。
 *  用法：java ListRefs.java <target.jar> [--members] */
public class ListRefs {
    public static void main(String[] a) throws Exception {
        boolean members = a.length > 1 && a[1].equals("--members");
        Set<String> own = new HashSet<>();
        Map<String, byte[]> classes = new LinkedHashMap<>();
        try (ZipFile z = new ZipFile(a[0])) {
            for (var en = z.entries(); en.hasMoreElements();) {
                ZipEntry e = en.nextElement();
                if (!e.getName().endsWith(".class")) continue;
                String n = e.getName().substring(0, e.getName().length() - 6);
                own.add(n);
                classes.put(n, z.getInputStream(e).readAllBytes());
            }
        }
        TreeSet<String> out = new TreeSet<>();
        for (var kv : classes.entrySet()) {
            ClassModel cm = ClassFile.of().parse(kv.getValue());
            for (PoolEntry pe : cm.constantPool()) {
                if (pe instanceof ClassEntry ce) {
                    String n = ce.asInternalName();
                    if (n.startsWith("[")) continue;
                    if (ext(n, own)) out.add(n);
                } else if (members && pe instanceof MemberRefEntry m) {
                    String o = m.owner().asInternalName();
                    if (o.startsWith("[")) continue;
                    if (ext(o, own)) out.add(o + "#" + m.name().stringValue() + m.type().stringValue());
                }
            }
        }
        out.forEach(System.out::println);
    }
    static boolean ext(String n, Set<String> own) {
        return !own.contains(n) && !n.startsWith("java/") && !n.startsWith("javax/")
            && !n.startsWith("jdk/") && !n.startsWith("kotlin/");
    }
}

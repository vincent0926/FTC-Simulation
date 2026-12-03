import java.lang.classfile.*;
import java.lang.classfile.constantpool.*;
import java.util.*;
import java.util.zip.*;

/** 用法：java Closure.java <roots.txt> <jar>...  輸出每個根的可達 SDK 類別數與碰到的外部「重」套件。 */
public class Closure {
    static Map<String, byte[]> all = new HashMap<>();
    static String[] HEAVY = {"android/", "androidx/", "com/google/", "org/xmlpull/", "org/firstinspires/ftc/robotcore/internal/", "com/qualcomm/robotcore/util/RobotLog", "org/threeten/"};
    public static void main(String[] a) throws Exception {
        for (int i = 1; i < a.length; i++) try (ZipFile z = new ZipFile(a[i])) {
            for (var en = z.entries(); en.hasMoreElements();) { ZipEntry e = en.nextElement();
                if (e.getName().endsWith(".class")) all.put(e.getName().substring(0, e.getName().length() - 6), z.getInputStream(e).readAllBytes()); }
        }
        for (String root : java.nio.file.Files.readAllLines(java.nio.file.Path.of(a[0]))) {
            root = root.trim(); if (root.isEmpty()) continue;
            Deque<String> q = new ArrayDeque<>(List.of(root)); Set<String> seen = new HashSet<>(); Set<String> heavy = new TreeSet<>();
            while (!q.isEmpty()) { String c = q.poll(); if (!seen.add(c)) continue; byte[] b = all.get(c); if (b == null) continue;
                for (PoolEntry pe : ClassFile.of().parse(b).constantPool()) if (pe instanceof ClassEntry ce) { String n = ce.asInternalName(); if (n.startsWith("[")) continue;
                    boolean h = false; for (String p : HEAVY) if (n.startsWith(p)) { heavy.add(n); h = true; }
                    if (!h && all.containsKey(n)) q.add(n); } }
            System.out.println(root + "  reach=" + seen.size() + "  heavyRefs=" + heavy.size() + " " + (heavy.size() > 0 ? heavy.stream().limit(4).toList() : ""));
        }
    }
}

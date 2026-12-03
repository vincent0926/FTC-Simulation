import java.lang.classfile.*;
import java.lang.classfile.constantpool.*;
import java.nio.file.*;
import java.util.*;
import java.util.zip.*;

/** 從真 SDK jar 複製「乾淨閉包」(不碰 android 等重套件) 的 class 檔到輸出資料夾。
 *  用法：java CopyClean.java <roots.txt> <srcDir(手寫來源)> <outDir> <jar>...
 *  手寫來源已存在的類別不複製；被汙染（引用重套件）且被需要的類別會列為 NEED-HANDWRITTEN。 */
public class CopyClean {
    static String[] HEAVY = {"android/", "androidx/", "com/google/", "org/xmlpull/", "org/firstinspires/ftc/robotcore/internal/",
        "com/qualcomm/robotcore/util/RobotLog", "com/qualcomm/robotcore/util/ThreadPool", "org/threeten/"};
    public static void main(String[] a) throws Exception {
        Path src = Path.of(a[1]), out = Path.of(a[2]);
        Map<String, byte[]> all = new HashMap<>();
        for (int i = 3; i < a.length; i++) try (ZipFile z = new ZipFile(a[i])) {
            for (var en = z.entries(); en.hasMoreElements();) { ZipEntry e = en.nextElement();
                if (e.getName().endsWith(".class")) all.put(e.getName().substring(0, e.getName().length() - 6), z.getInputStream(e).readAllBytes()); }
        }
        Set<String> hand = new HashSet<>();
        if (Files.exists(src)) try (var s = Files.walk(src)) {
            s.filter(p -> p.toString().endsWith(".java")).forEach(p -> hand.add(src.relativize(p).toString().replace(java.io.File.separatorChar, (char) 47).replace(".java", "")));
        }
        Deque<String> q = new ArrayDeque<>(); Files.readAllLines(Path.of(a[0])).stream().map(String::trim).filter(s -> !s.isEmpty() && !s.startsWith("#")).forEach(q::add);
        Set<String> seen = new HashSet<>(), copied = new TreeSet<>(), need = new TreeSet<>();
        while (!q.isEmpty()) {
            String c = q.poll(); if (!seen.add(c)) continue;
            byte[] b = all.get(c); if (b == null) continue;
            if (hand.contains((c.indexOf(36) > 0 ? c.substring(0, c.indexOf(36)) : c))) continue;
            List<String> refs = new ArrayList<>(); boolean tainted = false;
            for (PoolEntry pe : ClassFile.of().parse(b).constantPool()) {
                if (pe instanceof ClassEntry ce) {
                    String n = ce.asInternalName(); if (n.startsWith("[")) continue;
                    for (String h : HEAVY) if (n.startsWith(h) && !hand.contains(n)) tainted = true;
                    refs.add(n);
                } else if (pe instanceof Utf8Entry u) {
                    // 描述子與泛型簽名裡的型別（Lpkg/Name; 或 Lpkg/Name<）：只追蹤存在於 SDK 的，不因 heavy 而汙染
                    String s = u.stringValue();
                    for (int i = 0; i < s.length(); i++) {
                        if (s.charAt(i) != 'L') continue;
                        int j = i + 1;
                        while (j < s.length() && s.charAt(j) != ';' && s.charAt(j) != '<') j++;
                        if (j < s.length() && j > i + 1) {
                            String n = s.substring(i + 1, j);
                            if (all.containsKey(n)) refs.add(n);
                        }
                    }
                }
            }
            if (tainted) { need.add(c); continue; }
            Path d = out.resolve(c + ".class"); Files.createDirectories(d.getParent()); Files.write(d, b); copied.add(c);
            for (String n : refs) if (all.containsKey(n)) q.add(n);
        }
        System.out.println("複製 " + copied.size() + " 個類別");
        need.forEach(n -> System.out.println("NEED-HANDWRITTEN " + n));
    }
}

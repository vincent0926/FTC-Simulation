package com.ftcsim.host;

import javax.tools.Diagnostic;
import javax.tools.DiagnosticCollector;
import javax.tools.JavaCompiler;
import javax.tools.JavaFileObject;
import javax.tools.StandardJavaFileManager;
import javax.tools.StandardLocation;
import javax.tools.ToolProvider;
import java.io.IOException;
import java.net.URL;
import java.net.URLClassLoader;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.stream.Stream;

/** 用 JDK 的 javac 編譯 TeamCode（不用 Gradle、不用 Android SDK），並掃描 @TeleOp / @Autonomous。 */
public final class Compiler {
    private Compiler() {}

    public record Result(boolean ok, List<Protocol.Diagnostic> diagnostics) {}

    /** 編譯 teamCodeDir 底下所有 .java 到 outDir（會先清空）。classpath = 假 SDK + FTCLib + Pedro 等。 */
    public static Result compile(Path teamCodeDir, Path outDir, List<Path> classpath) throws IOException {
        JavaCompiler javac = ToolProvider.getSystemJavaCompiler();
        if (javac == null) throw new IOException("找不到 javac：需要 JDK（不是 JRE）");

        deleteRecursively(outDir);
        Files.createDirectories(outDir);

        List<Path> sources;
        try (Stream<Path> s = Files.walk(teamCodeDir)) {
            sources = s.filter(p -> p.toString().endsWith(".java")).sorted().toList();
        }
        List<Protocol.Diagnostic> out = new ArrayList<>();
        if (sources.isEmpty()) {
            out.add(new Protocol.Diagnostic(teamCodeDir.toString(), 0, 0, "資料夾裡沒有 .java 檔"));
            return new Result(false, out);
        }

        DiagnosticCollector<JavaFileObject> dc = new DiagnosticCollector<>();
        try (StandardJavaFileManager fm = javac.getStandardFileManager(dc, null, StandardCharsets.UTF_8)) {
            fm.setLocation(StandardLocation.CLASS_OUTPUT, List.of(outDir.toFile()));
            fm.setLocation(StandardLocation.CLASS_PATH, classpath.stream().map(Path::toFile).toList());
            List<String> opts = List.of("-proc:none", "-encoding", "UTF-8", "-nowarn", "-g", "-XDuseUnsharedTable=true");
            boolean ok = javac.getTask(null, fm, dc, opts, null, fm.getJavaFileObjectsFromPaths(sources)).call();
            for (Diagnostic<? extends JavaFileObject> d : dc.getDiagnostics()) {
                if (d.getKind() != Diagnostic.Kind.ERROR) continue;
                String file = d.getSource() == null ? "" : relative(teamCodeDir, d.getSource().getName());
                out.add(new Protocol.Diagnostic(file, (int) d.getLineNumber(), (int) d.getColumnNumber(), d.getMessage(null)));
            }
            return new Result(ok && out.isEmpty(), out);
        }
    }

    private static String relative(Path base, String file) {
        try { return base.toAbsolutePath().normalize().relativize(Path.of(file).toAbsolutePath().normalize()).toString(); }
        catch (RuntimeException e) { return file; }
    }

    /**
     * 列出 outDir 裡有 @TeleOp / @Autonomous 且沒有 @Disabled 的類別。
     * 以獨立的 ClassLoader 載入（不初始化類別），與模擬器本身隔離。
     */
    public static List<Protocol.OpModeInfo> listOpModes(Path outDir, List<Path> classpath) throws IOException {
        List<URL> urls = new ArrayList<>();
        urls.add(outDir.toUri().toURL());
        for (Path p : classpath) urls.add(p.toUri().toURL());
        List<String> names = new ArrayList<>();
        try (Stream<Path> s = Files.walk(outDir)) {
            for (Path p : (Iterable<Path>) s.filter(x -> x.toString().endsWith(".class"))::iterator) {
                String rel = outDir.relativize(p).toString().replace('\\', '/');
                if (rel.contains("$")) continue;
                names.add(rel.substring(0, rel.length() - 6).replace('/', '.'));
            }
        }
        List<Protocol.OpModeInfo> result = new ArrayList<>();
        try (URLClassLoader cl = new URLClassLoader(urls.toArray(new URL[0]), ClassLoader.getPlatformClassLoader())) {
            for (String n : names) {
                Class<?> c;
                try { c = Class.forName(n, false, cl); }
                catch (Throwable t) { continue; }   // 缺類別的由掃描回報
                try {
                    java.lang.annotation.Annotation tele = null, auto = null, disabled = null;
                    for (java.lang.annotation.Annotation a : c.getAnnotations()) {
                        switch (a.annotationType().getName()) {
                            case "com.qualcomm.robotcore.eventloop.opmode.TeleOp" -> tele = a;
                            case "com.qualcomm.robotcore.eventloop.opmode.Autonomous" -> auto = a;
                            case "com.qualcomm.robotcore.eventloop.opmode.Disabled" -> disabled = a;
                            default -> { }
                        }
                    }
                    if (disabled != null || (tele == null && auto == null)) continue;
                    java.lang.annotation.Annotation a = tele != null ? tele : auto;
                    String name = str(a, "name"), group = str(a, "group");
                    String pre = auto != null ? str(a, "preselectTeleOp") : "";
                    result.add(new Protocol.OpModeInfo(n, name.isEmpty() ? c.getSimpleName() : name, group, tele != null ? 0 : 1, pre));
                } catch (Throwable t) { /* 註解讀不到：略過這個類別 */ }
            }
        }
        result.sort(Comparator.comparing(Protocol.OpModeInfo::group).thenComparing(Protocol.OpModeInfo::name));
        return result;
    }

    private static String str(java.lang.annotation.Annotation a, String method) {
        try {
            Object v = a.annotationType().getMethod(method).invoke(a);
            return v == null ? "" : v.toString();
        } catch (ReflectiveOperationException e) { return ""; }
    }

    static void deleteRecursively(Path dir) throws IOException {
        if (!Files.exists(dir)) return;
        try (Stream<Path> s = Files.walk(dir)) {
            for (Path p : (Iterable<Path>) s.sorted(Comparator.reverseOrder())::iterator) Files.delete(p);
        }
    }
}

import com.ftcsim.host.Scanner;
import java.nio.file.*;
import java.util.*;

/** 用法：java -cp <scanner-classes> ScannerTest <fake-sdk.jar> <ftclib.jar> <fixturesDir> <sampleGoodDir> [pedro.jar] */
public class ScannerTest {
    static int failed = 0;
    static void check(String name, boolean ok, String detail) {
        System.out.println((ok ? "PASS " : "FAIL ") + name + (ok ? "" : "  -> " + detail));
        if (!ok) failed++;
    }
    public static void main(String[] a) throws Exception {
        Path fake = Path.of(a[0]), ftclib = Path.of(a[1]), fixtures = Path.of(a[2]), good = Path.of(a[3]);

        // 1. 可達且缺少 → 報告
        var s1 = new Scanner().add(fixtures, false).add(fake, false);
        var r1 = s1.scan(Set.of("fixtures/UsesMissing"));
        check("Scan_ReportsReachableMissingApi",
            r1.stream().anyMatch(m -> m.owner().equals("com/qualcomm/robotcore/hardware/LED") && m.reason().equals("notImplemented")), r1.toString());

        // 2. 不可達的缺少 → 不報告
        var r2 = s1.scan(Set.of("fixtures/CleanOpMode"));
        check("Scan_IgnoresUnreachableMissingApi", r2.isEmpty(), r2.toString());

        // 3. FTCLib 範例：可達的 FTCLib 部分沒有缺少（FTCLib 其餘不可達部分不影響）
        var s3 = new Scanner().add(good, false).add(fake, false).add(ftclib, false);
        for (int i = 4; i < a.length; i++) if (a[i].contains("ejml")) s3.add(Path.of(a[i]), false);
        var r3 = s3.scan(Set.of("org/firstinspires/ftc/teamcode/sample/FtcLibMecanumTeleOp"));
        check("FtcLibSample_NoMissingSymbols", r3.isEmpty(), r3.toString());

        // 4. 來自 Pedro jar 的缺少符號 -> phase5（入口類別必須存在，避免空轉）
        var s4 = new Scanner().add(good, false).add(fake, false);
        for (int i = 4; i < a.length; i++) if (a[i].contains("pedro")) s4.add(Path.of(a[i]), true);
        String entry = "com/pedropathing/revhub/drivetrains/Mecanum";
        check("Pedro_EntryClassFound", s4.hasClass(entry), entry);
        var r4 = s4.scan(Set.of(entry));
        check("Pedro_MissingIsPhase5", r4.stream().allMatch(m -> m.reason().equals("phase5")), r4.toString());
        System.out.println("INFO Mecanum 可達且缺少的符號共 " + r4.size() + " 項");
        r4.stream().limit(8).forEach(m -> System.out.println("INFO   " + m));
        System.exit(failed == 0 ? 0 : 1);
    }
}

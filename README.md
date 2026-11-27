# FTC9427 Simulator

Unity 6 (6000.6.5f1) FTC robot simulator. Namespace `FtcSim`.

- EditMode tests: `Unity.exe -batchmode -nographics -projectPath <ROOT> -runTests -testPlatform EditMode -testResults <ROOT>/TestResults/editmode.xml`
- Windows build: `Unity.exe -batchmode -nographics -quit -projectPath <ROOT> -executeMethod BuildTool.BuildWindows` -> `Build/FTC-Sim/FTC-Sim.exe`
- Scenario tests: `FTC-Sim.exe -batchmode -nographics -<testname>` writes `TestResults/<testname>.json`

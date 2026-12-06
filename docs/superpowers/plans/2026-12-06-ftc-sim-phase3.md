# FTC-Sim 階段 3「機器人匯入」計畫

規格：`docs/specs/2026-11-27-ftc-simulator-design.md` §5.3、§6（binding）。分支 `phase3`，從 `phase2`（fcbf549）切出。
使用者 2026-12-06 要求「直接做完」，免設計討論。範圍外：Pedro 執行期（階段 5）、比賽邏輯（階段 4）。不推送、不跑 publish-release、不合併 phase2→main。

## 偵察結果（影響順序）
- 協定只有 4 顆底盤馬達；**沒有**伺服、intake/feeder/flywheel 功率、飛輪編碼器。→ 需要橋接任務（Task 4），並刻意更新 `protocol-golden.hex`（C# 與 Java 兩邊）。
- 馬達物理在 Unity（`DcMotorModel`、`MecanumChassis`），Java 只是快照 → 飛輪慣量與掉速放 Unity。
- GLB：glTFast 6.20.0 已裝，`FieldModel.cs` 有用法；repo 內沒有 `RobotModels`，自己寫。
- `BuiltinRobot` 沒有硬體名稱，名稱在 `SimSession.MOTOR_NAMES`。

## 我的 how 決定
- GLB 載入用 glTFast（執行期）。零件以**節點名稱路徑**為鍵，不用索引（模型還在改）。JSON 可帶縮放/旋轉修正。
- 參考機器人用 `Tools/make-reference-robot`（腳本產生 GLB，可重現），走和隊上 GLB 相同的匯入路徑。

## Tasks（每個 TDD；EditMode 或 batchmode 情境）
1. 機器人設定模型 + JSON 往返（角色、硬體名、馬達型號、齒比、方向、吸球區、發射口、容量、碰撞盒、重量、壓縮量查表預設線性）。EditMode。
2. GLB 載入與零件列舉（節點路徑鍵、尺寸 sanity）。
3. 由 GLB+JSON 組機器人（剛體、碰撞盒、輪子餵 MecanumChassis）；既有 drive/opmodetest 不得變。
4. 橋接擴充：額外馬達、伺服、飛輪編碼器/速度；更新 golden；Java 假 SDK 的 `servo`/額外 `DcMotorEx`。
5. 機構（做法 B）：吸球條件、存球顏色序列與容量、發射（飛輪 RPM、輪徑、壓縮量查表）、發射時掉速。
6. 參考機器人 GLB 產生腳本與預設 JSON。
7. 設定頁 UI（射線選零件、NativeDialogs 選檔、PlayerPrefs 記住路徑）。
8. 端到端：sample-teamcode 的 OpMode（intake/flywheel/compression/feeder）開參考機器人吸球並進 CELL；加入 `run-all-tests.ps1`。
9. v0.3.0 打包、README 路線表、使用說明、全管線綠燈。

## 驗收
參考機器人能吸球、發射進 CELL。隊上 Onshape 模型驗收待模型完成後再做。
